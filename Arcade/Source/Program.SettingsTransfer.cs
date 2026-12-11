using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal partial class Program
{
    private static void ShowSettingsTransfer(Form parent)
    {
        var store = new SettingsTransferStore(Home);
        using (var dialog = new Form
        {
            Text = "Transferir configuración", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(640, 350), MinimumSize = new Size(540, 300),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var hint = GLabel("Exporta tus ajustes o elige las categorías que quieres restaurar.", 10f, GInk);
            hint.AutoSize = true;
            layout.Controls.Add(hint, 0, 0);
            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            var export = GButton("Exportar configuración");
            var open = GButton("Abrir paquete…");
            var apply = GButton("Restaurar selección", true);
            foreach (Button button in new[] { export, open, apply })
            {
                button.AutoSize = true;
                button.MinimumSize = new Size(140, 32);
                actions.Controls.Add(button);
            }
            layout.Controls.Add(actions, 0, 1);
            var categories = new CheckedListBox
            {
                Dock = DockStyle.Fill, CheckOnClick = true, AccessibleName = "Categorías del paquete"
            };
            layout.Controls.Add(categories, 0, 2);
            var status = GLabel("La configuración incluye rutas locales. Usa paquetes propios.", 9f, GFog);
            status.AutoSize = true;
            layout.Controls.Add(status, 0, 3);

            SettingsTransferPackage package = null;
            bool busy = false;
            void UpdateButtons()
            {
                export.Enabled = open.Enabled = !busy;
                categories.Enabled = !busy && package != null;
                apply.Enabled = !busy && package != null && categories.CheckedItems.Count > 0;
            }

            async Task Run(string message, Func<Task> action)
            {
                busy = true;
                status.Text = message;
                UpdateButtons();
                try { await action(); }
                catch (Exception error) { status.Text = error.Message; }
                finally
                {
                    busy = false;
                    UpdateButtons();
                }
            }

            dialog.FormClosing += (_, e) => { if (busy) e.Cancel = true; };
            categories.ItemCheck += (_, _) => dialog.BeginInvoke(new Action(UpdateButtons));
            export.Click += async (_, _) =>
            {
                using (var picker = new SaveFileDialog
                {
                    Filter = "Configuración de RuFFy Arcade (*.ruffysettings)|*.ruffysettings",
                    DefaultExt = "ruffysettings", AddExtension = true, OverwritePrompt = true,
                    FileName = "RuFFy-Arcade-configuracion-" + DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture)
                })
                {
                    if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                    string path = picker.FileName;
                    await Run("Guardando configuración…", async () =>
                    {
                        int files = await Task.Run(() => store.Export(path));
                        status.Text = "Paquete verificado con " + files + " archivos. Incluye la configuración local elegida por Arcade.";
                    });
                }
            };
            open.Click += async (_, _) =>
            {
                using (var picker = new OpenFileDialog
                {
                    Filter = "Configuración de RuFFy Arcade (*.ruffysettings)|*.ruffysettings",
                    CheckFileExists = true, Multiselect = false
                })
                {
                    if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                    string path = picker.FileName;
                    await Run("Verificando paquete…", async () =>
                    {
                        package = null;
                        categories.Items.Clear();
                        package = await Task.Run(() => SettingsTransferStore.ReadPackage(path));
                        foreach (var group in package.Files.GroupBy(file => file.Category))
                            categories.Items.Add(new SettingsTransferOption(group.Key, group.Count()), false);
                        status.Text = "Paquete verificado. Selecciona las categorías que quieres restaurar.";
                    });
                }
            };
            apply.Click += async (_, _) =>
            {
                string[] chosen = categories.CheckedItems.Cast<SettingsTransferOption>().Select(item => item.Key).ToArray();
                if (chosen.Length == 0) return;
                string[] names = package.Files.Where(file => chosen.Contains(file.Category)).Select(file => file.Name).ToArray();
                if (MessageBox.Show(dialog,
                    "Se reemplazará la configuración de estos archivos. Se conservará una copia del estado anterior.\n\n" +
                    String.Join("\n", names), "Restaurar configuración", MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK)
                    return;
                await Run("Restaurando selección…", async () =>
                {
                    string backup = await Task.Run(() => store.Import(package, chosen));
                    status.Text = "Selección restaurada. Cierra y vuelve a abrir Arcade para aplicarla. Respaldo: " + backup;
                });
            };

            UpdateButtons();
            dialog.ShowDialog(parent);
        }
    }

    private sealed class SettingsTransferOption
    {
        public string Key { get; }
        private readonly int count;

        public SettingsTransferOption(string key, int count) { Key = key; this.count = count; }

        public override string ToString() => SettingsTransferStore.CategoryName(Key) + " · " + count +
            (count == 1 ? " archivo" : " archivos");
    }
}

internal sealed class SettingsTransferStore
{
    private const int Version = 1;
    private const int MaxFile = 16 * 1024 * 1024;
    private const int MaxTotal = 64 * 1024 * 1024;
    private const string Index = "Manifiesto.json";
    private const string IndexHash = "Manifiesto.sha256";
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly IReadOnlyDictionary<string, string> Allowed =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Juegos-manuales.json"] = "catalogo",
            ["Metadatos-manuales.json"] = "catalogo",
            ["Metadatos-externos-locales.json"] = "catalogo",
            ["Ediciones-equivalentes.json"] = "catalogo",
            ["Relaciones-juegos.json"] = "catalogo",
            ["Favoritos.txt"] = "favoritos",
            ["Colecciones.json"] = "colecciones",
            ["Progreso-juegos.json"] = "colecciones",
            ["Cola-proximos.json"] = "colecciones",
            ["Vistas-colecciones.json"] = "colecciones",
            ["Preferencias.txt"] = "preferencias",
            ["Ediciones.json"] = "preferencias",
            ["Mandos.json"] = "preferencias",
            ["Accesibilidad.json"] = "preferencias",
            ["Sugerencias-excluidas.json"] = "preferencias",
            ["Ventana.json"] = "preferencias",
            ["Miniaturas-limite.json"] = "preferencias",
            ["Rutas-manuales.json"] = "rutas",
            ["Bibliotecas-locales.json"] = "rutas",
            ["Bibliotecas-Steam.json"] = "rutas"
        };
    private static readonly Regex CredentialField = new Regex(
        "(?:[?&]|--|\\b)(?:access[_-]?token|refresh[_-]?token|api[_-]?key|password|contrase(?:ñ|n)a|client[_-]?secret)" +
        "(?:[\"']?\\s*[=:]|\"\\s*,)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly string home;

    public SettingsTransferStore(string home) { this.home = Path.GetFullPath(home); }

    public static string CategoryName(string key)
    {
        switch (key)
        {
            case "catalogo": return "Catálogo manual y ediciones";
            case "favoritos": return "Favoritos";
            case "colecciones": return "Colecciones";
            case "preferencias": return "Preferencias y edición preferida";
            case "rutas": return "Rutas y bibliotecas";
            default: throw new InvalidDataException("Categoría desconocida.");
        }
    }

    public int Export(string path)
    {
        var package = new SettingsTransferPackage();
        foreach (var candidate in Allowed.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            string source = Path.Combine(home, candidate.Key);
            if (!File.Exists(source)) continue;
            NormalPath(source);
            byte[] data = ReadLocalFile(source);
            ValidateConfig(candidate.Key, data);
            package.Files.Add(new SettingsTransferFile(candidate.Key, candidate.Value, data));
        }
        if (package.Files.Count == 0)
            throw new InvalidOperationException("Todavía no hay configuración personal para exportar.");
        if (package.Files.Sum(item => (long)item.Bytes.Length) > MaxTotal)
            throw new IOException("La configuración supera el tamaño admitido.");

        string target = Path.GetFullPath(path);
        if (!String.Equals(Path.GetExtension(target), ".ruffysettings", StringComparison.OrdinalIgnoreCase))
            throw new IOException("El paquete de configuración necesita la extensión .ruffysettings.");
        NormalPath(Path.GetDirectoryName(target));
        if (File.Exists(target)) NormalPath(target);
        string temporary = Path.Combine(Path.GetDirectoryName(target), ".ruFFy-" + Guid.NewGuid().ToString("N"));
        try
        {
            WritePackage(package, temporary);
            ReadPackage(temporary);
            if (File.Exists(target)) File.Replace(temporary, target, null);
            else File.Move(temporary, target);
            return package.Files.Count;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void WritePackage(SettingsTransferPackage package, string path)
    {
        var manifest = new Manifest
        {
            Version = Version, CreatedUtc = DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            Files = package.Files.Select(file => new ManifestEntry
            {
                Name = file.Name, Category = file.Category, Sha256 = Digest(file.Bytes), Length = file.Bytes.Length
            }).ToArray()
        };
        byte[] index = Utf8.GetBytes(Json().Serialize(manifest));
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            Add(archive, Index, index);
            Add(archive, IndexHash, Encoding.ASCII.GetBytes(Digest(index)));
            foreach (var file in package.Files)
                Add(archive, "Configuracion/" + file.Name, file.Bytes);
        }
    }

    public static SettingsTransferPackage ReadPackage(string path)
    {
        NormalPath(Path.GetFullPath(path));
        var result = new SettingsTransferPackage();
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            if (archive.Entries.Count > Allowed.Count + 2)
                throw new InvalidDataException("El paquete contiene archivos ajenos a la configuración.");
            byte[] index = ReadEntry(archive.GetEntry(Index), 64 * 1024);
            byte[] hash = ReadEntry(archive.GetEntry(IndexHash), 64);
            if (Encoding.ASCII.GetString(hash) != Digest(index))
                throw new InvalidDataException("El manifiesto del paquete no supera la verificación.");
            Manifest manifest = Json().Deserialize<Manifest>(Utf8.GetString(index));
            if (manifest == null || manifest.Version != Version || manifest.Files == null || manifest.Files.Length == 0 ||
                manifest.Files.Length > Allowed.Count || !DateTimeOffset.TryParseExact(manifest.CreatedUtc, "o",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new InvalidDataException("Versión o manifiesto de configuración inválido.");

            var expected = new HashSet<string>(StringComparer.Ordinal) { Index, IndexHash };
            long total = 0;
            foreach (ManifestEntry file in manifest.Files)
            {
                if (file?.Name == null || !Allowed.TryGetValue(file.Name, out string category) || category != file.Category ||
                    !expected.Add("Configuracion/" + file.Name) || file.Length < 0 || file.Length > MaxFile)
                    throw new InvalidDataException("El manifiesto contiene un archivo o categoría no permitidos.");
                total += file.Length;
                if (total > MaxTotal)
                    throw new InvalidDataException("El contenido supera el tamaño admitido.");
                byte[] contents = ReadEntry(archive.GetEntry("Configuracion/" + file.Name), file.Length);
                if (contents.Length != file.Length || Digest(contents) != file.Sha256)
                    throw new InvalidDataException("No coincide la suma de comprobación de " + file.Name + ".");
                ValidateConfig(file.Name, contents);
                result.Files.Add(new SettingsTransferFile(file.Name, file.Category, contents));
            }

            if (archive.Entries.Count != expected.Count || archive.Entries.Any(entry => !expected.Remove(entry.FullName)))
                throw new InvalidDataException("El contenido del paquete no coincide con su manifiesto.");
        }
        return result;
    }

    public string Import(SettingsTransferPackage package, IEnumerable<string> selectedCategories)
    {
        var selected = new HashSet<string>(selectedCategories, StringComparer.Ordinal);
        if (!selected.IsSubsetOf(Allowed.Values))
            throw new InvalidDataException("La selección contiene una categoría desconocida.");
        var files = package.Files.Where(file => selected.Contains(file.Category))
            .OrderBy(file => file.Name, StringComparer.Ordinal).ToArray();
        if (files.Length == 0)
            throw new InvalidOperationException("La selección no contiene archivos del paquete.");

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (!Allowed.TryGetValue(file.Name, out string category) || category != file.Category || !names.Add(file.Name))
                throw new InvalidDataException("El archivo de configuración no está permitido.");
            ValidateConfig(file.Name, file.Bytes);
        }

        NormalPath(home);
        var locks = new Stack<IDisposable>();
        try
        {
            foreach (var file in files)
                locks.Push(FileLease(Path.Combine(home, file.Name)));
            return ApplySelection(files);
        }
        finally
        {
            while (locks.Count > 0)
                locks.Pop().Dispose();
        }
    }

    private string ApplySelection(SettingsTransferFile[] files)
    {
        string backupRoot = Path.Combine(home, "Respaldos-configuracion");
        if (Directory.Exists(backupRoot)) NormalPath(backupRoot);
        else Directory.CreateDirectory(backupRoot);
        string backup = Path.Combine(backupRoot, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
            "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(backup);
        var applied = new Stack<(string target, string original)>();
        var pending = new List<string>();
        try
        {
            foreach (var file in files)
            {
                string target = Path.Combine(home, file.Name);
                if (File.Exists(target)) NormalPath(target);
                string stage = Path.Combine(backup, file.Name + ".pendiente");
                pending.Add(stage);
                using (var stream = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(file.Bytes, 0, file.Bytes.Length);
                    stream.Flush(true);
                }
            }
            foreach (var file in files)
            {
                string target = Path.Combine(home, file.Name);
                string stage = Path.Combine(backup, file.Name + ".pendiente");
                string original = Path.Combine(backup, file.Name);
                if (File.Exists(target))
                {
                    File.Replace(stage, target, original);
                    applied.Push((target, original));
                }
                else
                {
                    File.Move(stage, target);
                    applied.Push((target, null));
                }
            }
            return backup;
        }
        catch (Exception error)
        {
            var failures = new List<string>();
            while (applied.Count > 0)
            {
                var item = applied.Pop();
                try
                {
                    if (item.original == null) File.Delete(item.target);
                    else File.Replace(item.original, item.target, null);
                }
                catch (Exception rollbackError) { failures.Add(rollbackError.Message); }
            }
            if (failures.Count > 0)
                throw new IOException("La restauración se interrumpió. Revisa el respaldo " + backup + " · " +
                    String.Join(" · ", failures), error);
            throw;
        }
        finally
        {
            foreach (string file in pending)
            {
                try { File.Delete(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static IDisposable FileLease(string file)
    {
        // Use the writer's existing per-file identity so import cannot overwrite its in-flight edit.
        using (var sha = SHA256.Create())
        {
            string identity = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(
                Path.GetFullPath(file).ToUpperInvariant()))).Replace('/', '_');
            return new TransferLease("RuFFyArcade-UserState-" + identity);
        }
    }

    private sealed class TransferLease : IDisposable
    {
        private readonly Mutex mutex;

        public TransferLease(string name)
        {
            mutex = new Mutex(false, name);
            try
            {
                if (!mutex.WaitOne(TimeSpan.FromSeconds(4)))
                    throw new IOException("Otra instancia está editando la configuración.");
            }
            catch (AbandonedMutexException) { }
            catch { mutex.Dispose(); throw; }
        }

        public void Dispose()
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }

    private static void ValidateConfig(string name, byte[] bytes)
    {
        if (bytes == null || bytes.Length > MaxFile)
            throw new InvalidDataException("El archivo de configuración supera el tamaño admitido.");
        string contents = Utf8.GetString(bytes).TrimStart('\uFEFF');
        if (CredentialField.IsMatch(contents) || DiagnosticCredentialText.Contains(contents))
            throw new InvalidDataException("El archivo " + name + " contiene un posible secreto. Corrige el ajuste antes de transferirlo.");
        if (!name.EndsWith(".json", StringComparison.Ordinal)) return;
        object data = Json().DeserializeObject(contents);
        if (DiagnosticCredentialText.ContainsStructure(data))
            throw new InvalidDataException("El archivo " + name + " contiene un posible secreto. Corrige el ajuste antes de transferirlo.");
        if (name == "Miniaturas-limite.json" && data is int limit && limit >= 0)
            return;
        bool expectsArray = name == "Juegos-manuales.json" || name == "Bibliotecas-locales.json" ||
            name == "Bibliotecas-Steam.json" || name == "Colecciones.json" || name == "Cola-proximos.json" ||
            name == "Sugerencias-excluidas.json";
        if (expectsArray ? !(data is object[]) : !(data is Dictionary<string, object>))
            throw new InvalidDataException("El archivo " + name + " no tiene la estructura esperada.");
    }

    private static byte[] ReadLocalFile(string path)
    {
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (stream.Length > MaxFile) throw new InvalidDataException("El archivo " + Path.GetFileName(path) + " supera el tamaño admitido.");
            return ReadBytes(stream, (int)stream.Length);
        }
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry, int maximum)
    {
        if (entry == null || entry.Length < 0 || entry.Length > maximum)
            throw new InvalidDataException("El paquete contiene un archivo ausente o con un tamaño inválido.");
        using (Stream stream = entry.Open())
            return ReadBytes(stream, (int)entry.Length);
    }

    private static byte[] ReadBytes(Stream stream, int length)
    {
        var result = new byte[length];
        int offset = 0;
        while (offset < result.Length)
        {
            int read = stream.Read(result, offset, result.Length - offset);
            if (read == 0) throw new InvalidDataException("El contenido está incompleto.");
            offset += read;
        }
        if (stream.ReadByte() != -1) throw new InvalidDataException("El contenido supera la longitud esperada.");
        return result;
    }

    private static void Add(ZipArchive archive, string name, byte[] data)
    {
        using (Stream stream = archive.CreateEntry(name).Open())
            stream.Write(data, 0, data.Length);
    }

    private static void NormalPath(string path)
    {
        for (string current = path; !String.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Selecciona una ruta de configuración sin puntos de reanálisis.");
        }
    }

    private static string Digest(byte[] bytes)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
    }

    private static JavaScriptSerializer Json() => new JavaScriptSerializer { MaxJsonLength = MaxFile };

    private sealed class Manifest
    {
        public int Version { get; set; }
        public string CreatedUtc { get; set; }
        public ManifestEntry[] Files { get; set; }
    }

    private sealed class ManifestEntry
    {
        public string Name { get; set; }
        public string Category { get; set; }
        public int Length { get; set; }
        public string Sha256 { get; set; }
    }
}

internal sealed class SettingsTransferPackage
{
    public readonly List<SettingsTransferFile> Files = new List<SettingsTransferFile>();
}

internal sealed class SettingsTransferFile
{
    public readonly string Name;
    public readonly string Category;
    public readonly byte[] Bytes;

    public SettingsTransferFile(string name, string category, byte[] bytes)
    {
        Name = name;
        Category = category;
        Bytes = bytes;
    }
}
