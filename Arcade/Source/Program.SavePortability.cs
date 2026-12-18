using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

internal sealed partial class SaveProfileStore
{
    private const string PortableIndex = "Manifiesto.json";
    private const string PortableDigest = "Manifiesto.sha256";

    public void ExportSnapshot(string executable, string snapshot, string archivePath)
    {
        string key = ProfileKey(executable);
        string destination = FullPath(archivePath);
        using (HoldProfile(executable, key))
        {
            string active = ReadFolder(key);
            if (ContainsPath(root, destination) || active != null && ContainsPath(active, destination))
                throw new IOException("Selecciona una carpeta fuera de las partidas y sus copias.");
            CheckOrdinaryPath(Path.GetDirectoryName(destination));
            if (File.Exists(destination))
                CheckOrdinaryPath(destination);
            SaveManifest snapshotManifest = ReadSnapshot(key, snapshot);
            var contents = new SaveManifest
            {
                Version = SnapshotVersion,
                Directories = snapshotManifest.Directories,
                Files = snapshotManifest.Files
            };
            byte[] manifest = Encoding.UTF8.GetBytes(SaveJson().Serialize(contents));
            string temporary = Path.Combine(Path.GetDirectoryName(destination), ".RuFFy-" + UniqueSuffix());
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    WritePortableEntry(archive, PortableIndex, manifest);
                    WritePortableEntry(archive, PortableDigest, Encoding.ASCII.GetBytes(Digest(manifest)));
                    foreach (var file in contents.Files.GroupBy(pair => pair.Value).Select(group => group.First()))
                    {
                        string source = snapshotManifest.Version == SnapshotVersion
                            ? ObjectPath(key, file.Value) : Path.Combine(backups, key, snapshot, "Archivos", file.Key);
                        CheckOrdinaryPath(source);
                        using (Stream entry = archive.CreateEntry("Contenido/" + file.Value).Open())
                        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                            input.CopyTo(entry);
                    }
                }
                using (var stream = File.OpenRead(temporary))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                    VerifyPortableArchive(archive, ReadPortableIndex(archive));
                if (File.Exists(destination))
                    File.Replace(temporary, destination, null);
                else
                    File.Move(temporary, destination);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }

    public string ImportSnapshot(string executable, string archivePath)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            string directory = Path.Combine(backups, key);
            CreateOrdinaryDirectory(directory);
            string destination = Path.Combine(directory, "Copia-" + UniqueSuffix());
            string staged = destination + ".pendiente";
            string objects = Path.Combine(staged, "Contenido");
            CheckOrdinaryPath(FullPath(archivePath));
            try
            {
                SaveManifest manifest;
                using (var stream = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    manifest = ReadPortableIndex(archive);
                    CreateOrdinaryDirectory(objects);
                    foreach (string hash in manifest.Files.Values.Distinct())
                    {
                        string file = Path.Combine(objects, hash);
                        ZipArchiveEntry entry = archive.GetEntry("Contenido/" + hash)
                            ?? throw new InvalidDataException("Falta el contenido de respaldo " + hash + " en el paquete.");
                        using (Stream contentStream = entry.Open())
                        using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            contentStream.CopyTo(output);
                        VerifyObject(file, hash);
                    }
                }
                CreateOrdinaryDirectory(Path.Combine(directory, "Contenido"));
                foreach (string hash in manifest.Files.Values.Distinct())
                {
                    string target = ObjectPath(key, hash);
                    if (File.Exists(target))
                        VerifyObject(target, hash);
                    else
                        File.Move(Path.Combine(objects, hash), target);
                }
                RemoveStage(objects);
                manifest.Profile = key;
                manifest.SourceDirectory = null;
                File.WriteAllText(Path.Combine(staged, PortableIndex), SaveJson().Serialize(manifest), new UTF8Encoding(false));
                Directory.Move(staged, destination);
                return Path.GetFileName(destination);
            }
            finally
            {
                RemoveStage(staged);
            }
        }
    }

    private static void WritePortableEntry(ZipArchive archive, string name, byte[] bytes)
    {
        using (Stream entry = archive.CreateEntry(name).Open())
            entry.Write(bytes, 0, bytes.Length);
    }

    private static string Digest(byte[] bytes)
    {
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
    }

    private static byte[] ReadPortableEntry(ZipArchive archive, string name, int maximum)
    {
        ZipArchiveEntry entry = archive.GetEntry(name);
        if (entry == null || entry.Length > maximum)
            throw new InvalidDataException("El índice de la copia portátil no es válido.");
        var bytes = new byte[(int)entry.Length];
        using (Stream stream = entry.Open())
        {
            int offset = 0;
            while (offset < bytes.Length)
            {
                int count = stream.Read(bytes, offset, bytes.Length - offset);
                if (count == 0)
                    throw new InvalidDataException("El índice de la copia portátil está incompleto.");
                offset += count;
            }
            if (stream.ReadByte() != -1)
                throw new InvalidDataException("El índice de la copia portátil tiene una longitud inesperada.");
        }
        return bytes;
    }

    private static SaveManifest ReadPortableIndex(ZipArchive archive)
    {
        byte[] manifestBytes = ReadPortableEntry(archive, PortableIndex, 16 * 1024 * 1024);
        var digest = Encoding.ASCII.GetString(ReadPortableEntry(archive, PortableDigest, 64));
        if (digest != Digest(manifestBytes))
            throw new InvalidDataException("La suma de comprobación del índice no coincide.");
        var manifest = SaveJson().Deserialize<SaveManifest>(new UTF8Encoding(false, true).GetString(manifestBytes));
        if (manifest == null || manifest.Version != SnapshotVersion || manifest.Files == null || manifest.Files.Count == 0 ||
            manifest.Directories == null || manifest.Files.Keys.Concat(manifest.Directories).Any(path => !ValidRelative(path)) ||
            manifest.Files.Values.Any(hash => hash == null || !Regex.IsMatch(hash, @"\A[0-9A-F]{64}\z")))
            throw new InvalidDataException("El manifiesto de la copia portátil contiene rutas o datos inválidos.");

        var wanted = new HashSet<string>(manifest.Files.Values.Select(hash => "Contenido/" + hash), StringComparer.Ordinal)
        {
            PortableIndex, PortableDigest
        };
        if (archive.Entries.Count != wanted.Count || !archive.Entries.All(entry => wanted.Remove(entry.FullName)))
            throw new InvalidDataException("El contenido de la copia portátil no coincide con su índice.");
        return manifest;
    }

    private static void VerifyPortableArchive(ZipArchive archive, SaveManifest manifest)
    {
        foreach (string hash in manifest.Files.Values.Distinct())
        {
            using (Stream stream = archive.GetEntry("Contenido/" + hash).Open())
            using (var algorithm = SHA256.Create())
            {
                if (BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "") != hash)
                    throw new InvalidDataException("La suma de comprobación de un archivo de partida no coincide.");
            }
        }
    }
}
