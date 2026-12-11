using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Web.Script.Serialization;

internal partial class Program
{
    private static string ArcadeSaveDataRoot()
    {
        return ArcadeDeployment.SaveDataRoot(Home, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    }

    private static void ApplyPortableArcadePaths(IEnumerable<Entry> entries)
    {
        ArcadeDeployment.PortableMarker marker = ArcadeDeployment.ReadMarker(Home);
        if (marker == null) return;
        foreach (Entry entry in entries)
        {
            entry.exe = ArcadeDeployment.ResolvePath(Home, marker, entry.exe);
            entry.workingDirectory = ArcadeDeployment.ResolvePath(Home, marker, entry.workingDirectory);
            if (entry.required != null)
                entry.required = entry.required.Select(path => ArcadeDeployment.ResolvePath(Home, marker, path)).ToArray();
            if (entry.args != null)
                entry.args = entry.args.Select(path => ArcadeDeployment.ResolvePath(Home, marker, path)).ToArray();
        }
    }

    private static bool IsArcadePortableExecutable(string executable) =>
        ArcadeDeployment.IsBundledExecutable(Home, executable);

    private static void ShowArcadeAbout(Form parent)
    {
        using (var dialog = new Form
        {
            Text = "Acerca de RuFFy Arcade", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(690, 415), MinimumSize = new Size(530, 330),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var title = GLabel("RuFFy Arcade", 16f, GInk, true);
            title.AutoSize = true;
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Both,
                AccessibleName = "Versión y estado de los datos",
                Lines = ArcadeDeployment.Describe(Home, Application.ExecutablePath).ToArray()
            }, 0, 1);
            dialog.Controls.Add(layout);
            dialog.ShowDialog(parent);
        }
    }
}

internal static class ArcadeDeployment
{
    public const string PortableFile = "Arcade-portatil.json";
    public const string InstalledReceipt = "Version-instalada.json";
    private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

    public sealed class PortableMarker
    {
        public int Version { get; set; }
        public string PreviousRoot { get; set; }
        public string[] PreviousRoots { get; set; }
    }

    private sealed class ReleaseReceipt
    {
        public int schema { get; set; }
        public string file { get; set; }
        public string sha256 { get; set; }
        public string builtUtc { get; set; }
        public ReleaseIdentity identity { get; set; }
    }

    private sealed class ReleaseIdentity
    {
        public string assemblyVersion { get; set; }
    }

    public static PortableMarker ReadMarker(string home)
    {
        string path = Path.Combine(home, PortableFile);
        if (!File.Exists(path)) return null;
        RequireOrdinary(path);
        PortableMarker marker = Serializer.Deserialize<PortableMarker>(File.ReadAllText(path));
        if (marker == null || marker.Version != 1 || !AbsoluteLocalPath(marker.PreviousRoot) ||
            (marker.PreviousRoots ?? Array.Empty<string>()).Any(root => !AbsoluteLocalPath(root)))
            throw new InvalidDataException("El marcador de modo portátil de Arcade no es válido.");
        return marker;
    }

    public static string SaveDataRoot(string home, string localAppData)
    {
        return ReadMarker(home) != null ? Path.Combine(home, "Partidas") :
            Path.Combine(localAppData, "RuFFy Arcade", "Partidas");
    }

    public static string ResolvePath(string home, PortableMarker marker, string path)
    {
        if (marker == null || String.IsNullOrWhiteSpace(path)) return path;
        string destination = FullPath(home);
        string candidate;
        if (path.StartsWith(".\\", StringComparison.Ordinal) || path.StartsWith("./", StringComparison.Ordinal))
            candidate = FullPath(Path.Combine(destination, path.Substring(2)));
        else if (AbsoluteLocalPath(path))
        {
            string absolute = FullPath(path);
            if (String.Equals(absolute, destination, StringComparison.OrdinalIgnoreCase) || ChildOf(destination, absolute))
                return path;
            string original = new[] { marker.PreviousRoot }.Concat(marker.PreviousRoots ?? Array.Empty<string>())
                .Select(FullPath)
                .Where(root => String.Equals(absolute, root, StringComparison.OrdinalIgnoreCase) || ChildOf(root, absolute))
                .OrderByDescending(root => root.Length).FirstOrDefault();
            if (original == null) return path;
            if (String.Equals(absolute, original, StringComparison.OrdinalIgnoreCase))
                return destination;
            candidate = FullPath(Path.Combine(destination, absolute.Substring(original.TrimEnd('\\', '/').Length + 1)));
        }
        else
            return path;

        if (!String.Equals(candidate, destination, StringComparison.OrdinalIgnoreCase) && !ChildOf(destination, candidate))
            throw new InvalidDataException("La ruta relativa del catálogo se sale de la carpeta portátil.");
        return candidate;
    }

    public static bool IsBundledExecutable(string home, string executable)
    {
        string games = Path.Combine(home, "Games");
        if (!AbsoluteLocalPath(executable) || !Directory.Exists(games) ||
            !ChildOf(FullPath(games), FullPath(executable)) || ReadMarker(home) == null)
            return false;
        try
        {
            RequireOrdinary(executable);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public static IEnumerable<string> Describe(string home, string executable)
    {
        FileVersionInfo version = FileVersionInfo.GetVersionInfo(executable);
        string actualVersion = AssemblyName.GetAssemblyName(executable).Version.ToString();
        yield return "Versión " + (String.IsNullOrWhiteSpace(version.ProductVersion) ? actualVersion : version.ProductVersion);
        yield return "Versión del ensamblado " + actualVersion;
        yield return BuildDate(home, executable, actualVersion);
        yield return "Modo " + (ReadMarker(home) == null ? "local" : "portátil");
        yield return "";
        yield return "Ejecutable " + executable;
        yield return "Datos del launcher " + home;
        yield return "Partidas " + SaveDataRoot(home, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        yield return "";
        yield return CatalogStatus(Path.Combine(home, "Catalogo.json"));
        yield return StateStatus(home, "Favoritos.txt", "Favoritos");
        yield return StateStatus(home, "Preferencias.txt", "Preferencias");
        yield return StateStatus(home, "Colecciones.json", "Colecciones");
        yield return StateStatus(home, "Steam-biblioteca-local.json", "Copia de Steam");
        yield return StateStatus(home, "Galaxy-bibliotecas-locales.json", "Copia de Galaxy");
    }

    private static string BuildDate(string home, string executable, string actualVersion)
    {
        string path = Path.Combine(home, InstalledReceipt);
        if (!File.Exists(path)) return "Fecha de compilación sin recibo verificable";
        try
        {
            var receipt = Serializer.Deserialize<ReleaseReceipt>(File.ReadAllText(path));
            if (receipt == null || receipt.schema != 1 || receipt.file != Path.GetFileName(executable) ||
                receipt.identity?.assemblyVersion != actualVersion ||
                !String.Equals(receipt.sha256, HashFile(executable), StringComparison.OrdinalIgnoreCase))
                return "Recibo de versión distinto del binario activo";
            if (!DateTimeOffset.TryParseExact(receipt.builtUtc, "o", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTimeOffset compiled))
                return "Recibo verificado. Fecha de compilación ausente.";
            return "Compilación " + compiled.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is ArgumentException || error is InvalidOperationException)
        {
            return "El recibo de compilación no se puede leer";
        }
    }

    private static string CatalogStatus(string path)
    {
        if (!File.Exists(path)) return "Catálogo local ausente";
        try
        {
            string text = File.ReadAllText(path);
            var serializer = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
            Entry[] entries = serializer.Deserialize<Entry[]>(text);
            if (entries == null || entries.Any(entry => entry == null || String.IsNullOrWhiteSpace(entry.id)) ||
                entries.Select(entry => entry.id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Length)
                return "Catálogo local con fichas inválidas";
            return "Catálogo local " + entries.Length + (entries.Length == 1 ? " ficha" : " fichas");
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is ArgumentException || error is InvalidOperationException)
        {
            return "Catálogo local no legible";
        }
    }

    private static string StateStatus(string home, string file, string label)
    {
        string path = Path.Combine(home, file);
        return label + " · " + (File.Exists(path) ? "archivo presente" : "sin archivo local");
    }

    private static string HashFile(string path)
    {
        using (var algorithm = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "");
    }

    private static string FullPath(string value)
    {
        string absolute = Path.GetFullPath(value);
        return absolute.Length == Path.GetPathRoot(absolute).Length
            ? absolute : absolute.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool ChildOf(string root, string item)
    {
        return item.StartsWith(root.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static bool AbsoluteLocalPath(string value)
    {
        return !String.IsNullOrWhiteSpace(value) && value.Length >= 3 && Char.IsLetter(value[0]) &&
            value[1] == ':' && (value[2] == '\\' || value[2] == '/');
    }

    private static void RequireOrdinary(string path)
    {
        for (string next = path; !String.IsNullOrEmpty(next); next = Path.GetDirectoryName(next))
        {
            if ((File.GetAttributes(next) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("La carpeta contiene un punto de reanálisis.");
        }
    }
}
