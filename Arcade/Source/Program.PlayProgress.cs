using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal enum PlayProgressStatus
{
    None,
    WantToPlay,
    Playing,
    Finished
}

internal sealed class PlayProgressMark
{
    internal PlayProgressStatus Status { get; }
    internal DateTimeOffset ChangedUtc { get; }
    internal PlayProgressMark(PlayProgressStatus status, DateTimeOffset changedUtc)
    {
        Status = status;
        ChangedUtc = changedUtc;
    }
}

internal partial class Program
{
    private sealed class StoredPlayProgress
    {
        public PlayProgressStatus Status { get; set; }
        public string Utc { get; set; }
    }

    private static string PlayProgressPath => Path.Combine(Home, "Progreso-juegos.json");

    private static Dictionary<string, StoredPlayProgress> ReadStoredPlayProgress(string text)
    {
        var stored = String.IsNullOrWhiteSpace(text) ? new Dictionary<string, StoredPlayProgress>() :
            SteamJson().Deserialize<Dictionary<string, StoredPlayProgress>>(text) ?? new Dictionary<string, StoredPlayProgress>();
        var canonical = new Dictionary<string, StoredPlayProgress>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in stored)
        {
            if (!canonical.TryGetValue(item.Key, out StoredPlayProgress previous) ||
                ReadProgressMark(item.Value)?.ChangedUtc > ReadProgressMark(previous)?.ChangedUtc ||
                ReadProgressMark(previous) == null)
                canonical[item.Key] = item.Value;
        }
        return canonical;
    }

    private static PlayProgressMark ReadProgressMark(StoredPlayProgress stored)
    {
        return stored != null && Enum.IsDefined(typeof(PlayProgressStatus), stored.Status) &&
            DateTimeOffset.TryParseExact(stored.Utc, "o", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset timestamp)
            ? new PlayProgressMark(stored.Status, timestamp.ToUniversalTime()) : null;
    }

    private static IReadOnlyDictionary<string, PlayProgressMark> ReadPlayProgressIndex(IEnumerable<Entry> games)
    {
        Dictionary<string, StoredPlayProgress> stored = ReadStoredPlayProgress(LibraryUserState.Read(PlayProgressPath));
        var index = new Dictionary<string, PlayProgressMark>(StringComparer.OrdinalIgnoreCase);
        foreach (Entry game in games)
        {
            if (!stored.TryGetValue(game.id, out StoredPlayProgress value))
                continue;
            PlayProgressMark mark = ReadProgressMark(value);
            string group = GameGroupId(game);
            if (mark != null && (!index.TryGetValue(group, out PlayProgressMark previous) ||
                mark.ChangedUtc > previous.ChangedUtc))
                index[group] = mark;
        }
        return index;
    }

    private static bool SetPlayProgress(Entry entry, IEnumerable<Entry> games, PlayProgressStatus status)
    {
        if (entry == null || String.IsNullOrWhiteSpace(entry.id) || !Enum.IsDefined(typeof(PlayProgressStatus), status))
            throw new InvalidOperationException("Selecciona una ficha y un estado válidos.");

        string group = GameGroupId(entry);
        string[] siblings = games.Where(game => String.Equals(GameGroupId(game), group, StringComparison.OrdinalIgnoreCase))
            .Select(game => game.id).Concat(new[] { entry.id }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        bool changed = false;
        LibraryUserState.Update(PlayProgressPath, previous =>
        {
            Dictionary<string, StoredPlayProgress> stored = ReadStoredPlayProgress(previous);
            PlayProgressMark last = siblings.Where(stored.ContainsKey).Select(id => ReadProgressMark(stored[id]))
                .Where(mark => mark != null).OrderByDescending(mark => mark.ChangedUtc).FirstOrDefault();
            changed = (last?.Status ?? PlayProgressStatus.None) != status;
            if (changed)
            {
                DateTimeOffset time = DateTimeOffset.UtcNow;
                if (last != null && time <= last.ChangedUtc && last.ChangedUtc < DateTimeOffset.MaxValue)
                    time = last.ChangedUtc.AddTicks(1);
                stored[entry.id] = new StoredPlayProgress { Status = status, Utc = time.ToString("o", CultureInfo.InvariantCulture) };
            }
            return SteamJson().Serialize(stored);
        });
        return changed;
    }

    private static string PlayProgressLabel(PlayProgressStatus status)
    {
        switch (status)
        {
            case PlayProgressStatus.WantToPlay: return "Quiero jugar";
            case PlayProgressStatus.Playing: return "Jugando";
            case PlayProgressStatus.Finished: return "Terminado";
            default: return "Sin marcar";
        }
    }

    private static bool ShowPlayProgressEditor(Form parent, Entry entry, IEnumerable<Entry> games)
    {
        if (entry == null)
            return false;
        Entry[] catalogue = games.ToArray();
        try
        {
            ReadPlayProgressIndex(catalogue).TryGetValue(GameGroupId(entry), out PlayProgressMark mark);
            using (var dialog = new Form
            {
                Text = "Progreso del juego", ClientSize = new Size(460, 181),
                MinimumSize = new Size(350, 205), StartPosition = FormStartPosition.CenterParent,
                Font = Typeface(10f, FontStyle.Regular), BackColor = GSide, ForeColor = GInk
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                dialog.Controls.Add(layout);
                var title = GLabel(entry.title, 11f, GInk);
                title.AutoSize = true;
                var state = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Progreso" };
                state.Items.AddRange(Enum.GetValues(typeof(PlayProgressStatus)).Cast<PlayProgressStatus>()
                    .Select(PlayProgressLabel).Cast<object>().ToArray());
                state.SelectedIndex = (int)(mark?.Status ?? PlayProgressStatus.None);
                var date = GLabel(mark == null ? "Todavía no hay cambios de estado." :
                    "Último cambio · " + mark.ChangedUtc.LocalDateTime.ToString("g", CultureInfo.CurrentCulture), 9f, GFog);
                date.AutoSize = true;
                Button save = GButton("Guardar estado", true);
                save.AutoSize = true;
                save.MinimumSize = new Size(120, 35);
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
                actions.Controls.Add(save);
                layout.Controls.Add(title, 0, 0);
                layout.Controls.Add(state, 0, 1);
                layout.Controls.Add(date, 0, 2);
                layout.Controls.Add(actions, 0, 3);
                dialog.AcceptButton = save;

                save.Click += (_, __) =>
                {
                    try
                    {
                        bool saved = SetPlayProgress(entry, catalogue, (PlayProgressStatus)state.SelectedIndex);
                        dialog.DialogResult = saved ? DialogResult.OK : DialogResult.Cancel;
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                        error is ArgumentException || error is InvalidOperationException)
                    {
                        date.Text = error.Message;
                    }
                };
                return dialog.ShowDialog(parent) == DialogResult.OK;
            }
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is ArgumentException || error is InvalidOperationException)
        {
            MessageBox.Show(parent, error.Message, "Progreso del juego", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }
}
