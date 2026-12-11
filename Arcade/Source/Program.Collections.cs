using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class GameCollection
{
    public string Id { get; set; }
    public string Name { get; set; }
    public bool Smart { get; set; }
    public string Platform { get; set; }
    public string Genre { get; set; }
    public bool Installed { get; set; }
    public bool Favorites { get; set; }
    public PlayProgressStatus Progress { get; set; }
    public List<string> Members { get; set; } = new List<string>();

    internal bool Includes(string group, string platform, string genre, string state, bool favorite, PlayProgressStatus progress)
    {
        if (!Smart) return Members.Contains(group, StringComparer.OrdinalIgnoreCase);
        return (String.IsNullOrEmpty(Platform) || Platform == platform) &&
            (String.IsNullOrEmpty(Genre) || String.Equals(Genre, genre, StringComparison.OrdinalIgnoreCase)) &&
            (!Installed || state == "Ruta comprobada") && (!Favorites || favorite) &&
            (Progress == PlayProgressStatus.None || Progress == progress);
    }
}

internal partial class Program
{
    private static string CollectionsPath => Path.Combine(Home, "Colecciones.json");

    private static List<GameCollection> ReadCollections(string text)
    {
        return String.IsNullOrWhiteSpace(text) ? new List<GameCollection>() :
            SteamJson().Deserialize<List<GameCollection>>(text) ?? new List<GameCollection>();
    }

    private static GameCollection ShowCollections(Form parent, IEnumerable<Entry> games, Entry current,
        GameCollection active, Func<Entry, bool> isFavorite, Func<Entry, string> state,
        IReadOnlyDictionary<string, PlayProgressMark> progress)
    {
        using (var dialog = new Form
        {
            Text = "Colecciones", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(690, 480), MinimumSize = new Size(600, 390), Font = Typeface(10f, FontStyle.Regular),
            BackColor = GSide, ForeColor = GInk
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var selection = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Elegir colección" };
            layout.Controls.Add(selection, 0, 0);
            var settings = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
            layout.Controls.Add(settings, 0, 1);
            var name = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Nombre de colección" };
            var smart = new CheckBox { Text = "Usar reglas", ForeColor = GInk, AutoSize = true };
            var installs = new CheckBox { Text = "Solo rutas comprobadas", ForeColor = GInk, AutoSize = true };
            var favorite = new CheckBox { Text = "Solo favoritos", ForeColor = GInk, AutoSize = true };
            ComboBox Rules(IEnumerable<string> values, string what)
            {
                var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = what };
                combo.Items.AddRange(new[] { "Todos" }.Concat(values.Where(x => !String.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x)).ToArray());
                return combo;
            }
            Entry[] entries = games.ToArray();
            ComboBox platform = Rules(entries.Select(Source), "Plataforma");
            ComboBox genre = Rules(entries.Select(x => x.genre), "Género");
            var progressChoice = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "Progreso personal"
            };
            progressChoice.Items.Add("Cualquier progreso");
            progressChoice.Items.AddRange(Enum.GetValues(typeof(PlayProgressStatus)).Cast<PlayProgressStatus>()
                .Where(x => x != PlayProgressStatus.None).Select(PlayProgressLabel).ToArray());
            settings.Controls.Add(name, 0, 0);
            settings.Controls.Add(smart, 1, 0);
            settings.Controls.Add(installs, 2, 0);
            settings.Controls.Add(platform, 0, 1);
            settings.Controls.Add(genre, 1, 1);
            settings.Controls.Add(favorite, 2, 1);
            settings.Controls.Add(progressChoice, 0, 2);
            var list = new ListBox { Dock = DockStyle.Fill, FormattingEnabled = true, IntegralHeight = false, AccessibleName = "Juegos de la colección" };
            layout.Controls.Add(list, 0, 2);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            layout.Controls.Add(actions, 0, 3);
            var status = GLabel("", 9f, GFog);
            status.Dock = DockStyle.Fill;
            status.AutoSize = true;
            layout.Controls.Add(status, 0, 4);

            List<GameCollection> collections = ReadCollections(LibraryUserState.Read(CollectionsPath));
            List<string> members = new List<string>();
            Dictionary<string, Entry> byGroup = entries.GroupBy(GameGroupId)
                .ToDictionary(group => group.Key, group => PreferEdition(group), StringComparer.OrdinalIgnoreCase);
            GameCollection result = active;
            bool filling = false;
            string SelectedId() => selection.SelectedIndex <= 0 ? null : collections[selection.SelectedIndex - 1].Id;
            GameCollection FormValue()
            {
                return new GameCollection
                {
                    Id = SelectedId(), Name = name.Text.Trim(), Smart = smart.Checked,
                    Platform = platform.SelectedIndex > 0 ? (string)platform.SelectedItem : null,
                    Genre = genre.SelectedIndex > 0 ? (string)genre.SelectedItem : null,
                    Installed = installs.Checked, Favorites = favorite.Checked,
                    Progress = progressChoice.SelectedIndex > 0 ? (PlayProgressStatus)progressChoice.SelectedIndex : PlayProgressStatus.None,
                    Members = members.ToList()
                };
            }

            void Preview()
            {
                if (filling) return;
                foreach (Control input in new Control[] { installs, favorite, platform, genre, progressChoice }) input.Enabled = smart.Checked;
                GameCollection currentValue = FormValue();
                list.BeginUpdate();
                list.Items.Clear();
                if (currentValue.Smart)
                {
                    list.Items.AddRange(byGroup.Values.Where(entry => currentValue.Includes(GameGroupId(entry),
                        Source(entry), entry.genre, state(entry), isFavorite(entry),
                        progress.TryGetValue(GameGroupId(entry), out PlayProgressMark mark) ? mark.Status : PlayProgressStatus.None))
                        .OrderBy(SortTitle).ToArray());
                }
                else
                    list.Items.AddRange(members.ToArray());
                list.EndUpdate();
            }

            list.Format += (_, e) =>
            {
                if (e.ListItem is Entry entry) e.Value = entry.title;
                else if (e.ListItem is string id && byGroup.TryGetValue(id, out Entry member)) e.Value = member.title;
            };

            void RefreshChoices(string id)
            {
                filling = true;
                selection.Items.Clear();
                selection.Items.AddRange(new[] { "Nueva colección" }.Concat(collections.Select(x => x.Name)).ToArray());
                selection.SelectedIndex = collections.FindIndex(x => x.Id == id) + 1;
                filling = false;
                LoadSelection();
            }

            void LoadSelection()
            {
                if (filling) return;
                filling = true;
                GameCollection value = collections.FirstOrDefault(x => x.Id == SelectedId());
                name.Text = value?.Name ?? "";
                smart.Checked = value?.Smart == true;
                installs.Checked = value?.Installed == true;
                favorite.Checked = value?.Favorites == true;
                platform.SelectedIndex = Math.Max(0, platform.Items.IndexOf(value?.Platform ?? ""));
                genre.SelectedIndex = Math.Max(0, genre.Items.IndexOf(value?.Genre ?? ""));
                progressChoice.SelectedIndex = Math.Max(0, Math.Min(progressChoice.Items.Count - 1, (int)(value?.Progress ?? PlayProgressStatus.None)));
                members = value?.Members.ToList() ?? new List<string>();
                filling = false;
                Preview();
            }

            void Save(bool open)
            {
                try
                {
                    GameCollection value = FormValue();
                    if (value.Name.Length == 0) throw new InvalidOperationException("Indica un nombre para la colección.");
                    value.Id ??= Guid.NewGuid().ToString("N");
                    LibraryUserState.Update(CollectionsPath, text =>
                    {
                        collections = ReadCollections(text);
                        int existing = collections.FindIndex(collection => collection.Id == value.Id);
                        if (existing < 0) collections.Add(value);
                        else collections[existing] = value;
                        return SteamJson().Serialize(collections);
                    });
                    if (open)
                    {
                        result = value;
                        dialog.Close();
                    }
                    else
                    {
                        RefreshChoices(value.Id);
                        status.Text = "Colección guardada.";
                    }
                }
                catch (Exception error) { status.Text = error.Message; }
            }

            void AddButton(string label, EventHandler handler)
            {
                Button button = GButton(label);
                button.AutoSize = true;
                button.MinimumSize = new Size(90, 32);
                button.Click += handler;
                actions.Controls.Add(button);
            }

            AddButton("Añadir ficha actual", (_, _) =>
            {
                if (smart.Checked || current == null) return;
                string group = GameGroupId(current);
                if (!members.Contains(group, StringComparer.OrdinalIgnoreCase)) members.Add(group);
                Preview();
            });
            AddButton("Quitar ficha", (_, _) => { if (list.SelectedItem is string id) { members.Remove(id); Preview(); } });
            void Move(int direction)
            {
                int from = list.SelectedIndex;
                int to = from + direction;
                if (smart.Checked || from < 0 || to < 0 || to >= members.Count) return;
                string item = members[from];
                members.RemoveAt(from);
                members.Insert(to, item);
                Preview();
                list.SelectedIndex = to;
            }
            AddButton("Subir", (_, _) => Move(-1));
            AddButton("Bajar", (_, _) => Move(1));
            AddButton("Guardar", (_, _) => Save(false));
            AddButton("Guardar y abrir", (_, _) => Save(true));
            AddButton("Exportar…", (_, _) =>
            {
                IEnumerable<Entry> rows = smart.Checked ? list.Items.Cast<Entry>() :
                    members.Where(byGroup.ContainsKey).Select(id => byGroup[id]);
                ShowCollectionExport(dialog, name.Text.Trim(), rows, isFavorite, state, progress);
            });
            AddButton("Crear acceso…", (_, _) =>
            {
                try
                {
                    if (SelectedId() == null) throw new InvalidOperationException("Guarda la colección antes de crear su acceso.");
                    CreateArcadeShortcut(dialog, name.Text.Trim(), SelectedId(), true);
                }
                catch (Exception error) { status.Text = error.Message; }
            });
            AddButton("Ver toda la biblioteca", (_, _) => { result = null; dialog.Close(); });
            selection.SelectedIndexChanged += (_, _) => LoadSelection();
            foreach (CheckBox check in new[] { smart, installs, favorite }) check.CheckedChanged += (_, _) => Preview();
            foreach (ComboBox combo in new[] { platform, genre, progressChoice }) combo.SelectedIndexChanged += (_, _) => Preview();
            RefreshChoices(active?.Id);
            dialog.ShowDialog(parent);
            return result;
        }
    }
}
