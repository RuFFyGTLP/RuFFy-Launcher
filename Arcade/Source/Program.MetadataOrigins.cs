using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class MetadataOrigin
    {
        public string Field { get; set; }
        public string Value { get; set; }
        public string Origin { get; set; }
    }

    private static readonly ConditionalWeakTable<Entry, Dictionary<string, MetadataOrigin>> metadataOrigins =
        new ConditionalWeakTable<Entry, Dictionary<string, MetadataOrigin>>();

    private static Dictionary<string, string> VisibleMetadata(Entry entry) => new Dictionary<string, string>
    {
        ["Título"] = entry.title,
        ["Plataforma"] = entry.system,
        ["Lanzador"] = entry.engine,
        ["Género"] = entry.genre,
        ["Saga"] = entry.series,
        ["Orden en la saga"] = entry.seriesOrder?.ToString(CultureInfo.InvariantCulture),
        ["Año"] = entry.releaseYear?.ToString(CultureInfo.InvariantCulture),
        ["Alias"] = String.Join(" · ", entry.aliases ?? Array.Empty<string>()),
        ["Etiquetas"] = String.Join(" · ", entry.tags ?? Array.Empty<string>()),
        ["Visibilidad"] = entry.hidden ? "Oculta" : "Visible"
    };

    private static string CatalogMetadataSource(Entry entry) =>
        manualGames.TryGetValue(entry.id, out Entry manual) && ReferenceEquals(entry, manual)
            ? "Ficha manual de Arcade" : "Catálogo local de Arcade";

    private static void CaptureCatalogMetadata(IEnumerable<Entry> entries)
    {
        foreach (Entry entry in entries) CaptureMetadataValues(entry, CatalogMetadataSource(entry));
    }

    private static void CaptureMetadataValues(Entry entry, string origin, bool derivedPlatform = false)
    {
        var trace = metadataOrigins.GetOrCreateValue(entry);
        foreach (var field in VisibleMetadata(entry))
        {
            if (trace.TryGetValue(field.Key, out MetadataOrigin previous) && previous.Value == field.Value)
                continue;
            trace[field.Key] = new MetadataOrigin
            {
                Field = field.Key,
                Value = field.Value,
                Origin = String.IsNullOrWhiteSpace(field.Value) ? "Sin dato" :
                    field.Key == "Visibilidad" && field.Value == "Visible" ? "Valor inicial de Arcade" :
                    derivedPlatform && field.Key == "Plataforma" ? "Derivada del origen · " + origin : origin
            };
        }
    }

    private static void MergeProvidersWithMetadata(List<Entry> entries)
    {
        int existing = entries.Count;
        LoadSteamCache(entries);
        CaptureNew("Biblioteca Steam importada");
        MergeLiveSteamInstalls(entries);
        foreach (Entry entry in entries)
        {
            if (IsSteamEntry(entry)) CaptureMetadataValues(entry, "Manifiesto local de Steam", true);
        }
        existing = entries.Count;
        LoadGalaxyLibrary(entries);
        for (int i = existing; i < entries.Count; i++)
            CaptureMetadataValues(entries[i], "Caché GOG Galaxy · " + Source(entries[i]), true);
        MergeVerifiedStoreInstalls(entries);
        foreach (Entry entry in entries)
        {
            if (VerifiedStoreSource(entry) is string source)
                CaptureMetadataValues(entry, "Instalación verificada · " + source, true);
        }

        void CaptureNew(string source)
        {
            for (int i = existing; i < entries.Count; i++)
                CaptureMetadataValues(entries[i], source, true);
        }
    }

    private static void MarkManualMetadata(Entry entry, ManualMetadata manual, string[] priorAliases)
    {
        Entry key = OriginalPortableRoute(entry);
        CaptureMetadataValues(key, CatalogMetadataSource(key));
        var trace = metadataOrigins.GetOrCreateValue(key);
        var values = VisibleMetadata(entry);
        void Mark(string field, bool used)
        {
            if (used) trace[field] = new MetadataOrigin
            {
                Field = field, Value = values[field],
                Origin = String.IsNullOrWhiteSpace(values[field]) ? "Edición manual · vaciado" : "Edición manual"
            };
        }
        Mark("Título", !String.IsNullOrWhiteSpace(manual.Title));
        Mark("Plataforma", !String.IsNullOrWhiteSpace(manual.Platform));
        Mark("Género", !String.IsNullOrWhiteSpace(manual.Genre));
        Mark("Saga", !String.IsNullOrWhiteSpace(manual.Series));
        Mark("Orden en la saga", manual.SeriesOrder.HasValue);
        Mark("Año", manual.ReleaseYear.HasValue);
        Mark("Etiquetas", manual.Tags != null);
        Mark("Visibilidad", manual.Hidden.HasValue);
        if (!values["Alias"].Equals(String.Join(" · ", priorAliases), StringComparison.Ordinal))
        {
            trace["Alias"] = new MetadataOrigin
            {
                Field = "Alias", Value = values["Alias"],
                Origin = priorAliases.Length == 0 ? "Edición manual" : "Edición manual y alias de origen"
            };
        }
        else Mark("Alias", (manual.Aliases?.Length ?? 0) > 0);
    }

    private static MetadataOrigin DescribeMetadataCover(Entry entry)
    {
        MetadataOrigin Found(string origin) => new MetadataOrigin { Field = "Portada", Value = "Disponible", Origin = origin };
        IEnumerable<KeyValuePair<string, string>> Candidates()
        {
            yield return new KeyValuePair<string, string>(ManualCoverPath(entry), "Imagen elegida por el usuario");
            yield return new KeyValuePair<string, string>(Path.Combine(Home, "Portadas-Verticales", entry.id + ".jpg"), "Portadas locales de Arcade");
            string steam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "appcache", "librarycache");
            foreach (string file in ArtworkCandidates(entry))
                yield return new KeyValuePair<string, string>(file,
                    file.StartsWith(steam + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? "Caché local de portadas de Steam" :
                    file.StartsWith(Path.Combine(Home, "Portadas") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ?
                    "Portadas locales de Arcade" : "Imagen junto a los archivos del juego");
        }
        foreach (var candidate in Candidates())
        {
            using Image image = SafeLoad(candidate.Key);
            if (image != null) return Found(candidate.Value);
        }
        return new MetadataOrigin { Field = "Portada", Value = "", Origin = "Sin dato" };
    }

    private static IEnumerable<MetadataOrigin> DescribeMetadataOrigins(Entry entry)
    {
        Entry key = OriginalPortableRoute(entry);
        CaptureMetadataValues(key, CatalogMetadataSource(key));
        var trace = metadataOrigins.GetOrCreateValue(key);
        foreach (var field in VisibleMetadata(entry)) yield return trace[field.Key];
        yield return DescribeMetadataCover(entry);
    }

    private static void ShowMetadataOrigins(Form owner, Entry entry)
    {
        using (var dialog = new Form
        {
            Text = "Origen de cada dato · " + entry.title,
            StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(775, 435), MinimumSize = new Size(520, 325),
            BackColor = GSide, ForeColor = GInk
        })
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, AccessibleName = "Campo, valor y procedencia",
                BackgroundColor = GBack, GridColor = GSide
            };
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.BackColor = GSide;
            grid.DefaultCellStyle.ForeColor = GInk;
            grid.Columns.Add("campo", "Campo");
            grid.Columns.Add("valor", "Valor");
            grid.Columns.Add("origen", "Procedencia");
            grid.Columns[0].FillWeight = 22;
            grid.Columns[1].FillWeight = 43;
            grid.Columns[2].FillWeight = 35;
            foreach (MetadataOrigin row in DescribeMetadataOrigins(entry))
                grid.Rows.Add(row.Field, String.IsNullOrWhiteSpace(row.Value) ? "—" : row.Value, row.Origin);
            var close = GButton("Cerrar");
            close.Dock = DockStyle.Bottom;
            close.Height = 36;
            close.Click += (_, _) => dialog.Close();
            dialog.CancelButton = close;
            dialog.Controls.Add(grid);
            dialog.Controls.Add(close);
            dialog.ShowDialog(owner);
        }
    }
}
