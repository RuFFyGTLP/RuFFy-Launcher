using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class ManualMetadata
    {
        public string Title { get; set; }
        public string[] Aliases { get; set; }
        public string Genre { get; set; }
        public string Series { get; set; }
        public int? SeriesOrder { get; set; }
        public int? ReleaseYear { get; set; }
        public string Platform { get; set; }
        public string[] Tags { get; set; }
        public bool? Hidden { get; set; }
    }

    private static string ManualMetadataPath => Path.Combine(Home, "Metadatos-manuales.json");

    private static Dictionary<string, ManualMetadata> ReadManualMetadata(string json)
    {
        return String.IsNullOrWhiteSpace(json) ? new Dictionary<string, ManualMetadata>() :
            SteamJson().Deserialize<Dictionary<string, ManualMetadata>>(json) ?? new Dictionary<string, ManualMetadata>();
    }

    private static void ApplyManualMetadata(IEnumerable<Entry> entries)
    {
        var overrides = ReadManualMetadata(LibraryUserState.Read(ManualMetadataPath));
        foreach (Entry entry in entries)
        {
            if (!overrides.TryGetValue(entry.id, out ManualMetadata metadata) || metadata == null)
                continue;
            string[] priorAliases = entry.aliases ?? Array.Empty<string>();
            entry.originalTitle = entry.title;
            bool changesTitle = !String.IsNullOrWhiteSpace(metadata.Title);
            if (changesTitle)
                entry.title = metadata.Title;
            entry.aliases = (metadata.Aliases ?? Array.Empty<string>()).Concat(
                priorAliases).Concat(changesTitle ? new[] { entry.originalTitle } : Array.Empty<string>())
                .Where(alias => !String.IsNullOrWhiteSpace(alias)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (!String.IsNullOrWhiteSpace(metadata.Genre))
                entry.genre = metadata.Genre;
            if (!String.IsNullOrWhiteSpace(metadata.Series))
                entry.series = metadata.Series;
            if (metadata.SeriesOrder.HasValue)
                entry.seriesOrder = metadata.SeriesOrder;
            if (metadata.ReleaseYear.HasValue)
                entry.releaseYear = metadata.ReleaseYear;
            if (!String.IsNullOrWhiteSpace(metadata.Platform))
                entry.system = metadata.Platform;
            if (metadata.Tags != null)
                entry.tags = metadata.Tags;
            if (metadata.Hidden.HasValue)
                entry.hidden = metadata.Hidden.Value;
            MarkManualMetadata(entry, metadata, priorAliases);
        }
    }

    private static void ShowManualMetadataEditor(Form parent, IEnumerable<Entry> games)
    {
        using (var dialog = new Form
        {
            Text = "Editar metadatos de un juego", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(645, 490), MinimumSize = new Size(500, 380),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 11, Padding = new Padding(12) };
            for (int i = 0; i < 11; i++) layout.RowStyles.Add(new RowStyle(i == 1 ? SizeType.Percent : SizeType.AutoSize, i == 1 ? 100 : 0));
            dialog.Controls.Add(layout);
            var search = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Buscar ficha para editar" };
            var list = new ListBox { Dock = DockStyle.Fill, FormattingEnabled = true, IntegralHeight = false, AccessibleName = "Juegos" };
            list.Format += (_, e) =>
            {
                if (e.ListItem is Entry entry) e.Value = entry.title + " · " + Source(entry);
            };
            layout.Controls.Add(search, 0, 0);
            layout.Controls.Add(list, 0, 1);
            var source = GLabel("", 9f, GFog);
            source.AutoSize = true;
            layout.Controls.Add(source, 0, 2);
            TextBox Field(string caption, int row)
            {
                var group = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill, AutoSize = true };
                group.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
                group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                group.Controls.Add(GLabel(caption, 9f, GInk), 0, 0);
                var input = new TextBox { Dock = DockStyle.Fill, AccessibleName = caption };
                group.Controls.Add(input, 1, 0);
                layout.Controls.Add(group, 0, row);
                return input;
            }
            TextBox title = Field("Título visible", 3);
            TextBox aliases = Field("Alias separados por |", 4);
            TextBox genre = Field("Género", 5);
            TextBox series = Field("Saga", 6);
            TextBox sequence = Field("Orden en la saga", 7);
            TextBox year = Field("Año de publicación", 8);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            layout.Controls.Add(buttons, 0, 9);
            var status = GLabel("", 9f, GFog);
            status.AutoSize = true;
            layout.Controls.Add(status, 0, 10);
            var save = GButton("Guardar cambios", true);
            var reset = GButton("Restaurar datos de origen");
            var origins = GButton("Origen por campo");
            var offline = GButton("Importar datos locales…");
            foreach (Button button in new[] { save, reset, origins, offline })
            {
                button.AutoSize = true;
                button.MinimumSize = new Size(140, 32);
                buttons.Controls.Add(button);
            }

            Entry[] ordered = games.OrderBy(SortTitle).ToArray();
            void DisplaySelection()
            {
                Entry entry = list.SelectedItem as Entry;
                save.Enabled = reset.Enabled = origins.Enabled = entry != null;
                if (entry == null)
                {
                    source.Text = title.Text = aliases.Text = genre.Text = series.Text = sequence.Text = year.Text = "";
                    return;
                }
                var existing = ReadManualMetadata(LibraryUserState.Read(ManualMetadataPath));
                existing.TryGetValue(entry.id, out ManualMetadata metadata);
                source.Text = "Origen: " + Source(entry) + " · Título de origen: " + (entry.originalTitle ?? entry.title);
                title.Text = metadata?.Title ?? "";
                aliases.Text = String.Join(" | ", metadata?.Aliases ?? Array.Empty<string>());
                genre.Text = metadata?.Genre ?? "";
                series.Text = metadata?.Series ?? "";
                sequence.Text = metadata?.SeriesOrder?.ToString() ?? "";
                year.Text = metadata?.ReleaseYear?.ToString() ?? "";
            }
            void Filter()
            {
                string query = Searchable(search.Text);
                list.BeginUpdate();
                list.Items.Clear();
                list.Items.AddRange(ordered.Where(entry => Searchable(entry.title).Contains(query)).ToArray());
                list.EndUpdate();
            }
            list.SelectedIndexChanged += (_, _) =>
            {
                try { DisplaySelection(); }
                catch (Exception error) { status.Text = error.Message; }
            };
            search.TextChanged += (_, _) => Filter();
            void Save(bool clear)
            {
                if (!(list.SelectedItem is Entry entry)) return;
                try
                {
                    int? Number(TextBox field, string caption)
                    {
                        if (String.IsNullOrWhiteSpace(field.Text)) return null;
                        if (Int32.TryParse(field.Text, out int value) && value > 0) return value;
                        throw new InvalidOperationException(caption + " debe ser un número entero positivo.");
                    }
                    LibraryUserState.Update(ManualMetadataPath, json =>
                    {
                        var values = ReadManualMetadata(json);
                        if (clear) values.Remove(entry.id);
                        else
                        {
                            values.TryGetValue(entry.id, out ManualMetadata saved);
                            saved ??= new ManualMetadata();
                            saved.Title = title.Text.Trim();
                            saved.Aliases = aliases.Text.Split('|').Select(alias => alias.Trim()).Where(alias => alias.Length != 0)
                                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                            saved.Genre = genre.Text.Trim();
                            saved.Series = series.Text.Trim();
                            saved.SeriesOrder = Number(sequence, "El orden en la saga");
                            saved.ReleaseYear = Number(year, "El año");
                            values[entry.id] = saved;
                        }
                        return SteamJson().Serialize(values);
                    });
                    status.Text = "Cambios guardados. La biblioteca se recargará al salir de Gestionar plataformas.";
                    DisplaySelection();
                }
                catch (Exception error) { status.Text = error.Message; }
            }
            save.Click += (_, _) => Save(false);
            reset.Click += (_, _) => Save(true);
            origins.Click += (_, _) =>
            {
                if (list.SelectedItem is Entry entry) ShowMetadataOrigins(dialog, entry);
            };
            offline.Click += (_, _) =>
            {
                if (ShowOfflineMetadataImport(dialog, ordered))
                    status.Text = "Paquete guardado. Se aplicará al volver a la biblioteca.";
            };
            Filter();
            DisplaySelection();
            if (offlineMetadataIssue != null) status.Text = offlineMetadataIssue;
            dialog.ShowDialog(parent);
        }
    }
}
