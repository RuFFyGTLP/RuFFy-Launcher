using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static class LibraryUserState
{
    private static readonly ConcurrentDictionary<string, string> recoveredFiles =
        new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public static IEnumerable<string> RecoveredFiles() => recoveredFiles.OrderBy(x => x.Key)
        .Select(x => x.Key + " · " + x.Value);

    public static string Read(string path) => Read(path, out _);

    private static string Read(string path, out bool recovered)
    {
        recovered = false;
        try { return ReadValidated(path, path); }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException)
        {
            if (File.Exists(path + ".bak"))
            {
                try
                {
                    string contents = ReadValidated(path + ".bak", path);
                    recovered = true;
                    recoveredFiles[Path.GetFileName(path)] = "Se está usando una copia anterior.";
                    return contents;
                }
                catch (InvalidDataException) when (error is InvalidDataException ||
                    error is FileNotFoundException || error is DirectoryNotFoundException)
                {
                    recovered = true;
                    recoveredFiles[Path.GetFileName(path)] = "Las copias necesitan revisión. Se usan valores iniciales.";
                    return "";
                }
            }
            if (error is InvalidDataException)
            {
                recovered = true;
                recoveredFiles[Path.GetFileName(path)] = "El archivo necesita revisión. Se usan valores iniciales.";
                return "";
            }
            if (error is FileNotFoundException || error is DirectoryNotFoundException) return "";
            throw;
        }
    }

    private static string ReadValidated(string file, string logicalPath)
    {
        string text = File.ReadAllText(file, Encoding.UTF8);
        if (logicalPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !String.IsNullOrWhiteSpace(text))
        {
            try
            {
                object parsed = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.DeserializeObject(text);
                VerifyShape(Path.GetFileName(logicalPath), parsed);
            }
            catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
            {
                throw new InvalidDataException("JSON inválido: " + Path.GetFileName(logicalPath), error);
            }
        }
        return text;
    }

    private static void VerifyShape(string name, object parsed)
    {
        bool valid;
        switch (name.ToLowerInvariant())
        {
            case "colecciones.json": case "cola-proximos.json": case "juegos-manuales.json":
            case "bibliotecas-locales.json": case "bibliotecas-steam.json": case "sugerencias-excluidas.json":
                valid = parsed is object[];
                break;
            case "miniaturas-limite.json":
                valid = parsed is int count && count >= 0;
                break;
            case "rutas-manuales.json": case "metadatos-manuales.json": case "ediciones.json":
            case "ediciones-equivalentes.json": case "relaciones-juegos.json": case "progreso-juegos.json":
            case "vistas-colecciones.json": case "accesibilidad.json": case "mandos.json": case "ventana.json":
                valid = parsed is Dictionary<string, object>;
                break;
            default:
                return;
        }
        if (!valid)
            throw new InvalidDataException("Estructura JSON inválida: " + name);
    }

    public static HashSet<string> Favorites(string text, Func<string, string> canonical)
    {
        return new HashSet<string>(
            text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => canonical(line.Trim())).Where(line => line.Length > 0),
            StringComparer.OrdinalIgnoreCase);
    }

    public static HashSet<string> ToggleFavorite(string path, string id, Func<string, string> canonical)
    {
        HashSet<string> result = null;
        Update(path, previous =>
        {
            result = Favorites(previous, canonical);
            if (!result.Add(id)) result.Remove(id);
            return string.Join(Environment.NewLine, result.OrderBy(x => x)) + Environment.NewLine;
        });
        return result;
    }

    public static void Update(string path, Func<string, string> edit)
    {
        string identity;
        using (SHA256 hash = SHA256.Create())
            identity = Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(
                Path.GetFullPath(path).ToUpperInvariant()))).Replace('/', '_');
        using Mutex mutex = new Mutex(false, "RuFFyArcade-UserState-" + identity);
        bool acquired = false;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(4)); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired) throw new IOException("Otra instancia está guardando tus cambios.");
            string content = edit(Read(path, out bool recovered));
            using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path,
                recovered ? path + ".anterior-" + Guid.NewGuid().ToString("N") : path + ".bak");
            else File.Move(temp, path);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            finally { if (acquired) mutex.ReleaseMutex(); }
        }
    }

    public static void VerifyRecovery(string root)
    {
        string path = Path.Combine(root, "Ajustes-prueba-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, "{defecto");
            File.WriteAllText(path + ".bak", "{\"estado\":1}");
            if (Read(path) != "{\"estado\":1}" || File.ReadAllText(path) != "{defecto")
                throw new InvalidOperationException("La recuperación no conservó la configuración anterior.");
            Update(path, _ => "{\"estado\":2}");
            if (Read(path) != "{\"estado\":2}" || File.ReadAllText(path + ".bak") != "{\"estado\":1}" ||
                !Directory.EnumerateFiles(root, Path.GetFileName(path) + ".anterior-*").Any())
                throw new InvalidOperationException("No se conservaron los datos del ajuste dañado.");
            string missingBackup = path + "-sin-copia.json";
            File.WriteAllText(missingBackup, "{defecto");
            if (Read(missingBackup) != "" || File.ReadAllText(missingBackup) != "{defecto")
                throw new InvalidOperationException("El ajuste ilegible sin copia no conservó la evidencia.");
            try
            {
                VerifyShape("Colecciones.json", new Dictionary<string, object>());
                throw new InvalidOperationException("Se aceptó un objeto donde debía haber una lista.");
            }
            catch (InvalidDataException) { }
        }
        finally
        {
            foreach (string file in Directory.EnumerateFiles(root, Path.GetFileName(path) + "*"))
                File.Delete(file);
        }
    }
}
