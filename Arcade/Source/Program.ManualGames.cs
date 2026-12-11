using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal partial class Program
{
    private static string ManualGamesPath => Path.Combine(Home, "Juegos-manuales.json");
    private static Dictionary<string, Entry> manualGames = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, Entry> ReadManualGames(string json)
    {
        if (String.IsNullOrWhiteSpace(json))
            return new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        var entries = SteamJson().Deserialize<Entry[]>(json);
        return (entries ?? Array.Empty<Entry>()).ToDictionary(entry => entry.id, StringComparer.OrdinalIgnoreCase);
    }

    private static void MergeManualGames(List<Entry> catalog)
    {
        var entries = ReadManualGames(LibraryUserState.Read(ManualGamesPath));
        var existing = new HashSet<string>(catalog.Select(entry => entry.id), StringComparer.OrdinalIgnoreCase);
        foreach (Entry entry in entries.Values)
        {
            if (entry.id.StartsWith("manual-", StringComparison.Ordinal) && existing.Add(entry.id))
                catalog.Add(entry);
        }
        manualGames = entries;
    }

    private static bool IsManualGameRoute(Entry entry, string exe)
    {
        return entry.id != null && manualGames.TryGetValue(entry.id, out Entry original) &&
            String.Equals(exe, original.exe, StringComparison.OrdinalIgnoreCase);
    }

    [DllImport("shell32.dll", EntryPoint = "CommandLineToArgvW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CommandLineToArgvW(string commandLine, out int argc);

    [DllImport("kernel32.dll", EntryPoint = "LocalFree")]
    private static extern IntPtr LocalFree(IntPtr pointer);

    private static string[] ManualArguments(string arguments)
    {
        IntPtr values = CommandLineToArgvW("arcade.exe " + arguments, out int count);
        if (values == IntPtr.Zero)
            throw new System.ComponentModel.Win32Exception();
        try
        {
            return Enumerable.Range(1, count - 1).Select(index =>
                Marshal.PtrToStringUni(Marshal.ReadIntPtr(values, index * IntPtr.Size))).ToArray();
        }
        finally { LocalFree(values); }
    }

    private static void ShowManualGameEditor(Form parent)
    {
        using (var dialog = new Form
        {
            Text = "Ficha de juego local", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(640, 320), MinimumSize = new Size(500, 300),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            dialog.Controls.Add(layout);
            var selection = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            var entries = ReadManualGames(LibraryUserState.Read(ManualGamesPath)).Values.OrderBy(entry => entry.title).ToArray();
            selection.Items.AddRange(new[] { "Nueva ficha" }.Concat(entries.Select(entry => entry.title)).ToArray());
            void Field(string name, Control input, int row)
            {
                var label = GLabel(name, 10f, GInk);
                label.Dock = DockStyle.Fill;
                input.Dock = DockStyle.Fill;
                input.AccessibleName = name;
                layout.Controls.Add(label, 0, row);
                layout.Controls.Add(input, 1, row);
            }

            var title = new TextBox();
            var exe = new TextBox();
            var arguments = new TextBox();
            var folder = new TextBox();
            Field("Editar", selection, 0);
            Field("Título", title, 1);
            Field("Ejecutable", exe, 2);
            Field("Argumentos", arguments, 3);
            Field("Carpeta de trabajo", folder, 4);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            layout.Controls.Add(actions, 0, 5);
            layout.SetColumnSpan(actions, 2);
            var status = GLabel("", 9f, GFog);
            status.Dock = DockStyle.Fill;
            layout.Controls.Add(status, 0, 6);
            layout.SetColumnSpan(status, 2);

            selection.SelectedIndexChanged += (_, _) =>
            {
                Entry selected = selection.SelectedIndex > 0 ? entries[selection.SelectedIndex - 1] : null;
                title.Text = selected?.title ?? "";
                exe.Text = selected?.exe ?? "";
                arguments.Text = String.Join(" ", (selected?.args ?? Array.Empty<string>()).Select(Quote));
                folder.Text = selected?.workingDirectory ?? "";
            };
            selection.SelectedIndex = 0;
            void Button(string caption, EventHandler click)
            {
                var button = GButton(caption);
                button.AutoSize = true;
                button.MinimumSize = new Size(130, 32);
                button.Click += click;
                actions.Controls.Add(button);
            }

            Button("Elegir archivo…", (_, _) =>
            {
                if (!SelectFile(dialog, "Seleccionar juego o acceso directo",
                    "Juego o acceso (*.exe;*.lnk)|*.exe;*.lnk", out string path))
                    return;

                try
                {
                    if (Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                        dynamic link = shell.CreateShortcut(path);
                        exe.Text = link.TargetPath;
                        arguments.Text = link.Arguments;
                        folder.Text = link.WorkingDirectory;
                    }
                    else
                    {
                        exe.Text = path;
                        folder.Text = Path.GetDirectoryName(path);
                    }
                    if (String.IsNullOrWhiteSpace(title.Text))
                        title.Text = Path.GetFileNameWithoutExtension(path);
                }
                catch (Exception error) { status.Text = "No se pudo leer el acceso. " + error.Message; }
            });

            void Save(bool draft)
            {
                try
                {
                    string name = title.Text.Trim();
                    if (name.Length == 0) throw new InvalidOperationException("Indica el título de la ficha.");
                    string target = exe.Text.Trim();
                    string working = folder.Text.Trim();
                    string[] args = ManualArguments(arguments.Text);
                    if (!draft && (!Path.IsPathRooted(target) || !File.Exists(target) ||
                        !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Elige un ejecutable que exista o guarda la ficha como borrador.");
                    if (!draft && working.Length > 0 && !Directory.Exists(working))
                        throw new InvalidOperationException("La carpeta de trabajo no existe.");
                    if (!draft && args.Any(arg => arg.IndexOfAny(new[] { '\r', '\n', '"' }) >= 0))
                        throw new InvalidOperationException("Revisa los caracteres de los argumentos.");

                    string id = selection.SelectedIndex > 0 ? entries[selection.SelectedIndex - 1].id :
                        "manual-" + Guid.NewGuid().ToString("N");
                    var game = new Entry
                    {
                        id = id, title = name, system = "PC", engine = "Acceso manual",
                        exe = draft ? "" : Path.GetFullPath(target), args = args,
                        workingDirectory = working.Length == 0 ? null : working,
                        note = draft ? "Borrador. Completa la ruta desde el editor de fichas locales." : null
                    };
                    LibraryUserState.Update(ManualGamesPath, current =>
                    {
                        var updated = ReadManualGames(current);
                        updated[id] = game;
                        return SteamJson().Serialize(updated.Values.ToArray());
                    });
                    dialog.DialogResult = DialogResult.OK;
                }
                catch (Exception error) { status.Text = error.Message; }
            }

            Button("Guardar ficha", (_, _) => Save(false));
            Button("Guardar borrador", (_, _) => Save(true));
            dialog.ShowDialog(parent);
        }
    }
}
