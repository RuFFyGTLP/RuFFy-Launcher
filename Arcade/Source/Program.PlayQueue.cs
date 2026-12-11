using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private static string UpcomingQueuePath => Path.Combine(Home, "Cola-proximos.json");

    private static List<string> ReadUpcomingIds(string content) => String.IsNullOrWhiteSpace(content)
        ? new List<string>() : SteamJson().Deserialize<List<string>>(content) ?? new List<string>();

    private static string QueueGroup(string id, IReadOnlyDictionary<string, string> canonical) =>
        canonical.TryGetValue(id, out string group) ? group : id;

    private static List<string> NormalizeUpcomingIds(IEnumerable<string> ids, IReadOnlyDictionary<string, string> canonical)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return ids.Where(id => !String.IsNullOrWhiteSpace(id) && seen.Add(QueueGroup(id, canonical))).ToList();
    }

    private static Dictionary<string, string> UpcomingGroups(IEnumerable<Entry> games) =>
        games.ToDictionary(game => game.id, GameGroupId, StringComparer.OrdinalIgnoreCase);

    private static List<string> ReadUpcomingQueue(IEnumerable<Entry> games)
    {
        Dictionary<string, string> canonical = UpcomingGroups(games);
        return NormalizeUpcomingIds(ReadUpcomingIds(LibraryUserState.Read(UpcomingQueuePath)), canonical)
            .Select(id => QueueGroup(id, canonical)).ToList();
    }

    private static void EditUpcomingQueue(IReadOnlyDictionary<string, string> canonical, Action<List<string>> edit)
    {
        LibraryUserState.Update(UpcomingQueuePath, content =>
        {
            List<string> ids = NormalizeUpcomingIds(ReadUpcomingIds(content), canonical);
            edit(ids);
            return SteamJson().Serialize(NormalizeUpcomingIds(ids, canonical));
        });
    }

    private static void MoveUpcomingQueue(string id, string target, bool after, IReadOnlyDictionary<string, string> canonical)
    {
        if (id == null || target == null || String.Equals(id, target, StringComparison.OrdinalIgnoreCase))
            return;

        EditUpcomingQueue(canonical, current =>
        {
            int from = current.FindIndex(item => String.Equals(item, id, StringComparison.OrdinalIgnoreCase));
            int to = current.FindIndex(item => String.Equals(item, target, StringComparison.OrdinalIgnoreCase));
            if (from >= 0 && to >= 0)
            {
                string moved = current[from];
                current.RemoveAt(from);
                int destination = (to > from ? to - 1 : to) + (after ? 1 : 0);
                current.Insert(destination, moved);
            }
        });
    }

    private static bool ShowUpcomingQueue(Form parent, IEnumerable<Entry> games, Entry selected)
    {
        Entry[] catalogue = games.ToArray();
        Dictionary<string, string> canonical = UpcomingGroups(catalogue);
        var byId = catalogue.ToDictionary(game => game.id, StringComparer.OrdinalIgnoreCase);
        using (var dialog = new Form
        {
            Text = "Próximos juegos", ClientSize = new Size(640, 425), MinimumSize = new Size(430, 270),
            StartPosition = FormStartPosition.CenterParent, Font = Typeface(10f, FontStyle.Regular),
            BackColor = GSide, ForeColor = GInk
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var list = new ListBox
            {
                Dock = DockStyle.Fill, FormattingEnabled = true, IntegralHeight = false, AllowDrop = true,
                AccessibleName = "Cola de próximos juegos"
            };
            list.Format += (_, e) =>
            {
                if (e.ListItem is string id)
                    e.Value = byId.TryGetValue(id, out Entry game) ? game.title + " · " + Source(game) : "Ficha ausente · " + id;
            };
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            var status = GLabel("", 9f, GFog);
            status.AutoSize = true;
            layout.Controls.Add(list, 0, 0);
            layout.Controls.Add(actions, 0, 1);
            layout.Controls.Add(status, 0, 2);

            Button Add(string caption, Action handler)
            {
                Button button = GButton(caption);
                button.AutoSize = true;
                button.MinimumSize = new Size(82, 34);
                button.Click += (_, __) => handler();
                actions.Controls.Add(button);
                return button;
            }

            void RefreshRows(string selectId)
            {
                var ids = NormalizeUpcomingIds(ReadUpcomingIds(LibraryUserState.Read(UpcomingQueuePath)), canonical);
                list.BeginUpdate();
                try
                {
                    list.Items.Clear();
                    list.Items.AddRange(ids.Cast<object>().ToArray());
                    list.SelectedIndex = ids.FindIndex(id => String.Equals(id, selectId, StringComparison.OrdinalIgnoreCase));
                }
                finally
                {
                    list.EndUpdate();
                }
                status.Text = ids.Count + " juegos · Arrastra las fichas o usa Alt + flechas para ordenar";
            }

            string Current() => list.SelectedItem as string;
            void Update(string id, Action edit)
            {
                try { edit(); RefreshRows(id); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                    error is InvalidOperationException || error is ArgumentException)
                {
                    status.Text = error.Message;
                }
            }

            void MoveBy(int direction)
            {
                int next = list.SelectedIndex + direction;
                if (list.SelectedIndex < 0 || next < 0 || next >= list.Items.Count)
                    return;
                string id = Current();
                string target = (string)list.Items[next];
                Update(id, () => MoveUpcomingQueue(id, target, direction > 0, canonical));
            }

            Button add = Add("Añadir selección", () =>
            {
                if (selected == null)
                    return;
                string group = QueueGroup(selected.id, canonical);
                Update(selected.id, () => EditUpcomingQueue(canonical, current =>
                {
                    if (!current.Any(id => String.Equals(QueueGroup(id, canonical), group, StringComparison.OrdinalIgnoreCase)))
                        current.Add(selected.id);
                }));
            });
            add.Enabled = selected != null;
            Add("Subir", () => MoveBy(-1));
            Add("Bajar", () => MoveBy(1));
            Add("Quitar", () =>
            {
                string id = Current();
                if (id != null)
                    Update(null, () => EditUpcomingQueue(canonical, current =>
                        current.RemoveAll(item => String.Equals(item, id, StringComparison.OrdinalIgnoreCase))));
            });
            Add("Abrir cola", () => dialog.DialogResult = DialogResult.OK);

            list.KeyDown += (_, e) =>
            {
                if (e.Alt && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down))
                {
                    MoveBy(e.KeyCode == Keys.Up ? -1 : 1);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };

            Point dragStart = Point.Empty;
            string dragId = null;
            list.MouseDown += (_, e) =>
            {
                int index = list.IndexFromPoint(e.Location);
                dragId = e.Button == MouseButtons.Left && index >= 0 ? (string)list.Items[index] : null;
                dragStart = e.Location;
            };
            list.MouseMove += (_, e) =>
            {
                if (dragId != null && e.Button == MouseButtons.Left &&
                    (Math.Abs(e.X - dragStart.X) >= SystemInformation.DragSize.Width / 2 ||
                     Math.Abs(e.Y - dragStart.Y) >= SystemInformation.DragSize.Height / 2))
                {
                    string item = dragId;
                    dragId = null;
                    list.DoDragDrop(item, DragDropEffects.Move);
                }
            };
            list.MouseUp += (_, __) => dragId = null;
            list.DragOver += (_, e) => e.Effect =
                e.Data.GetDataPresent(DataFormats.StringFormat) && list.Items.Contains(e.Data.GetData(DataFormats.StringFormat))
                    ? DragDropEffects.Move : DragDropEffects.None;
            list.DragDrop += (_, e) =>
            {
                var point = list.PointToClient(new Point(e.X, e.Y));
                int index = list.IndexFromPoint(point);
                if (list.Items.Count == 0)
                    return;
                bool after = index < 0;
                if (index < 0)
                    index = list.Items.Count - 1;
                else
                {
                    Rectangle row = list.GetItemRectangle(index);
                    after = point.Y >= row.Top + row.Height / 2;
                }
                string id = e.Data.GetData(DataFormats.StringFormat) as string;
                string target = (string)list.Items[index];
                Update(id, () => MoveUpcomingQueue(id, target, after, canonical));
            };

            Update(null, () => { });
            return dialog.ShowDialog(parent) == DialogResult.OK;
        }
    }
}
