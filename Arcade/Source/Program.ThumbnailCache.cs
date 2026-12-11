using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal sealed class ThumbnailCache
{
    private readonly string directory;
    private readonly string lockName;

    public ThumbnailCache(string directory)
    {
        this.directory = Path.GetFullPath(directory);
        lockName = "Local\\RuFFyArcade-Thumbs-" + Hash(this.directory.ToUpperInvariant());
    }

    private static bool CacheError(Exception error)
    {
        return error is IOException || error is UnauthorizedAccessException || error is InvalidOperationException ||
            error is ArgumentException || error is ExternalException || error is System.Security.SecurityException;
    }

    public static string Hash(string value)
    {
        using SHA256 sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
    }

    public static string SourceKey(IEnumerable<string> candidates, int width)
    {
        var input = new StringBuilder("portrait-v1|").Append(width.ToString(CultureInfo.InvariantCulture));
        bool found = false;
        foreach (string candidate in candidates)
        {
            if (String.IsNullOrWhiteSpace(candidate))
                continue;
            try
            {
                var file = new FileInfo(candidate);
                if (!file.Exists)
                    continue;
                input.Append('\0').Append(file.FullName.ToUpperInvariant()).Append('\0')
                    .Append(file.Length.ToString(CultureInfo.InvariantCulture)).Append('\0')
                    .Append(file.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\0')
                    .Append(file.CreationTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                found = true;
            }
            catch (Exception error) when (CacheError(error)) { }
        }
        return found ? Hash(input.ToString()) : null;
    }

    private static bool CacheFileName(string name)
    {
        return name.Length == 68 && name.EndsWith(".png", StringComparison.Ordinal) &&
            name.Take(64).All(ch => ch >= '0' && ch <= '9' || ch >= 'A' && ch <= 'F');
    }

    private bool CacheDirectoryAllowed()
    {
        return Directory.Exists(directory) && (File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0;
    }

    private IEnumerable<FileInfo> CacheFiles()
    {
        return new DirectoryInfo(directory).EnumerateFiles("*.png").Where(file => CacheFileName(file.Name) &&
            (file.Attributes & FileAttributes.ReparsePoint) == 0);
    }

    public long BytesUsed()
    {
        try { return CacheDirectoryAllowed() ? CacheFiles().Sum(file => file.Length) : 0; }
        catch (Exception error) when (CacheError(error)) { return 0; }
    }

    public Bitmap ReadOrCreate(string key, int width, long maximumBytes, Func<Bitmap> decode,
        Func<string> freshKey, CancellationToken token, out bool hit)
    {
        hit = false;
        token.ThrowIfCancellationRequested();
        if (key != null && !CacheFileName(key + ".png"))
            throw new ArgumentException("Clave de miniatura inválida.", nameof(key));
        string path = key == null || maximumBytes <= 0 ? null : Path.Combine(directory, key + ".png");
        Bitmap bitmap = path == null ? null : Read(path, width);
        if (bitmap != null)
            hit = true;
        else
            bitmap = decode();

        try
        {
            token.ThrowIfCancellationRequested();
            if (bitmap != null && !hit && path != null && String.Equals(key, freshKey(), StringComparison.Ordinal))
                Store(path, bitmap, maximumBytes, token);
            return bitmap;
        }
        catch
        {
            bitmap?.Dispose();
            throw;
        }
    }

    private Bitmap Read(string path, int width)
    {
        try
        {
            if (!CacheDirectoryAllowed() || !File.Exists(path) ||
                (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                return null;

            Bitmap result;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                using Image image = Image.FromStream(stream);
                if (image.Width != width || image.Height != width * 3 / 2)
                    return null;
                result = new Bitmap(image);
            }

            try
            {
                DateTime now = DateTime.UtcNow;
                if (now - File.GetLastWriteTimeUtc(path) > TimeSpan.FromMinutes(2))
                    File.SetLastWriteTimeUtc(path, now);
            }
            catch (Exception error) when (CacheError(error)) { }
            return result;
        }
        catch (Exception error) when (CacheError(error) || error is OutOfMemoryException) { return null; }
    }

    private void Store(string path, Bitmap image, long maximum, CancellationToken token)
    {
        string temporary = null;
        try
        {
            WithWriteLock(token, () =>
            {
                token.ThrowIfCancellationRequested();
                Directory.CreateDirectory(directory);
                if (!CacheDirectoryAllowed())
                    return;
                temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".part");
                long bytes;
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    image.Save(stream, ImageFormat.Png);
                    bytes = stream.Length;
                    stream.Flush(true);
                }
                token.ThrowIfCancellationRequested();
                if (bytes <= maximum)
                {
                    if (File.Exists(path))
                    {
                        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                            return;
                        File.Replace(temporary, path, null);
                    }
                    else
                        File.Move(temporary, path);
                    TrimCore(maximum, path);
                }
            });
        }
        catch (Exception error) when (CacheError(error)) { }
        finally
        {
            if (temporary != null)
            {
                try { File.Delete(temporary); }
                catch (Exception error) when (CacheError(error)) { }
            }
        }
    }

    public void Trim(long maximumBytes)
    {
        try { WithWriteLock(CancellationToken.None, () => TrimCore(maximumBytes, null)); }
        catch (Exception error) when (CacheError(error)) { }
    }

    private void TrimCore(long maximumBytes, string newFile)
    {
        if (!CacheDirectoryAllowed())
            return;

        FileInfo[] files = CacheFiles().ToArray();
        long used = files.Sum(file => file.Length);
        if (used <= maximumBytes)
            return;

        foreach (FileInfo file in files.OrderBy(file => String.Equals(file.FullName, newFile, StringComparison.OrdinalIgnoreCase))
            .ThenBy(file => file.LastWriteTimeUtc).ThenBy(file => file.Name, StringComparer.Ordinal))
        {
            if (used <= maximumBytes)
                break;
            long bytes = file.Length;
            try
            {
                file.Delete();
                used -= bytes;
            }
            catch (Exception error) when (CacheError(error)) { }
        }
    }

    private void WithWriteLock(CancellationToken token, Action operation)
    {
        using var mutex = new Mutex(false, lockName);
        bool acquired = false;
        try
        {
            try { acquired = mutex.WaitOne(TimeSpan.FromMilliseconds(300)); }
            catch (AbandonedMutexException) { acquired = true; }
            token.ThrowIfCancellationRequested();
            if (acquired)
                operation();
        }
        finally
        {
            if (acquired)
                mutex.ReleaseMutex();
        }
    }
}

internal partial class Program
{
    private const int DefaultThumbnailMiB = 96;
    private const int MaxThumbnailMiB = 1024;
    private static readonly object thumbnailSettingsLock = new object();
    private static ThumbnailCache currentThumbnailCache;
    private static long thumbnailBudget = -1;
    private static DateTime nextThumbnailBudgetProbe;
    private static ArcadePerformance arcadePerformance;

    private sealed class ArcadePerformance
    {
        public readonly Stopwatch Clock = Stopwatch.StartNew();
        public string Output;
        public string CacheFolder;
        public string CacheCondition;
        public long InitialBytes;
        public int CatalogSize;
        public double CatalogMs;
        public int Hits;
        public int Misses;
    }

    private static string ThumbnailSettingsPath => Path.Combine(Home, "Miniaturas-limite.json");
    private static string SearchIndexPath => Path.Combine(Home, "Indice-busqueda.json");
    private static bool ArcadePerformanceEnabled => arcadePerformance != null;

    private static bool ArcadePerformanceRequested(string[] argv)
    {
        return argv.Contains("--medir-rendimiento");
    }

    private static void BeginArcadePerformance(string[] argv)
    {
        if (!ArcadePerformanceRequested(argv))
            return;

        var session = new ArcadePerformance();
        string ReadFlag(string flag)
        {
            int index = Array.IndexOf(argv, flag);
            if (index < 0 || index + 1 >= argv.Length || argv[index + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException("Falta el valor de " + flag + ".");
            return argv[index + 1];
        }

        string output = ReadFlag("--medir-rendimiento");
        string folder = ReadFlag("--ruta-cache-miniaturas");
        if (!Path.IsPathRooted(output) || !Path.IsPathRooted(folder) ||
            !output.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("El informe y la caché de prueba necesitan rutas absolutas y el informe debe ser JSON.");

        session.Output = Path.GetFullPath(output);
        session.CacheFolder = Path.GetFullPath(folder);
        session.CacheCondition = ReadFlag("--estado-cache");
        if (session.CacheCondition != "frio" && session.CacheCondition != "caliente")
            throw new ArgumentException("El estado de caché debe ser frio o caliente.");
        session.InitialBytes = new ThumbnailCache(session.CacheFolder).BytesUsed();
        if (session.CacheCondition == "frio" && session.InitialBytes != 0)
            throw new InvalidOperationException("Usa una carpeta de miniaturas vacía para medir en frío.");
        arcadePerformance = session;
    }

    private static void MarkArcadeCatalogReady(int count)
    {
        if (arcadePerformance == null)
            return;
        arcadePerformance.CatalogSize = count;
        arcadePerformance.CatalogMs = arcadePerformance.Clock.Elapsed.TotalMilliseconds;
    }

    private static void MeasureArcadeViewAndFilter(Form form, LibraryShelf shelf, TextBox input)
    {
        ArcadePerformance session = arcadePerformance;
        void DrawShelf()
        {
            if (shelf.ClientSize.Width <= 0 || shelf.ClientSize.Height <= 0)
                throw new InvalidOperationException("La primera vista no tiene área visible.");
            using var frame = new Bitmap(shelf.ClientSize.Width, shelf.ClientSize.Height);
            shelf.DrawToBitmap(frame, new Rectangle(Point.Empty, frame.Size));
        }

        int initialCards = shelf.Cards.Count();
        DrawShelf();
        double firstView = session.Clock.Elapsed.TotalMilliseconds;
        int initialEntries = shelf.Entries.Count;
        Entry reference = shelf.Entries.Count == 0 ? null : shelf.Entries[shelf.Entries.Count / 2];
        string sample = reference?.title ?? "inicio";
        var firstFilter = Stopwatch.StartNew();
        input.Text = sample;
        DrawShelf();
        firstFilter.Stop();
        if (reference != null && shelf.Entries.Count == 0)
            throw new InvalidOperationException("La consulta de prueba no pudo localizar la ficha elegida.");

        double viewBudget = session.CacheCondition == "frio" ? 3500 : 2400;
        const double filterBudget = 350;
        using Process process = Process.GetCurrentProcess();
        var report = new
        {
            schema = 1,
            dateUtc = DateTimeOffset.UtcNow.ToString("o"),
            version = typeof(Program).Assembly.GetName().Version.ToString(),
            condition = session.CacheCondition,
            scope = "Ejecutable y render WinForms fuera de pantalla. La condición se refiere a la caché de miniaturas de Arcade.",
            catalog = session.CatalogSize,
            initialEntries,
            initialCards,
            windowWidth = form.ClientSize.Width,
            windowHeight = form.ClientSize.Height,
            dpi = Dpi(form),
            catalogReadyMs = Math.Round(session.CatalogMs, 2),
            firstViewMs = Math.Round(firstView, 2),
            firstFilterMs = Math.Round(firstFilter.Elapsed.TotalMilliseconds, 2),
            filteredEntries = shelf.Entries.Count,
            initialThumbnailBytes = session.InitialBytes,
            finalThumbnailBytes = GetThumbnailCache().BytesUsed(),
            thumbnailsReadFromCache = session.Hits,
            thumbnailsDecoded = session.Misses,
            privateMiB = Math.Round(process.PrivateMemorySize64 / 1048576d, 2),
            budgetsMs = new { firstView = viewBudget, firstFilter = filterBudget },
            withinBudgets = firstView <= viewBudget && firstFilter.Elapsed.TotalMilliseconds <= filterBudget
        };
        WriteAtomic(session.Output, SteamJson().Serialize(report));
    }

    private static ThumbnailCache GetThumbnailCache()
    {
        lock (thumbnailSettingsLock)
        {
            if (currentThumbnailCache == null)
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string installation = ThumbnailCache.Hash(Home.ToUpperInvariant()).Substring(0, 16);
                currentThumbnailCache = new ThumbnailCache(arcadePerformance?.CacheFolder ??
                    Path.Combine(appData, "RuFFy", "Arcade", installation, "Miniaturas"));
            }
            return currentThumbnailCache;
        }
    }

    private static long GetThumbnailBudget()
    {
        lock (thumbnailSettingsLock)
        {
            if (arcadePerformance != null)
                return DefaultThumbnailMiB * 1048576L;
            if (thumbnailBudget >= 0 && DateTime.UtcNow < nextThumbnailBudgetProbe)
                return thumbnailBudget;
            int maximum = DefaultThumbnailMiB;
            try
            {
                if (Int32.TryParse(LibraryUserState.Read(ThumbnailSettingsPath), NumberStyles.None, CultureInfo.InvariantCulture,
                    out int configured))
                    maximum = Math.Max(0, Math.Min(MaxThumbnailMiB, configured));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
            nextThumbnailBudgetProbe = DateTime.UtcNow.AddSeconds(1);
            return thumbnailBudget = maximum * 1048576L;
        }
    }

    private static int ThumbnailWidth(int cardWidth)
    {
        foreach (int bucket in new[] { 96, 144, 216, 320, 480, 640 })
            if (cardWidth <= bucket)
                return bucket;
        return 640;
    }

    private static IEnumerable<string> ThumbnailSources(Entry game, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        yield return ManualCoverPath(game);
        yield return Path.Combine(Home, "Portadas-Verticales", game.id + ".jpg");
        foreach (string path in ArtworkCandidates(game))
        {
            token.ThrowIfCancellationRequested();
            yield return path;
        }
    }

    private static Image CachedPosterArt(Entry game, int cardWidth, CancellationToken token, bool persist = true)
    {
        int width = ThumbnailWidth(cardWidth);
        long limit = persist ? GetThumbnailBudget() : 0;
        Bitmap Decode()
        {
            token.ThrowIfCancellationRequested();
            using Image original = PortraitArt(game, token);
            token.ThrowIfCancellationRequested();
            if (original == null)
                return null;
            var thumbnail = new Bitmap(width, width * 3 / 2, PixelFormat.Format32bppArgb);
            try
            {
                using Graphics graphics = Graphics.FromImage(thumbnail);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(original, 0, 0, thumbnail.Width, thumbnail.Height);
                return thumbnail;
            }
            catch
            {
                thumbnail.Dispose();
                throw;
            }
        }
        if (limit == 0)
            return Decode();

        string FreshKey() => ThumbnailCache.SourceKey(ThumbnailSources(game, token), width);
        string key = FreshKey();
        Image result = GetThumbnailCache().ReadOrCreate(key, width, limit, Decode, FreshKey, token, out bool hit);
        if (result != null && arcadePerformance != null)
        {
            if (hit) Interlocked.Increment(ref arcadePerformance.Hits);
            else Interlocked.Increment(ref arcadePerformance.Misses);
        }
        return result;
    }

    private static void ShowThumbnailOptions(Form parent)
    {
        using (var dialog = new Form
        {
            Text = "Caché de miniaturas",
            ClientSize = new Size(440, 184),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        })
        {
            long used = GetThumbnailCache().BytesUsed();
            var usage = GLabel("Espacio actual " + (used / 1048576d).ToString("0.0") + " MiB. Usa 0 para desactivar la caché.", 10f, GFog);
            usage.SetBounds(14, 14, 410, 42);
            var limit = new NumericUpDown
            {
                Minimum = 0, Maximum = MaxThumbnailMiB, Increment = 16, AccessibleName = "Límite de miniaturas en MiB",
                Value = GetThumbnailBudget() / 1048576L
            };
            limit.SetBounds(14, 62, 125, 34);
            Button save = GButton("Guardar límite", true);
            save.SetBounds(155, 61, 140, 35);
            var status = GLabel("", 9f, GFog);
            status.SetBounds(14, 108, 410, 52);
            dialog.Controls.Add(usage);
            dialog.Controls.Add(limit);
            dialog.Controls.Add(save);
            dialog.Controls.Add(status);
            dialog.AcceptButton = save;
            save.Click += (_, _) =>
            {
                try
                {
                    int maximum = (int)limit.Value;
                    LibraryUserState.Update(ThumbnailSettingsPath, _ => maximum.ToString(CultureInfo.InvariantCulture));
                    lock (thumbnailSettingsLock) thumbnailBudget = maximum * 1048576L;
                    GetThumbnailCache().Trim(GetThumbnailBudget());
                    status.Text = "Límite guardado.";
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    status.Text = error.Message;
                }
            };
            dialog.ShowDialog(parent);
        }
    }
}
