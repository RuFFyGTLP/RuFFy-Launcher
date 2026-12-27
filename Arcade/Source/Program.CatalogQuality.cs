using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class CatalogQualityRow
    {
        public Entry Game;
        public string Platform;
        public string[] Missing;
        public override string ToString() => Game.title + " · " + Platform + " · " + String.Join(", ", Missing);
    }

    private static CatalogQualityRow[] InspectCatalogQuality(IEnumerable<Entry> games)
    {
        return games.Where(entry => !IsDetectedSoftware(entry)).Select(entry =>
        {
            string source = Source(entry);
            var missing = new List<string>();
            if (CoverOrigin(entry) == "Sin portada") missing.Add("Portada");
            if (String.IsNullOrWhiteSpace(entry.system) || entry.system.IndexOf("por confirmar", StringComparison.OrdinalIgnoreCase) >= 0)
                missing.Add("Plataforma");
            if (source != "Local y ports" && source != "Emuladores" &&
                VerifiedStoreSource(entry) == null && !IsSteamEntry(entry) && !IsAppsFolderEntry(entry) &&
                !entry.id.StartsWith("galaxy-", StringComparison.OrdinalIgnoreCase) &&
                !entry.id.StartsWith("owned-steam-", StringComparison.OrdinalIgnoreCase))
                missing.Add("Identificador de tienda");
            if (String.IsNullOrWhiteSpace(entry.genre)) missing.Add("Género");
            return new CatalogQualityRow { Game = entry, Platform = source, Missing = missing.ToArray() };
        }).ToArray();
    }

    private static Entry ShowCatalogQuality(Form parent, IEnumerable<Entry> games)
    {
        using (var dialog = new Form
        {
            Text = "Campos pendientes del catálogo", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(835, 540), MinimumSize = new Size(615, 420),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var tabs = new TabControl { Dock = DockStyle.Fill };
            var overview = new TabPage("Resumen");
            var listPage = new TabPage("Fichas");
            tabs.TabPages.Add(overview);
            tabs.TabPages.Add(listPage);
            dialog.Controls.Add(tabs);
            var table = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, AccessibleName = "Campos pendientes por fuente"
            };
            foreach (string field in new[] { "Fuente", "Fichas", "Portada", "Plataforma", "Identificador de tienda", "Género" })
                table.Columns.Add(field, field);
            overview.Controls.Add(table);

            var filter = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Campo pendiente" };
            filter.Items.AddRange(new[] { "Todos", "Portada", "Plataforma", "Identificador de tienda", "Género" });
            filter.SelectedIndex = 0;
            var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, AccessibleName = "Fichas para revisar" };
            var open = GButton("Abrir ficha", true);
            open.Dock = DockStyle.Bottom;
            open.Height = 36;
            listPage.Controls.Add(list);
            listPage.Controls.Add(filter);
            listPage.Controls.Add(open);
            Entry chosen = null;
            CatalogQualityRow[] checkedGames = Array.Empty<CatalogQualityRow>();
            void ShowRows()
            {
                string field = (string)filter.SelectedItem;
                list.BeginUpdate();
                list.Items.Clear();
                list.Items.AddRange(checkedGames.Where(row => row.Missing.Length > 0 &&
                    (filter.SelectedIndex == 0 || row.Missing.Contains(field))).OrderBy(row => row.Game.title).ToArray());
                list.EndUpdate();
            }
            filter.SelectedIndexChanged += (_, _) => ShowRows();
            void Open()
            {
                if (!(list.SelectedItem is CatalogQualityRow row)) return;
                chosen = row.Game;
                dialog.Close();
            }
            open.Click += (_, _) => Open();
            list.DoubleClick += (_, _) => Open();
            dialog.Shown += async (_, _) =>
            {
                dialog.Text = "Comprobando metadatos…";
                try { checkedGames = await Task.Run(() => InspectCatalogQuality(games)); }
                catch (Exception error)
                {
                    if (!dialog.IsDisposed) dialog.Text = "No se pudo inspeccionar el catálogo. " + error.Message;
                    return;
                }
                if (dialog.IsDisposed) return;
                dialog.Text = "Campos pendientes del catálogo";
                foreach (var group in checkedGames.GroupBy(row => row.Platform).OrderBy(g => g.Key))
                    table.Rows.Add(group.Key, group.Count(), group.Count(row => row.Missing.Contains("Portada")),
                        group.Count(row => row.Missing.Contains("Plataforma")), group.Count(row => row.Missing.Contains("Identificador de tienda")),
                        group.Count(row => row.Missing.Contains("Género")));
                ShowRows();
            };
            dialog.ShowDialog(parent);
            return chosen;
        }
    }
}
