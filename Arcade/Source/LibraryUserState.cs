using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

internal static class LibraryUserState
{
    public static string Read(string path)
    {
        try { return File.ReadAllText(path, Encoding.UTF8); }
        catch (IOException)
        {
            if (File.Exists(path + ".bak")) return File.ReadAllText(path + ".bak", Encoding.UTF8);
            if (!File.Exists(path)) return "";
            throw;
        }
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
            string content = edit(Read(path));
            using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); }
            finally { if (acquired) mutex.ReleaseMutex(); }
        }
    }
}
