using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class OfflineMetadataBundle
    {
        public int Version { get; set; }
        public string Source { get; set; }
        public OfflineMetadataGame[] Games { get; set; }
    }

    private sealed class OfflineMetadataGame
    {
        public string Id { get; set; }
        public string Genre { get; set; }
        public string Series { get; set; }
        public int? SeriesOrder { get; set; }
        public int? ReleaseYear { get; set; }
        public string[] Aliases { get; set; }
        public string[] Tags { get; set; }
    }

    private const int OfflineMetadataLimit = 4 * 1024 * 1024;
    private static string OfflineMetadataPath => Path.Combine(Home, "Metadatos-externos-locales.json");
    private static string offlineMetadataIssue;

    private static OfflineMetadataBundle ReadOfflineMetadata(string text)
    {
        if (String.IsNullOrWhiteSpace(text)) return null;
        if (text.Length > OfflineMetadataLimit) throw new InvalidDataException("El paquete de metadatos supera 4 MiB.");
        var payload = SteamJson().DeserializeObject(text) as Dictionary<string, object>;
        if (payload == null || !payload.TryGetValue("Version", out object version) || !(version is int current) || current != 1 ||
            !payload.TryGetValue("Source", out object rawSource) || !(rawSource is string source) ||
            !payload.TryGetValue("Games", out object rawGames) || !(rawGames is object[] rows) ||
            payload.Keys.Any(key => key != "Version" && key != "Source" && key != "Games"))
            throw new InvalidDataException("Usa un paquete con Version 1, Source y Games.");

        string Label(string value, int limit, string field)
        {
            value = value?.Trim();
            if (value == null || value.Length == 0 || value.Length > limit || value.Any(Char.IsControl))
                throw new InvalidDataException("Valor inválido en " + field + ".");
            return value;
        }
        string OptionalText(Dictionary<string, object> row, string field)
        {
            if (!row.TryGetValue(field, out object raw) || raw == null) return null;
            return Label(raw as string, 120, field);
        }
        int? OptionalNumber(Dictionary<string, object> row, string field, int max)
        {
            if (!row.TryGetValue(field, out object raw) || raw == null) return null;
            if (!(raw is int number) || number <= 0 || number > max)
                throw new InvalidDataException("Valor inválido en " + field + ".");
            return number;
        }
        string[] OptionalList(Dictionary<string, object> row, string field)
        {
            if (!row.TryGetValue(field, out object raw) || raw == null) return null;
            if (!(raw is object[] values) || values.Length > 30)
                throw new InvalidDataException("Valor inválido en " + field + ".");
            return values.Select(value => Label(value as string, 120, field)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        var games = new List<OfflineMetadataGame>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fields = new HashSet<string>(new[] { "Id", "Genre", "Series", "SeriesOrder", "ReleaseYear", "Aliases", "Tags" });
        foreach (object row in rows)
        {
            if (!(row is Dictionary<string, object> record) || record.Keys.Any(key => !fields.Contains(key)) ||
                !record.TryGetValue("Id", out object rawId))
                throw new InvalidDataException("Una ficha del paquete contiene campos inesperados.");
            string id = Label(rawId as string, 220, "Id");
            if (!ids.Add(id))
                throw new InvalidDataException("El paquete contiene una ficha duplicada.");
            games.Add(new OfflineMetadataGame
            {
                Id = id, Genre = OptionalText(record, "Genre"), Series = OptionalText(record, "Series"),
                SeriesOrder = OptionalNumber(record, "SeriesOrder", 100000), ReleaseYear = OptionalNumber(record, "ReleaseYear", 9999),
                Aliases = OptionalList(record, "Aliases"), Tags = OptionalList(record, "Tags")
            });
        }
        return new OfflineMetadataBundle { Version = 1, Source = Label(source, 80, "Source"), Games = games.ToArray() };
    }

    private static void ApplyOfflineMetadata(IEnumerable<Entry> entries)
    {
        offlineMetadataIssue = null;
        try
        {
            OfflineMetadataBundle package = ReadOfflineMetadata(LibraryUserState.Read(OfflineMetadataPath));
            if (package != null) ApplyOfflineMetadataBundle(entries, package);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidDataException || error is InvalidOperationException || error is ArgumentException)
        {
            offlineMetadataIssue = "El archivo Metadatos-externos-locales.json necesita revisión. Importa una copia válida.";
        }
    }

    private static void ApplyOfflineMetadataBundle(IEnumerable<Entry> entries, OfflineMetadataBundle bundle)
    {
        var index = bundle.Games.ToDictionary(game => game.Id, StringComparer.OrdinalIgnoreCase);
        foreach (Entry entry in entries)
        {
            if (!index.TryGetValue(entry.id, out OfflineMetadataGame external)) continue;
            CaptureMetadataValues(entry, CatalogMetadataSource(entry));
            if (String.IsNullOrWhiteSpace(entry.genre)) entry.genre = external.Genre;
            if (String.IsNullOrWhiteSpace(entry.series)) entry.series = external.Series;
            if (!entry.seriesOrder.HasValue && !String.IsNullOrWhiteSpace(entry.series) &&
                (external.Series == null || String.Equals(entry.series, external.Series, StringComparison.OrdinalIgnoreCase)))
                entry.seriesOrder = external.SeriesOrder;
            entry.releaseYear ??= external.ReleaseYear;
            if (!(entry.aliases?.Length > 0) && external.Aliases?.Length > 0) entry.aliases = external.Aliases;
            if (!(entry.tags?.Length > 0) && external.Tags?.Length > 0) entry.tags = external.Tags;
            CaptureMetadataValues(entry, "Paquete local · " + bundle.Source + " (fuente declarada)");
        }
    }

    private static bool ShowOfflineMetadataImport(Form owner, Entry[] entries)
    {
        if (!SelectFile(owner, "Paquete local de metadatos", "Datos JSON (*.json)|*.json", out string path))
            return false;
        try
        {
            if (new FileInfo(path).Length > OfflineMetadataLimit)
                throw new InvalidDataException("El paquete de metadatos supera 4 MiB.");
            OfflineMetadataBundle package = ReadOfflineMetadata(File.ReadAllText(path));
            if (package == null) throw new InvalidDataException("El paquete está vacío.");
            var ids = new HashSet<string>(entries.Select(entry => entry.id), StringComparer.OrdinalIgnoreCase);
            int matches = package.Games.Count(game => ids.Contains(game.Id));
            var preview = new List<string>
            {
                "Fuente declarada · " + package.Source,
                matches + " identificadores presentes y " + (package.Games.Length - matches) + " sin ficha actual.",
                "Los datos del catálogo, de las tiendas y las ediciones manuales conservan la prioridad."
            };
            using (var dialog = new Form
            {
                Text = "Previsualizar paquete local", StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(640, 290), MinimumSize = new Size(460, 245), BackColor = GSide, ForeColor = GInk
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                dialog.Controls.Add(layout);
                var information = new TextBox
                {
                    ReadOnly = true, Multiline = true, Dock = DockStyle.Fill, Lines = preview.ToArray(),
                    Visible = true, AccessibleName = "Resumen del paquete de metadatos"
                };
                layout.Controls.Add(information, 0, 0);
                var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
                var import = GButton("Guardar paquete", true);
                import.DialogResult = DialogResult.OK;
                var cancel = GButton("Cancelar");
                cancel.DialogResult = DialogResult.Cancel;
                foreach (Button button in new[] { import, cancel })
                {
                    button.AutoSize = true;
                    button.MinimumSize = new Size(128, 34);
                    actions.Controls.Add(button);
                }
                dialog.AcceptButton = import;
                dialog.CancelButton = cancel;
                layout.Controls.Add(actions, 0, 1);
                if (dialog.ShowDialog(owner) != DialogResult.OK) return false;
            }
            LibraryUserState.Update(OfflineMetadataPath, _ => SteamJson().Serialize(package));
            offlineMetadataIssue = null;
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidDataException || error is InvalidOperationException || error is ArgumentException)
        {
            MessageBox.Show(owner, ArcadePrivateText.Clean(error.Message), "Paquete local", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
    }
}
