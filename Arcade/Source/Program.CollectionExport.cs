using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class CollectionExportField
{
    internal string Key { get; }
    internal string Caption { get; }
    internal Func<Entry, string> Value { get; }

    internal CollectionExportField(string key, string caption, Func<Entry, string> value)
    {
        Key = key;
        Caption = caption;
        Value = value;
    }
}

internal partial class Program
{
    private static string FormatCollectionExport(string collectionName, IReadOnlyList<Entry> members,
        IReadOnlyList<CollectionExportField> fields, bool json)
    {
        if (fields.Count == 0)
            throw new InvalidOperationException("Selecciona al menos un campo para exportar.");

        if (json)
        {
            return SteamJson().Serialize(new
            {
                version = 1,
                coleccion = DiagnosticCredentialText.Redact(collectionName),
                campos = fields.Select(field => field.Key).ToArray(),
                juegos = members.Select(entry => fields.ToDictionary(field => field.Key,
                    field => DiagnosticCredentialText.Redact(field.Value(entry)) ?? "")).ToArray()
            });
        }

        string header = String.Join(",", fields.Select(field => CollectionCsvCell(field.Caption)));
        IEnumerable<string> lines = members.Select(entry =>
            String.Join(",", fields.Select(field => CollectionCsvCell(field.Value(entry)))));
        return "\ufeff" + String.Join("\r\n", new[] { header }.Concat(lines)) + "\r\n";
    }

    private static string CollectionCsvCell(string value)
    {
        value = DiagnosticCredentialText.Redact(value) ?? "";
        string first = value.TrimStart();
        if (first.Length > 0 && "=+-@".IndexOf(first[0]) >= 0 ||
            value.Length > 0 && (value[0] == '\t' || value[0] == '\r' || value[0] == '\n'))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private static string CollectionFileName(string name)
    {
        var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
        string safe = new string((DiagnosticCredentialText.Redact(name) ?? "").Where(ch => !invalid.Contains(ch)).Take(65).ToArray()).Trim(' ', '.');
        return safe.Length == 0 ? "RuFFy Arcade - Colección" : "RuFFy Arcade - " + safe;
    }

    private static bool ShowCollectionExport(Form parent, string collectionName, IEnumerable<Entry> catalogueMembers,
        Func<Entry, bool> isFavorite, Func<Entry, string> state, IReadOnlyDictionary<string, PlayProgressMark> progress = null)
    {
        Entry[] members = catalogueMembers.ToArray();
        PlayProgressMark Mark(Entry entry) => progress != null && progress.TryGetValue(GameGroupId(entry), out PlayProgressMark mark)
            ? mark : null;
        var available = new[]
        {
            new CollectionExportField("titulo", "Título", entry => entry.title),
            new CollectionExportField("plataforma", "Plataforma", Source),
            new CollectionExportField("sistema", "Sistema", entry => entry.system),
            new CollectionExportField("genero", "Género", entry => entry.genre),
            new CollectionExportField("id", "Identificador", entry => entry.id),
            new CollectionExportField("instalacion", "Estado de instalación", state),
            new CollectionExportField("favorito", "Favorito", entry => isFavorite(entry) ? "Sí" : "No"),
            new CollectionExportField("progreso", "Progreso", entry => PlayProgressLabel(Mark(entry)?.Status ?? PlayProgressStatus.None)),
            new CollectionExportField("progreso_utc", "Fecha del progreso (UTC)",
                entry => Mark(entry)?.ChangedUtc.ToString("o", CultureInfo.InvariantCulture))
        };

        using (var dialog = new Form
        {
            Text = "Exportar colección", ClientSize = new Size(460, 390), MinimumSize = new Size(370, 310),
            StartPosition = FormStartPosition.CenterParent, BackColor = GSide, ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var heading = GLabel(collectionName + " · " + members.Length + " fichas", 11f, GInk);
            heading.AutoSize = true;
            var fields = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, AccessibleName = "Campos a exportar" };
            for (int i = 0; i < available.Length; i++)
                fields.Items.Add(available[i].Caption, i == 0 || i == 1 || i == 4);
            var status = GLabel("Elige los campos. El formato se selecciona al guardar.", 9f, GFog);
            status.AutoSize = true;
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            Button save = GButton("Guardar archivo…", true);
            save.AutoSize = true;
            save.MinimumSize = new Size(135, 35);
            actions.Controls.Add(save);
            layout.Controls.Add(heading, 0, 0);
            layout.Controls.Add(fields, 0, 1);
            layout.Controls.Add(status, 0, 2);
            layout.Controls.Add(actions, 0, 3);

            save.Click += (_, __) =>
            {
                CollectionExportField[] selected = fields.CheckedIndices.Cast<int>().Select(i => available[i]).ToArray();
                if (selected.Length == 0)
                {
                    status.Text = "Selecciona un campo para exportar.";
                    return;
                }
                using (var picker = new SaveFileDialog
                {
                    FileName = CollectionFileName(collectionName), Filter = "CSV (*.csv)|*.csv|JSON (*.json)|*.json",
                    AddExtension = true, OverwritePrompt = true, RestoreDirectory = true
                })
                {
                    if (picker.ShowDialog(dialog) != DialogResult.OK)
                        return;
                    try
                    {
                        bool json = picker.FilterIndex == 2;
                        string extension = json ? ".json" : ".csv";
                        if (!String.Equals(Path.GetExtension(picker.FileName), extension, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("La extensión y el formato deben coincidir.");
                        WriteAtomic(picker.FileName, FormatCollectionExport(collectionName, members, selected, json));
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                        error is ArgumentException || error is InvalidOperationException)
                    {
                        status.Text = error.Message;
                    }
                }
            };
            return dialog.ShowDialog(parent) == DialogResult.OK;
        }
    }
}
