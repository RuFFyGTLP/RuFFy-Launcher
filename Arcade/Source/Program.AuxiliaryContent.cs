using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal enum LibraryContentKind
{
    Game,
    Demo,
    Dlc,
    Soundtrack,
    Server,
    Tool,
    Software
}

internal partial class Program
{
    private static readonly Regex DemoMarker = ContentMarker(@"\b(?:demo|demostraci[oó]n)(?:[""'’\)\]])?$");
    private static readonly Regex DlcMarker = ContentMarker(@"(?:\(DLC\)|\[DLC\]|\bDLC)$");
    private static readonly Regex SoundtrackMarker = ContentMarker(@"\b(?:OST|(?:original\s+)?(?:game\s+)?soundtrack|banda sonora(?: original)?)(?:\)|\])?$");
    private static readonly Regex ServerMarker = ContentMarker(@"\b(?:(?:(?:public\s+)?test|dedicated)\s+server|servidor\s+(?:dedicado|de pruebas))$");
    private static readonly Regex ToolMarker = ContentMarker(@"\b(?:common redistributables|mod(?:ding)? tools?|creation kit|benchmark tool|SDK|kit de desarrollo|editor de niveles)$");
    private static readonly Regex BundledSoundtrack = ContentMarker(@"(?:\+|&|\b(?:and|y|with|con))\s+(?:(?:the|la)\s+)?(?:original\s+)?(?:game\s+)?(?:soundtrack|OST|banda sonora(?: original)?)(?:\)|\])?$");

    private static readonly Regex SoftwareTitle = ContentMarker(@"^(?:RPG Maker\b.*|RPG in a Box|AppGameKit\b.*|GameMaker\b.*|Stream Avatars|LIV|.*\b(?:Editor|Mod Kit|Dev ?Kit))$");

    private static Regex ContentMarker(string pattern)
    {
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }

    private static LibraryContentKind ClassifyLibraryContent(string id, string title, string fromProvider)
    {
        switch (fromProvider?.Trim().ToLowerInvariant())
        {
            case "game": return LibraryContentKind.Game;
            case "demo": return LibraryContentKind.Demo;
            case "dlc": return LibraryContentKind.Dlc;
            case "soundtrack": case "music": return LibraryContentKind.Soundtrack;
            case "server": return LibraryContentKind.Server;
            case "tool": return LibraryContentKind.Tool;
            case "software": return LibraryContentKind.Software;
        }

        if (id == "steam-228980" || id == "owned-steam-228980")
            return LibraryContentKind.Tool;
        string original = title?.Trim() ?? "";
        if (DemoMarker.IsMatch(original))
            return LibraryContentKind.Demo;
        if (DlcMarker.IsMatch(original))
            return LibraryContentKind.Dlc;
        if (SoundtrackMarker.IsMatch(original) && !BundledSoundtrack.IsMatch(original))
            return LibraryContentKind.Soundtrack;
        if (ServerMarker.IsMatch(original))
            return LibraryContentKind.Server;
        if (SoftwareTitle.IsMatch(original))
            return LibraryContentKind.Software;
        return ToolMarker.IsMatch(original) ? LibraryContentKind.Tool : LibraryContentKind.Game;
    }

    private static LibraryContentKind ContentKind(Entry entry)
    {
        return ClassifyLibraryContent(entry.id, entry.originalTitle ?? entry.title, entry.contentKind);
    }

    private static bool IsAuxiliaryContent(Entry entry)
    {
        LibraryContentKind kind = ContentKind(entry);
        return kind != LibraryContentKind.Game && kind != LibraryContentKind.Demo;
    }

    private static string AuxiliaryContentLabel(Entry entry)
    {
        return ContentKindLabel(ContentKind(entry));
    }

    private static string ContentKindLabel(LibraryContentKind kind)
    {
        switch (kind)
        {
            case LibraryContentKind.Demo: return "Demo";
            case LibraryContentKind.Dlc: return "Complemento";
            case LibraryContentKind.Soundtrack: return "Banda sonora";
            case LibraryContentKind.Server: return "Servidor";
            case LibraryContentKind.Tool: return "Herramienta";
            case LibraryContentKind.Software: return "Software";
            default: return "Juego";
        }
    }

    private static string AuxiliaryLaunchIssue(Entry entry)
    {
        switch (ContentKind(entry))
        {
            case LibraryContentKind.Dlc:
                return "Complemento. Consulta su juego base en la plataforma de origen.";
            case LibraryContentKind.Soundtrack:
                return "Banda sonora. Ábrela desde su plataforma de origen.";
            default:
                return null;
        }
    }

    private static void ShowAuxiliaryContent(Form parent, IEnumerable<Entry> games, Action<Entry> select)
    {
        Entry[] related = games.Where(IsAuxiliaryContent).OrderBy(SortTitle).ToArray();
        using (var dialog = new Form
        {
            Text = "Contenido adicional",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(720, 470),
            MinimumSize = new Size(520, 325),
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var search = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Buscar contenido adicional" };
            var filter = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Tipo de contenido" };
            LibraryContentKind[] kinds =
            {
                LibraryContentKind.Dlc, LibraryContentKind.Soundtrack, LibraryContentKind.Server, LibraryContentKind.Tool
            };
            filter.Items.Add("Todo el contenido adicional");
            filter.Items.AddRange(kinds.Select(ContentKindLabel).Cast<object>().ToArray());
            filter.SelectedIndex = 0;
            var list = new ListView
            {
                Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, MultiSelect = false, FullRowSelect = true,
                AccessibleName = "Fichas de contenido adicional", HideSelection = false
            };
            list.Columns.Add("Título", 320);
            list.Columns.Add("Tipo", 135);
            list.Columns.Add("Plataforma", 155);
            var view = GButton("Ver ficha", true);
            view.AutoSize = true;
            view.Enabled = false;
            var count = GLabel("", 9f, GFog);
            count.AutoSize = true;
            layout.Controls.Add(search, 0, 0);
            layout.Controls.Add(filter, 1, 0);
            layout.Controls.Add(list, 0, 1);
            layout.SetColumnSpan(list, 2);
            layout.Controls.Add(count, 0, 2);
            layout.Controls.Add(view, 1, 2);
            dialog.Controls.Add(layout);
            Entry chosen = null;

            void RefreshRows()
            {
                string query = search.Text.Trim();
                list.BeginUpdate();
                list.Items.Clear();
                foreach (Entry entry in related)
                {
                    string kind = AuxiliaryContentLabel(entry);
                    string source = Source(entry);
                    if (filter.SelectedIndex > 0 && ContentKind(entry) != kinds[filter.SelectedIndex - 1])
                        continue;
                    if ((entry.title + " " + source + " " + kind).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0)
                        continue;
                    list.Items.Add(new ListViewItem(new[] { entry.title, kind, source }) { Tag = entry });
                }
                list.EndUpdate();
                count.Text = list.Items.Count == 0 ? "Sin coincidencias." : list.Items.Count + " fichas";
            }

            search.TextChanged += (_, _) => RefreshRows();
            filter.SelectedIndexChanged += (_, _) => RefreshRows();
            list.SelectedIndexChanged += (_, _) => view.Enabled = list.SelectedItems.Count == 1;
            view.Click += (_, _) =>
            {
                if (list.SelectedItems.Count == 1)
                {
                    chosen = (Entry)list.SelectedItems[0].Tag;
                    dialog.DialogResult = DialogResult.OK;
                }
            };
            list.DoubleClick += (_, _) => view.PerformClick();
            dialog.AcceptButton = view;
            RefreshRows();
            if (dialog.ShowDialog(parent) == DialogResult.OK && chosen != null)
                select?.Invoke(chosen);
        }
    }
}
