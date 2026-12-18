using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class LibraryFilters
{
    internal string Genre;
    internal int Availability;
    internal bool FavoritesOnly;
    internal bool ShowHidden;
    internal bool HideUnsubscribedXbox;

    internal int Count => (String.IsNullOrEmpty(Genre) ? 0 : 1) + (Availability == 0 ? 0 : 1) +
        (FavoritesOnly ? 1 : 0) + (ShowHidden ? 1 : 0) + (HideUnsubscribedXbox ? 1 : 0);

    internal bool Includes(Entry entry, string state, bool favorite)
    {
        if ((entry.hidden && !ShowHidden) || (FavoritesOnly && !favorite)) return false;
        if (HideUnsubscribedXbox && Program.IsUnsubscribedGamePassOrXbox(entry)) return false;
        if (!String.IsNullOrEmpty(Genre) && !String.Equals(entry.genre, Genre, StringComparison.OrdinalIgnoreCase)) return false;
        switch (Availability)
        {
            case 1: return state == "Ruta comprobada";
            case 2: return !entry.ownedOnly && state != "Ruta comprobada";
            case 3: return entry.ownedOnly;
            default: return true;
        }
    }
}

internal partial class Program
{
    internal static bool IsUnsubscribedGamePassOrXbox(Entry entry)
    {
        if (entry == null) return false;
        string diagnostic = DirectGameDiagnostic(entry);
        if (diagnostic != null && diagnostic.IndexOf("Game Pass", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return entry.ownedOnly && String.Equals(Source(entry), "Xbox / Microsoft", StringComparison.Ordinal);
    }

    private static LibraryFilters PickLibraryFilters(Form parent, IEnumerable<Entry> games, LibraryFilters existing)
    {
        using (var dialog = new Form
        {
            Text = "Filtros de la biblioteca", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(480, 240), Font = Typeface(10f, FontStyle.Regular),
            BackColor = GSide, ForeColor = GInk
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            dialog.Controls.Add(layout);
            ComboBox Select(string caption, int row, IEnumerable<string> values, int index)
            {
                var label = GLabel(caption, 9f, GInk);
                label.Dock = DockStyle.Fill;
                var combo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = caption };
                combo.Items.AddRange(values.ToArray());
                combo.SelectedIndex = index;
                layout.Controls.Add(label, 0, row);
                layout.Controls.Add(combo, 1, row);
                return combo;
            }

            string[] genres = new[] { "Todos" }.Concat(games.Select(entry => entry.genre)
                .Where(genre => !String.IsNullOrWhiteSpace(genre)).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(genre => genre)).ToArray();
            ComboBox genreChoice = Select("Género", 0, genres, Math.Max(0, Array.IndexOf(genres, existing.Genre)));
            ComboBox availability = Select("Estado", 1, new[] { "Todos", "Ruta comprobada", "Por revisar", "Solo en biblioteca" }, existing.Availability);
            var favorites = new CheckBox { Text = "Solo favoritos", Checked = existing.FavoritesOnly, AutoSize = true, ForeColor = GInk };
            layout.Controls.Add(favorites, 1, 2);
            var hidden = new CheckBox { Text = "Mostrar fichas ocultas", Checked = existing.ShowHidden, AutoSize = true, ForeColor = GInk };
            layout.Controls.Add(hidden, 1, 3);
            var hideGamePass = new CheckBox { Text = "Ocultar Game Pass / Xbox sin licencia", Checked = existing.HideUnsubscribedXbox, AutoSize = true, ForeColor = GInk };
            layout.Controls.Add(hideGamePass, 1, 4);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            layout.Controls.Add(buttons, 1, 5);

            LibraryFilters result = existing;
            var apply = GButton("Aplicar", true);
            var reset = GButton("Quitar todos");
            foreach (Button button in new[] { apply, reset })
            {
                button.AutoSize = true;
                button.MinimumSize = new Size(100, 34);
                buttons.Controls.Add(button);
            }
            apply.Click += (_, _) =>
            {
                result = new LibraryFilters
                {
                    Genre = genreChoice.SelectedIndex > 0 ? (string)genreChoice.SelectedItem : null,
                    Availability = availability.SelectedIndex,
                    FavoritesOnly = favorites.Checked,
                    ShowHidden = hidden.Checked,
                    HideUnsubscribedXbox = hideGamePass.Checked
                };
                dialog.Close();
            };
            reset.Click += (_, _) => { result = new LibraryFilters(); dialog.Close(); };
            dialog.AcceptButton = apply;
            dialog.ShowDialog(parent);
            return result;
        }
    }
}
