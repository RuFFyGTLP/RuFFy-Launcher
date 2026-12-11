using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class InstallationMeasurement
{
    internal long Bytes { get; set; }
    internal bool Partial { get; set; }

    internal static InstallationMeasurement Read(string path, bool directory, CancellationToken token)
    {
        var result = new InstallationMeasurement();
        var pending = new Stack<string>();
        pending.Push(path);
        while (pending.Count != 0)
        {
            token.ThrowIfCancellationRequested();
            string current = pending.Pop();
            try
            {
                FileAttributes attributes = File.GetAttributes(current);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    result.Partial = true;
                    continue;
                }

                if (directory && (attributes & FileAttributes.Directory) != 0)
                {
                    foreach (string child in Directory.EnumerateFileSystemEntries(current))
                    {
                        token.ThrowIfCancellationRequested();
                        pending.Push(child);
                    }
                }
                else
                    result.Bytes = checked(result.Bytes + new FileInfo(current).Length);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                result.Partial = true;
            }
        }
        return result;
    }

    internal string Describe(bool directory)
    {
        return (Bytes >= 1048576
            ? (Bytes / 1048576d).ToString("0.#", CultureInfo.CurrentCulture) + " MiB"
            : Bytes.ToString("N0", CultureInfo.CurrentCulture) + " bytes") +
            (!directory ? " · ejecutable" : "") + (Partial ? " · parcial" : "");
    }
}

internal partial class Program
{
    private sealed class InstallationChoice
    {
        internal Entry Entry;
        internal string Path;
        internal bool Directory;
        internal DateTimeOffset? LastSession;
    }

    private static InstallationChoice[] FindInstallations(IEnumerable<Entry> games, Entry selection)
    {
        string group = GameGroupId(selection);
        var sessions = SessionHistoryReader.Read(Path.Combine(Home, "Historial-arranques.tsv"), null)
            .Where(item => item.Observed && !String.IsNullOrWhiteSpace(item.EditionId))
            .GroupBy(item => item.EditionId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(item => item.Key, item => item.Max(session => session.ProcessStarted ?? session.Started), StringComparer.OrdinalIgnoreCase);
        var choices = new List<InstallationChoice>();
        foreach (Entry entry in games.Where(entry => !entry.ownedOnly && GameGroupId(entry) == group))
        {
            Entry resolved = ResolvePortableRoute(entry);
            string installationRoot = VerifiedStoreObservationFolder(entry);
            if (IsSteamEntry(resolved))
            {
                SteamRequirement(resolved, out installationRoot);
                if (installationRoot == null) continue;
            }
            if (installationRoot == null && (IsAppsFolderEntry(resolved) ||
                String.Equals(Path.GetFileName(resolved.exe), "GalaxyClient.exe", StringComparison.OrdinalIgnoreCase)))
                continue;

            string path = installationRoot ?? resolved.exe;
            bool folder = installationRoot != null;
            if (String.IsNullOrWhiteSpace(path) || !(folder ? Directory.Exists(path) : File.Exists(path)))
                continue;
            choices.Add(new InstallationChoice
            {
                Entry = entry, Path = Path.GetFullPath(path), Directory = folder,
                LastSession = sessions.TryGetValue(entry.id, out DateTimeOffset last) ? (DateTimeOffset?)last : null
            });
        }
        return choices.GroupBy(choice => choice.Path, StringComparer.OrdinalIgnoreCase)
            .Select(variants => variants.OrderByDescending(row => row.Entry.id == selection.id).First()).ToArray();
    }

    private static Entry ShowInstallationComparison(Form parent, IEnumerable<Entry> games, Entry selection)
    {
        if (selection == null) return null;
        InstallationChoice[] choices = FindInstallations(games, selection);
        using var dialog = new Form
        {
            Text = "Comparar instalaciones · " + selection.title, Width = 990, Height = 410,
            MinimumSize = new System.Drawing.Size(620, 340), StartPosition = FormStartPosition.CenterParent,
            AutoScaleMode = AutoScaleMode.Dpi
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var caption = new Label
        {
            AutoSize = true, Dock = DockStyle.Fill,
            Text = choices.Length < 2 ? "No se detectaron varias rutas instaladas para este grupo." :
                "La fecha se refiere a la última sesión observada por Arcade para cada edición."
        };
        var rows = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, MultiSelect = false, Dock = DockStyle.Fill, AccessibleName = "Instalaciones del juego" };
        rows.Columns.Add("Plataforma", 115);
        rows.Columns.Add("Unidad", 60);
        rows.Columns.Add("Ruta", 380);
        rows.Columns.Add("Tamaño", 150);
        rows.Columns.Add("Última sesión", 150);
        foreach (InstallationChoice choice in choices)
        {
            var row = new ListViewItem(new[] { Source(choice.Entry), Path.GetPathRoot(choice.Path), choice.Path, "Por calcular",
                choice.LastSession?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? "Sin registro" }) { Tag = choice };
            rows.Items.Add(row);
        }
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var measure = new Button { AutoSize = true, Text = "Calcular tamaños", Enabled = choices.Length != 0 };
        var prefer = new Button { AutoSize = true, Text = "Elegir ruta preferida", Enabled = false };
        buttons.Controls.AddRange(new Control[] { measure, prefer });
        layout.Controls.Add(caption, 0, 0);
        layout.Controls.Add(rows, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        dialog.Controls.Add(layout);
        using var cancel = new CancellationTokenSource();
        CancellationToken token = cancel.Token;
        dialog.FormClosing += (_, _) => cancel.Cancel();
        rows.SelectedIndexChanged += (_, _) => prefer.Enabled = rows.SelectedItems.Count == 1 &&
            Reason(((InstallationChoice)rows.SelectedItems[0].Tag).Entry).Length == 0;
        measure.Click += async (_, _) =>
        {
            measure.Enabled = false;
            try
            {
                foreach (ListViewItem row in rows.Items)
                {
                    var choice = (InstallationChoice)row.Tag;
                    var size = await Task.Run(() => InstallationMeasurement.Read(choice.Path, choice.Directory, token), token);
                    if (dialog.IsDisposed || token.IsCancellationRequested) return;
                    row.SubItems[3].Text = size.Describe(choice.Directory);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { if (!dialog.IsDisposed) caption.Text = error.Message; }
            finally { if (!dialog.IsDisposed) measure.Enabled = choices.Length != 0; }
        };
        Entry selected = null;
        prefer.Click += (_, _) =>
        {
            if (rows.SelectedItems.Count != 1) return;
            try
            {
                selected = ((InstallationChoice)rows.SelectedItems[0].Tag).Entry;
                string issue = Reason(selected);
                if (issue.Length != 0)
                    throw new InvalidOperationException(issue);
                RememberEdition(selected);
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception error) { caption.Text = error.Message; }
        };
        return dialog.ShowDialog(parent) == DialogResult.OK ? selected : null;
    }
}
