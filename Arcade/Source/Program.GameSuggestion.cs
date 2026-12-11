using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class GameSuggestion
{
    internal Entry Edition { get; set; }
    internal double? TypicalMinutes { get; set; }

    internal static IReadOnlyDictionary<string, double> SessionMinutes(IEnumerable<SessionHistoryRow> rows)
    {
        return rows.Where(row => row.Observed && row.Outcome == LaunchOutcome.Closed && row.ExitCode == 0 &&
            row.DurationMilliseconds > 0 && !String.IsNullOrEmpty(row.EditionId))
            .GroupBy(row => row.EditionId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group =>
            {
                long[] samples = group.OrderByDescending(row => row.LastEvent).Take(20)
                    .Select(row => row.DurationMilliseconds.Value).OrderBy(duration => duration).ToArray();
                return ((double)samples[(samples.Length - 1) / 2] + samples[samples.Length / 2]) / 120000d;
            }, StringComparer.OrdinalIgnoreCase);
    }

    internal static GameSuggestion[] Candidates(IEnumerable<Entry> entries, IEnumerable<string> excluded,
        IReadOnlyDictionary<string, double> duration, Func<Entry, string> identity, Func<Entry, bool> ready,
        bool installedOnly, int maxMinutes)
    {
        var excludedIds = new HashSet<string>(excluded, StringComparer.OrdinalIgnoreCase);
        return entries.Where(entry => !excludedIds.Contains(identity(entry)) && (!installedOnly || ready(entry)))
            .Select(entry => new GameSuggestion
            {
                Edition = entry,
                TypicalMinutes = duration.TryGetValue(entry.id, out double minutes) ? (double?)minutes : null
            })
            .Where(suggestion => maxMinutes == 0 ||
                (suggestion.TypicalMinutes.HasValue && suggestion.TypicalMinutes.Value <= maxMinutes))
            .GroupBy(suggestion => identity(suggestion.Edition), StringComparer.OrdinalIgnoreCase)
            .Select(editions => editions.First())
            .ToArray();
    }
}

internal partial class Program
{
    private static string SkippedSuggestionsPath => Path.Combine(Home, "Sugerencias-excluidas.json");

    private static HashSet<string> ReadSkippedSuggestions(string current)
    {
        return new HashSet<string>(String.IsNullOrWhiteSpace(current) ? Array.Empty<string>() :
            SteamJson().Deserialize<string[]>(current) ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
    }

    private static void ShowGameSuggestion(Form parent, IEnumerable<Entry> scope, Action<Entry> select)
    {
        Entry[] games = scope.ToArray();
        var durations = GameSuggestion.SessionMinutes(SessionHistoryReader.Read(Path.Combine(Home, "Historial-arranques.tsv"), null));
        using var dialog = new Form
        {
            Text = "Elegir un juego", Width = 570, Height = 325, MinimumSize = new System.Drawing.Size(440, 290),
            StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Dpi
        };
        var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(12), WrapContents = false, AutoScroll = true };
        var installed = new CheckBox { Text = "Solo rutas comprobadas", Checked = true, AutoSize = true };
        var time = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Duración habitual de una sesión", Width = 290 };
        time.Items.AddRange(new[] { "Cualquier duración", "Hasta 30 minutos", "Hasta 60 minutos", "Hasta 120 minutos" });
        time.SelectedIndex = 0;
        var feedback = new Label { AutoSize = true, MaximumSize = new System.Drawing.Size(490, 0), Text = "La sugerencia respeta el filtro y la colección abiertos." };
        var pick = new Button { AutoSize = true, Text = "Sugerir" };
        var show = new Button { AutoSize = true, Text = "Seleccionar ficha", Enabled = false };
        var exclude = new Button { AutoSize = true, Text = "Excluir esta ficha de las sugerencias", Enabled = false };
        var includeAll = new Button { AutoSize = true, Text = "Volver a incluir todas las fichas" };
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        buttons.Controls.AddRange(new Control[] { pick, show });
        body.Controls.AddRange(new Control[] { installed, time, buttons, feedback, exclude, includeAll });
        dialog.Controls.Add(body);

        GameSuggestion current = null;
        var random = new Random();
        void Clear()
        {
            current = null;
            show.Enabled = exclude.Enabled = false;
        }
        installed.CheckedChanged += (_, _) => Clear();
        time.SelectedIndexChanged += (_, _) => Clear();
        pick.Click += (_, _) =>
        {
            try
            {
                var excluded = ReadSkippedSuggestions(LibraryUserState.Read(SkippedSuggestionsPath));
                GameSuggestion[] eligible = GameSuggestion.Candidates(games, excluded, durations, GameGroupId,
                    entry => !entry.ownedOnly && Reason(entry).Length == 0, installed.Checked, new[] { 0, 30, 60, 120 }[time.SelectedIndex]);
                if (eligible.Length > 1 && current != null) eligible = eligible.Where(item => item.Edition != current.Edition).ToArray();
                Clear();
                if (eligible.Length == 0)
                {
                    feedback.Text = "No hay fichas que coincidan. Los límites de duración requieren una sesión medida.";
                    return;
                }
                current = eligible[random.Next(eligible.Length)];
                feedback.Text = current.Edition.title + (current.TypicalMinutes.HasValue
                    ? " · Sesión habitual de " + current.TypicalMinutes.Value.ToString("0.#", CultureInfo.CurrentCulture) + " min"
                    : " · Sin estimación de duración");
                show.Enabled = exclude.Enabled = true;
            }
            catch (Exception error) { feedback.Text = error.Message; }
        };
        exclude.Click += (_, _) =>
        {
            if (current == null) return;
            try
            {
                string key = GameGroupId(current.Edition);
                LibraryUserState.Update(SkippedSuggestionsPath, data =>
                {
                    var existing = ReadSkippedSuggestions(data);
                    existing.Add(key);
                    return SteamJson().Serialize(existing.OrderBy(id => id).ToArray());
                });
                Clear();
                pick.PerformClick();
            }
            catch (Exception error) { feedback.Text = error.Message; }
        };
        includeAll.Click += (_, _) =>
        {
            try
            {
                LibraryUserState.Update(SkippedSuggestionsPath, _ => "[]");
                feedback.Text = "Las fichas vuelven a participar en las sugerencias.";
            }
            catch (Exception error) { feedback.Text = error.Message; }
        };
        show.Click += (_, _) => { if (current != null) dialog.DialogResult = DialogResult.OK; };
        dialog.AcceptButton = pick;
        if (dialog.ShowDialog(parent) == DialogResult.OK && current != null) select(current.Edition);
    }
}
