using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

internal sealed class SaveActivity
{
    internal DateTime? LastWriteUtc { get; set; }
    internal DateTime? VerifiedBackupUtc { get; set; }
    internal string BackupIssue { get; set; }

    internal string Describe()
    {
        string Format(DateTime? date) => date?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? "Sin fecha";
        return "Último cambio del perfil: " + Format(LastWriteUtc) +
            "   ·   Última copia comprobada: " + Format(VerifiedBackupUtc) +
            (String.IsNullOrEmpty(BackupIssue) ? "" : Environment.NewLine + BackupIssue);
    }
}

internal sealed partial class SaveProfileStore
{
    internal SaveActivity InspectActivity(string executable)
    {
        string key = ProfileKey(executable);
        using (Hold(key))
        {
            var result = new SaveActivity();
            string folder = ReadFolder(key);
            if (folder != null && Directory.Exists(folder))
            {
                CheckOrdinaryPath(folder);
                var pending = new Stack<string>();
                pending.Push(folder);
                while (pending.Count != 0)
                {
                    string current = pending.Pop();
                    RejectReparsePoint(current);
                    foreach (string child in Directory.EnumerateFileSystemEntries(current))
                    {
                        FileAttributes attributes = File.GetAttributes(child);
                        if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if ((attributes & FileAttributes.Directory) != 0)
                        {
                            pending.Push(child);
                            continue;
                        }
                        DateTime updated = File.GetLastWriteTimeUtc(child);
                        if (result.LastWriteUtc == null || result.LastWriteUtc < updated) result.LastWriteUtc = updated;
                    }
                }
            }

            string latest = ListBackups(executable).FirstOrDefault();
            if (latest != null)
            {
                try
                {
                    ReadSnapshot(key, latest);
                    result.VerifiedBackupUtc = File.GetLastWriteTimeUtc(
                        Path.Combine(backups, key, latest, "Manifiesto.json"));
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                    error is InvalidOperationException || error is ArgumentException)
                {
                    result.BackupIssue = "No se pudo verificar el contenido de la copia más reciente.";
                }
            }
            return result;
        }
    }
}
