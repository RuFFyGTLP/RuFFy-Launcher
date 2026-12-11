using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal partial class Program
{
    private static readonly SaveProfileStore SaveProfiles = new SaveProfileStore(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RuFFy Arcade", "Partidas"));

    private static bool TryHoldSaveProfile(Entry game, out IDisposable lease)
    {
        return SaveProfiles.TryHold(game.exe, out lease);
    }

    private static void ShowSaveProfiles(Form parent, Entry game)
    {
        using (var dialog = new Form
        {
            Text = "Partidas · " + game.title,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(620, 380),
            MinimumSize = new Size(440, 350),
            AutoScaleMode = AutoScaleMode.Dpi
        })
        using (var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 5
        })
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var hint = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 8),
                Text = "Elige la carpeta de guardado que usa el motor. Los juegos que abren el mismo ejecutable comparten este perfil."
            };
            var folder = new TextBox { Dock = DockStyle.Top, ReadOnly = true, AccessibleName = "Carpeta activa de guardado" };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            var choose = new Button { AutoSize = true, Text = "Elegir carpeta…" };
            var backup = new Button { AutoSize = true, Text = "Crear copia verificada" };
            var restore = new Button { AutoSize = true, Text = "Restaurar selección…" };
            actions.Controls.AddRange(new Control[] { choose, backup, restore });
            var copies = new ListBox { Dock = DockStyle.Fill, AccessibleName = "Copias verificables" };
            var feedback = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0),
                Text = "Selecciona la carpeta de guardado para empezar."
            };
            layout.Controls.Add(hint, 0, 0);
            layout.Controls.Add(folder, 0, 1);
            layout.Controls.Add(actions, 0, 2);
            layout.Controls.Add(copies, 0, 3);
            layout.Controls.Add(feedback, 0, 4);
            dialog.Controls.Add(layout);

            bool busy = false;
            Action updateActions = () =>
            {
                choose.Enabled = !busy;
                backup.Enabled = !busy && folder.Text.Length > 0;
                restore.Enabled = !busy && folder.Text.Length > 0 && copies.SelectedItem != null;
            };
            Action reload = () =>
            {
                folder.Text = SaveProfiles.GetFolder(game.exe) ?? "";
                copies.Items.Clear();
                copies.Items.AddRange(SaveProfiles.ListBackups(game.exe).ToArray());
                if (copies.Items.Count > 0)
                    copies.SelectedIndex = 0;
                updateActions();
            };
            Func<Func<string>, Task> run = async action =>
            {
                busy = true;
                updateActions();
                feedback.Text = "Verificando archivos…";
                try
                {
                    feedback.Text = await Task.Run(action);
                    reload();
                }
                catch (Exception error)
                {
                    feedback.Text = error.Message;
                }
                finally
                {
                    busy = false;
                    updateActions();
                }
            };

            copies.SelectedIndexChanged += (_, _) => updateActions();
            dialog.FormClosing += (_, e) => { e.Cancel = busy; };
            choose.Click += async (_, _) =>
            {
                using (var picker = new FolderBrowserDialog
                {
                    Description = "Selecciona la carpeta que contiene las partidas de este perfil.",
                    SelectedPath = folder.Text, ShowNewFolderButton = false
                })
                {
                    if (picker.ShowDialog(dialog) != DialogResult.OK)
                        return;
                    string selected = picker.SelectedPath;
                    await run(() =>
                    {
                        SaveProfiles.SetFolder(game.exe, selected);
                        return "Carpeta activa registrada para este perfil.";
                    });
                }
            };
            backup.Click += async (_, _) => await run(() =>
            {
                string snapshot = SaveProfiles.Backup(game.exe);
                return "Copia verificada. " + snapshot;
            });
            restore.Click += async (_, _) =>
            {
                string snapshot = copies.SelectedItem as string;
                if (snapshot == null || MessageBox.Show(dialog,
                    "La copia seleccionada sustituirá la carpeta activa. La carpeta anterior se conservará al lado para recuperarla.\n\n" + folder.Text,
                    "Restaurar partidas", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.OK)
                    return;
                await run(() => "Restauración verificada. Carpeta anterior: " + SaveProfiles.Restore(game.exe, snapshot));
            };

            try
            {
                reload();
                if (folder.Text.Length > 0)
                    feedback.Text = "Cierra el juego antes de copiar o restaurar.";
            }
            catch (Exception error)
            {
                feedback.Text = error.Message;
                updateActions();
            }
            dialog.ShowDialog(parent);
        }
    }
}

internal sealed class SaveProfileStore
{
    private const StringComparison PathComparison = StringComparison.OrdinalIgnoreCase;
    private readonly string root;
    private readonly Func<string, bool> isRunning;
    private readonly string profiles;
    private readonly string backups;

    public SaveProfileStore(string root, Func<string, bool> isRunning = null)
    {
        this.root = FullPath(root);
        profiles = Path.Combine(this.root, "Perfiles");
        backups = Path.Combine(this.root, "Copias");
        this.isRunning = isRunning ?? LaunchMonitor.IsExecutableRunning;
    }

    public bool TryHold(string executable, out IDisposable lease)
    {
        lease = null;
        try
        {
            lease = HoldProfile(executable, ProfileKey(executable));
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    public string GetFolder(string executable)
    {
        return ReadFolder(ProfileKey(executable));
    }

    public void SetFolder(string executable, string directory)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        using (Hold("perfiles"))
        {
            RequireStopped(executable);
            string value = ValidateFolder(executable, directory);
            CreateOrdinaryDirectory(profiles);
            foreach (string profile in Directory.GetFiles(profiles, "*.txt"))
            {
                if (String.Equals(Path.GetFileNameWithoutExtension(profile), key, PathComparison))
                    continue;
                CheckOrdinaryPath(profile);
                string other = FullPath(File.ReadAllText(profile));
                if (ContainsPath(other, value) || ContainsPath(value, other))
                    throw new InvalidOperationException("La carpeta se solapa con otro perfil de partidas.");
            }
            WriteProfile(Path.Combine(profiles, key + ".txt"), value);
        }
    }

    public IEnumerable<string> ListBackups(string executable)
    {
        string directory = Path.Combine(backups, ProfileKey(executable));
        if (!Directory.Exists(directory))
            return Array.Empty<string>();
        CheckOrdinaryPath(directory);
        return Directory.GetDirectories(directory, "Copia-*")
            .Where(item => !IsReparsePoint(item))
            .Select(Path.GetFileName)
            .Where(name => name.Length > 6 && !name.EndsWith(".pendiente", StringComparison.Ordinal))
            .OrderByDescending(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    public string Backup(string executable)
    {
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            RequireStopped(executable);
            string source = ActiveFolder(executable, key);
            string destination = Path.Combine(backups, key, "Copia-" + UniqueSuffix());
            string staged = destination + ".pendiente";
            CreateOrdinaryDirectory(Path.GetDirectoryName(destination));
            Directory.CreateDirectory(staged);
            try
            {
                SaveManifest manifest = ReadTree(source);
                if (manifest.Files.Count == 0)
                    throw new InvalidOperationException("La carpeta no contiene archivos de partida para copiar.");
                manifest.Profile = key;
                manifest.SourceDirectory = source;
                string payload = Path.Combine(staged, "Archivos");
                CopyTree(source, payload, manifest);
                VerifyTree(payload, manifest);
                VerifyTree(source, manifest);
                RequireStopped(executable);
                File.WriteAllText(Path.Combine(staged, "Manifiesto.json"),
                    SaveJson().Serialize(manifest), new UTF8Encoding(false));
                Directory.Move(staged, destination);
                return Path.GetFileName(destination);
            }
            finally
            {
                RemoveStage(staged);
            }
        }
    }

    public string Restore(string executable, string snapshot)
    {
        if (String.IsNullOrEmpty(snapshot) || !snapshot.StartsWith("Copia-", StringComparison.Ordinal) ||
            snapshot != Path.GetFileName(snapshot) || snapshot.EndsWith(".pendiente", StringComparison.Ordinal))
            throw new ArgumentException("La copia seleccionada no es válida.");
        string key = ProfileKey(executable);
        using (HoldProfile(executable, key))
        {
            RequireStopped(executable);
            string current = ActiveFolder(executable, key);
            string selected = Path.Combine(backups, key, snapshot);
            string manifestPath = Path.Combine(selected, "Manifiesto.json");
            string payload = Path.Combine(selected, "Archivos");
            CheckOrdinaryPath(manifestPath);
            var manifest = SaveJson().Deserialize<SaveManifest>(File.ReadAllText(manifestPath));
            if (manifest == null || manifest.Version != 1 || manifest.Profile != key ||
                manifest.Files == null || manifest.Files.Count == 0 || manifest.Directories == null)
                throw new InvalidOperationException("El manifiesto no corresponde a una copia válida de este perfil.");
            VerifyTree(payload, manifest);

            string suffix = UniqueSuffix();
            string staged = current + ".RuFFy-preparado-" + suffix;
            string previous = current + ".RuFFy-anterior-" + suffix;
            string journal = JournalPath(key);
            try
            {
                CopyTree(payload, staged, manifest);
                VerifyTree(staged, manifest);
                ReadTree(current, hashFiles: false);
                RequireStopped(executable);
                WriteProfile(journal, suffix);
                Directory.Move(current, previous);
                try
                {
                    Directory.Move(staged, current);
                }
                catch (Exception promotionError)
                {
                    try
                    {
                        Directory.Move(previous, current);
                    }
                    catch (Exception rollbackError)
                    {
                        throw new IOException("La carpeta anterior se conserva en " + previous +
                            ". Windows no pudo devolverla a su ruta: " + rollbackError.Message, promotionError);
                    }
                    throw;
                }
                return previous;
            }
            finally
            {
                RemoveStage(staged);
                if (Directory.Exists(current))
                    DeleteJournal(journal);
            }
        }
    }

    private string ActiveFolder(string executable, string key)
    {
        string directory = ReadFolder(key);
        if (directory == null)
            throw new InvalidOperationException("Elige la carpeta activa de guardado.");
        return ValidateFolder(executable, directory);
    }

    private string ValidateFolder(string executable, string directory, bool allowMissing = false)
    {
        string path = FullPath(directory);
        if (String.Equals(path, FullPath(Path.GetPathRoot(path)), PathComparison) ||
            ContainsPath(path, FullPath(executable)) || ContainsPath(path, root) || ContainsPath(root, path))
            throw new InvalidOperationException("Selecciona una carpeta dedicada a partidas, separada del programa y de sus copias.");
        if (Directory.Exists(path))
            CheckOrdinaryPath(path);
        else if (allowMissing)
            CheckOrdinaryPath(Path.GetDirectoryName(path));
        else
            throw new DirectoryNotFoundException("La carpeta activa de guardado no existe: " + path);
        return path;
    }

    private void RequireStopped(string executable)
    {
        if (isRunning(executable))
            throw new InvalidOperationException("Cierra el juego o emulador de este perfil antes de continuar.");
    }

    private string ReadFolder(string key)
    {
        string path = Path.Combine(profiles, key + ".txt");
        if (!File.Exists(path))
            return null;
        CheckOrdinaryPath(path);
        return FullPath(File.ReadAllText(path));
    }

    private static void WriteProfile(string path, string value)
    {
        string staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] contents = Encoding.UTF8.GetBytes(value);
                stream.Write(contents, 0, contents.Length);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(path))
            {
                CheckOrdinaryPath(path);
                File.Replace(staged, path, null);
            }
            else
                File.Move(staged, path);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    private IDisposable Hold(string key)
    {
        string directory = Path.Combine(root, "Bloqueos");
        CreateOrdinaryDirectory(directory);
        string path = Path.Combine(directory, key + ".lock");
        if (File.Exists(path))
            CheckOrdinaryPath(path);
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private IDisposable HoldProfile(string executable, string key)
    {
        IDisposable lease = Hold(key);
        try
        {
            RecoverInterruptedRestore(executable, key);
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private string JournalPath(string key)
    {
        return Path.Combine(profiles, key + ".restore");
    }

    private void RecoverInterruptedRestore(string executable, string key)
    {
        string journal = JournalPath(key);
        if (!File.Exists(journal))
            return;
        CheckOrdinaryPath(journal);
        string suffix = File.ReadAllText(journal);
        if (!Regex.IsMatch(suffix, @"\A[0-9]{8}-[0-9]{6}-[a-f0-9]{8}\z"))
            throw new IOException("El registro de restauración del perfil es inválido.");
        string path = ReadFolder(key);
        if (path == null)
            throw new IOException("No se encuentra la carpeta del perfil con una restauración pendiente.");
        string current = ValidateFolder(executable, path, allowMissing: true);
        string previous = current + ".RuFFy-anterior-" + suffix;
        if (!Directory.Exists(current))
        {
            RequireStopped(executable);
            CheckOrdinaryPath(previous);
            Directory.Move(previous, current);
        }
        RemoveStage(current + ".RuFFy-preparado-" + suffix);
        DeleteJournal(journal);
    }

    private static void DeleteJournal(string journal)
    {
        try { File.Delete(journal); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static SaveManifest ReadTree(string directory, bool hashFiles = true)
    {
        CheckOrdinaryPath(directory);
        var result = new SaveManifest();
        var pending = new Stack<string>();
        pending.Push(directory);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            RejectReparsePoint(current);
            foreach (string child in Directory.EnumerateFileSystemEntries(current))
            {
                FileAttributes attributes = File.GetAttributes(child);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    RejectReparsePoint(child);
                string relative = child.Substring(directory.Length + 1);
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    result.Directories.Add(relative);
                    pending.Push(child);
                }
                else if (hashFiles)
                {
                    RejectReparsePoint(child);
                    using (var stream = new FileStream(child, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var sha = SHA256.Create())
                    {
                        result.Files.Add(relative, BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""));
                    }
                }
            }
        }
        return result;
    }

    private static void CopyTree(string source, string destination, SaveManifest manifest)
    {
        CheckOrdinaryPath(source);
        CheckOrdinaryPath(Path.GetDirectoryName(destination));
        Directory.CreateDirectory(destination);
        foreach (string directory in manifest.Directories)
            Directory.CreateDirectory(Path.Combine(destination, directory));
        foreach (string name in manifest.Files.Keys)
        {
            string from = Path.Combine(source, name);
            CheckOrdinaryPath(from);
            File.Copy(from, Path.Combine(destination, name), overwrite: false);
        }
    }

    private static void VerifyTree(string source, SaveManifest expected)
    {
        SaveManifest actual = ReadTree(source);
        if (!new HashSet<string>(actual.Directories, StringComparer.Ordinal).SetEquals(expected.Directories) ||
            actual.Files.Count != expected.Files.Count ||
            expected.Files.Any(pair => !actual.Files.TryGetValue(pair.Key, out string hash) ||
                                       !String.Equals(hash, pair.Value, StringComparison.Ordinal)))
            throw new IOException("La verificación de archivos falló. Se conserva la carpeta activa.");
    }

    private static JavaScriptSerializer SaveJson()
    {
        return new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
    }

    private static string UniqueSuffix()
    {
        return DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
            Guid.NewGuid().ToString("N").Substring(0, 8);
    }

    private static string ProfileKey(string executable)
    {
        if (String.IsNullOrWhiteSpace(executable) || !Path.IsPathRooted(executable))
            throw new ArgumentException("Este perfil necesita una ruta de ejecutable.");
        using (var sha = SHA256.Create())
        {
            byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(FullPath(executable).ToUpperInvariant()));
            return BitConverter.ToString(digest).Replace("-", "");
        }
    }

    private static string FullPath(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool ContainsPath(string directory, string child)
    {
        return String.Equals(directory, child, PathComparison) ||
            child.StartsWith(directory + Path.DirectorySeparatorChar, PathComparison);
    }

    private static void CheckOrdinaryPath(string path)
    {
        for (string next = path; !String.IsNullOrEmpty(next); next = Path.GetDirectoryName(next))
            RejectReparsePoint(next);
    }

    private static void CreateOrdinaryDirectory(string path)
    {
        string parent = Path.GetDirectoryName(path);
        if (parent != null)
            CreateOrdinaryDirectory(parent);
        if (!Directory.Exists(path))
            Directory.CreateDirectory(path);
        RejectReparsePoint(path);
    }

    private static bool IsReparsePoint(string path)
    {
        return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
    }

    private static void RejectReparsePoint(string path)
    {
        if (IsReparsePoint(path))
            throw new IOException("No se permiten enlaces ni puntos de reanálisis en una carpeta de partidas: " + path);
    }

    private static void RemoveStage(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
                return;
            RejectReparsePoint(directory);
            foreach (string file in Directory.EnumerateFiles(directory))
            {
                RejectReparsePoint(file);
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            foreach (string child in Directory.EnumerateDirectories(directory))
                RemoveStage(child);
            Directory.Delete(directory);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

internal sealed class SaveManifest
{
    public int Version { get; set; } = 1;
    public string Profile { get; set; }
    public string SourceDirectory { get; set; }
    public List<string> Directories { get; set; } = new List<string>();
    public Dictionary<string, string> Files { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
