using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal enum GameRelationshipKind
{
    Edition,
    Demo,
    AddOn,
    EmulationVariant
}

internal sealed class GameRelationship
{
    public string ParentId { get; set; }
    public string RelatedId { get; set; }
    public GameRelationshipKind Kind { get; set; }
}

internal sealed class GameRelationshipState
{
    public List<GameRelationship> Links { get; set; } = new List<GameRelationship>();
    public List<GameRelationship> Rejected { get; set; } = new List<GameRelationship>();
}

internal sealed class GameRelationshipCandidate
{
    internal GameRelationship Proposal { get; }
    internal string Evidence { get; }
    internal int Confidence { get; }

    internal GameRelationshipCandidate(GameRelationship proposal, string evidence, int confidence)
    {
        Proposal = proposal;
        Evidence = evidence;
        Confidence = confidence;
    }
}

internal static class GameRelationshipIndex
{
    private static readonly StringComparer IdentityComparer = StringComparer.OrdinalIgnoreCase;
    private static readonly string[] EditionSuffixes =
    {
        " game of the year edition", " definitive edition", " complete edition",
        " ultimate edition", " deluxe edition", " goty edition", " gold edition", " standard edition"
    };
    private static readonly string[] DemoSuffixes = { " demo", " trial", " prueba", " playtest" };

    private sealed class NameEvidence
    {
        internal Entry Game;
        internal string Normalized;
        internal bool IsPrimary;
        internal bool IsDemo;
        internal bool IsEditionCore;
    }

    internal static IReadOnlyDictionary<string, string> Groups(IEnumerable<Entry> games,
        Func<Entry, string> initialIdentity, IEnumerable<GameRelationship> links)
    {
        var baseline = games.ToDictionary(game => game.id, initialIdentity, IdentityComparer);
        var roots = new Dictionary<string, string>(IdentityComparer);
        string Root(string identity)
        {
            string root = identity;
            while (roots.TryGetValue(root, out string next))
                root = next;
            while (roots.TryGetValue(identity, out string parent) && !IdentityComparer.Equals(parent, root))
            {
                roots[identity] = root;
                identity = parent;
            }
            return root;
        }

        foreach (GameRelationship link in links.Where(IsValid))
        {
            if (link.Kind != GameRelationshipKind.Edition && link.Kind != GameRelationshipKind.EmulationVariant)
                continue;
            if (baseline.TryGetValue(link.ParentId, out string main) &&
                baseline.TryGetValue(link.RelatedId, out string related))
            {
                main = Root(main);
                related = Root(related);
                if (!IdentityComparer.Equals(main, related))
                    roots[related] = main;
            }
        }
        return baseline.ToDictionary(pair => pair.Key, pair => Root(pair.Value), IdentityComparer);
    }

    internal static IReadOnlyList<GameRelationshipCandidate> Candidates(IEnumerable<Entry> games,
        IReadOnlyDictionary<string, string> grouped, GameRelationshipState state, Func<string, string> normalize,
        Func<Entry, bool> isEmulator)
    {
        var names = new Dictionary<string, List<NameEvidence>>(StringComparer.Ordinal);
        void Register(NameEvidence evidence)
        {
            if (evidence.Normalized.Length < 4)
                return;
            if (!names.TryGetValue(evidence.Normalized, out List<NameEvidence> entries))
                names[evidence.Normalized] = entries = new List<NameEvidence>();
            entries.Add(evidence);
        }

        foreach (Entry game in games)
        {
            string visible = normalize(game.title ?? "");
            string original = normalize(game.originalTitle ?? "");
            string demo = FindSuffix(original, DemoSuffixes) ?? FindSuffix(visible, DemoSuffixes);
            bool isDemo = demo != null;
            var aliases = new HashSet<string>((game.aliases ?? Array.Empty<string>()).Select(value => normalize(value ?? "")),
                StringComparer.Ordinal);
            aliases.Remove(visible);
            aliases.Remove(original);
            foreach (string value in new[] { visible, original }.Distinct(StringComparer.Ordinal))
            {
                string core = RemoveSuffix(value, DemoSuffixes) ?? RemoveSuffix(value, EditionSuffixes);
                Register(new NameEvidence { Game = game, Normalized = value, IsPrimary = true, IsDemo = isDemo });
                if (core != null)
                    Register(new NameEvidence { Game = game, Normalized = core, IsPrimary = true, IsDemo = isDemo, IsEditionCore = true });
            }
            foreach (string alias in aliases)
                Register(new NameEvidence { Game = game, Normalized = alias, IsDemo = isDemo });
        }

        var linked = new HashSet<string>(state.Links.Where(IsValid).Select(LinkKey), StringComparer.Ordinal);
        var rejected = new HashSet<string>(state.Rejected.Where(IsValid).Select(SuggestionKey), StringComparer.Ordinal);
        var suggestions = new Dictionary<string, GameRelationshipCandidate>(StringComparer.Ordinal);
        foreach (List<NameEvidence> matches in names.Values.Where(entries => entries.Count > 1))
        {
            for (int first = 0; first < matches.Count - 1; first++)
            {
                NameEvidence left = matches[first];
                for (int second = first + 1; second < matches.Count; second++)
                {
                    NameEvidence right = matches[second];
                    if (IdentityComparer.Equals(left.Game.id, right.Game.id) || left.IsDemo && right.IsDemo)
                        continue;

                    var kind = left.IsDemo || right.IsDemo ? GameRelationshipKind.Demo :
                        isEmulator(left.Game) && isEmulator(right.Game) ? GameRelationshipKind.EmulationVariant :
                        GameRelationshipKind.Edition;
                    if (kind == GameRelationshipKind.Demo && !left.IsEditionCore && !right.IsEditionCore)
                        continue;
                    if (kind != GameRelationshipKind.Demo &&
                        grouped.TryGetValue(left.Game.id, out string groupLeft) && grouped.TryGetValue(right.Game.id, out string groupRight) &&
                        IdentityComparer.Equals(groupLeft, groupRight))
                        continue;

                    bool keepOrder = kind == GameRelationshipKind.Demo ? !left.IsDemo :
                        IdentityComparer.Compare(left.Game.id, right.Game.id) < 0;
                    var proposal = new GameRelationship
                    {
                        ParentId = keepOrder ? left.Game.id : right.Game.id,
                        RelatedId = keepOrder ? right.Game.id : left.Game.id,
                        Kind = kind
                    };

                    string key = SuggestionKey(proposal);
                    if (linked.Contains(LinkKey(proposal)) || rejected.Contains(key))
                        continue;
                    int confidence = kind == GameRelationshipKind.Demo ? 3 :
                        left.IsPrimary && right.IsPrimary && !left.IsEditionCore && !right.IsEditionCore ? 3 : 2;
                    if (suggestions.TryGetValue(key, out GameRelationshipCandidate existing) && existing.Confidence >= confidence)
                        continue;
                    string evidence = kind == GameRelationshipKind.Demo ? "Coincide el título base y una ficha lleva marca de demo" :
                        left.IsEditionCore || right.IsEditionCore ? "Coincide el título al separar el sufijo de edición" :
                        left.IsPrimary && right.IsPrimary ? "Coinciden los títulos normalizados" : "Un alias coincide con un título o alias";
                    suggestions[key] = new GameRelationshipCandidate(proposal, evidence, confidence);
                }
            }
        }
        return suggestions.Values.OrderByDescending(row => row.Confidence)
            .ThenBy(row => row.Proposal.ParentId, IdentityComparer)
            .ThenBy(row => row.Proposal.RelatedId, IdentityComparer).ToArray();
    }

    internal static bool IsValid(GameRelationship link) =>
        link != null && !String.IsNullOrWhiteSpace(link.ParentId) && !String.IsNullOrWhiteSpace(link.RelatedId) &&
        !IdentityComparer.Equals(link.ParentId, link.RelatedId) && Enum.IsDefined(typeof(GameRelationshipKind), link.Kind);

    internal static string LinkKey(GameRelationship link)
    {
        string left = link.ParentId.ToUpperInvariant();
        string right = link.RelatedId.ToUpperInvariant();
        if (StringComparer.Ordinal.Compare(left, right) > 0) (left, right) = (right, left);
        return left.Length + ":" + left + right;
    }

    internal static string SuggestionKey(GameRelationship link) => (int)link.Kind + ":" + LinkKey(link);

    private static string FindSuffix(string value, string[] endings) =>
        endings.FirstOrDefault(ending => value.EndsWith(ending, StringComparison.Ordinal));

    private static string RemoveSuffix(string value, string[] endings)
    {
        string suffix = FindSuffix(value, endings);
        return suffix == null ? null : value.Substring(0, value.Length - suffix.Length).TrimEnd();
    }
}

internal partial class Program
{
    private static string GameRelationshipsPath => Path.Combine(Home, "Relaciones-juegos.json");

    private static GameRelationshipState ReadGameRelationships(string json)
    {
        var state = String.IsNullOrWhiteSpace(json) ? new GameRelationshipState() :
            SteamJson().Deserialize<GameRelationshipState>(json) ?? new GameRelationshipState();
        state.Links = (state.Links ?? new List<GameRelationship>()).Where(GameRelationshipIndex.IsValid).ToList();
        state.Rejected = (state.Rejected ?? new List<GameRelationship>()).Where(GameRelationshipIndex.IsValid).ToList();
        return state;
    }

    private static IReadOnlyDictionary<string, string> ApplyRelationshipGroups(IEnumerable<Entry> games, Func<Entry, string> baseIdentity)
    {
        GameRelationshipState state = ReadGameRelationships(LibraryUserState.Read(GameRelationshipsPath));
        GameFamilies families = BuildGameFamilies(games, baseIdentity, state, galaxyRelations);
        addOnParents = families.AddOns;
        return families.Groups;
    }

    private static void EditGameRelationships(Action<GameRelationshipState> edit)
    {
        LibraryUserState.Update(GameRelationshipsPath, json =>
        {
            GameRelationshipState state = ReadGameRelationships(json);
            edit(state);
            return SteamJson().Serialize(state);
        });
    }

    private static void ConfirmGameRelationship(GameRelationship link)
    {
        if (!GameRelationshipIndex.IsValid(link))
            throw new InvalidOperationException("Selecciona dos fichas diferentes.");

        EditGameRelationships(state =>
        {
            string key = GameRelationshipIndex.LinkKey(link);
            int index = state.Links.FindIndex(item => GameRelationshipIndex.LinkKey(item) == key);
            if (index >= 0)
                state.Links[index] = link;
            else
                state.Links.Add(link);
        });
    }

    private static void RejectGameRelationship(GameRelationship suggestion)
    {
        EditGameRelationships(state =>
        {
            string key = GameRelationshipIndex.SuggestionKey(suggestion);
            if (!state.Rejected.Any(item => GameRelationshipIndex.SuggestionKey(item) == key))
                state.Rejected.Add(suggestion);
        });
    }

    private static void UnlinkGameRelationship(GameRelationship link) =>
        EditGameRelationships(state => state.Links.RemoveAll(item =>
            GameRelationshipIndex.SuggestionKey(item) == GameRelationshipIndex.SuggestionKey(link)));

    private static string RelationshipKindLabel(GameRelationshipKind kind)
    {
        switch (kind)
        {
            case GameRelationshipKind.Edition: return "Edición";
            case GameRelationshipKind.Demo: return "Demo";
            case GameRelationshipKind.AddOn: return "Complemento";
            case GameRelationshipKind.EmulationVariant: return "Variante de emulación";
            default: return "";
        }
    }

    private static ComboBox RelationshipTypeSelector()
    {
        var select = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Width = 166, AccessibleName = "Tipo del vínculo"
        };
        select.Items.AddRange(Enum.GetValues(typeof(GameRelationshipKind)).Cast<GameRelationshipKind>()
            .Select(RelationshipKindLabel).Cast<object>().ToArray());
        select.SelectedIndex = 0;
        return select;
    }

    private static void ShowGameRelationships(Form parent, IEnumerable<Entry> games, Func<Entry, string> legacyIdentity = null)
    {
        Entry[] ordered = games.OrderBy(game => game.title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var entries = ordered.ToDictionary(game => game.id, StringComparer.OrdinalIgnoreCase);
        string Describe(string id) => entries.TryGetValue(id, out Entry game)
            ? game.title + " · " + Source(game) : "Ficha ausente · " + id;

        using (var dialog = new Form
        {
            Text = "Relaciones entre juegos", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(940, 490), MinimumSize = new Size(585, 330),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var tabs = new TabControl { Dock = DockStyle.Fill };
            var review = new TabPage("Posibles coincidencias");
            var editor = new TabPage("Relaciones guardadas");
            tabs.TabPages.AddRange(new[] { review, editor });
            var status = GLabel("", 9f, GFog);
            status.Dock = DockStyle.Bottom;
            status.Height = 35;
            dialog.Controls.Add(tabs);
            dialog.Controls.Add(status);

            var candidates = new ListView { Dock = DockStyle.Fill, FullRowSelect = true, View = System.Windows.Forms.View.Details, MultiSelect = false, HideSelection = false };
            candidates.AccessibleName = "Coincidencias sugeridas";
            candidates.Columns.Add("Ficha principal", 198);
            candidates.Columns.Add("Ficha relacionada", 198);
            candidates.Columns.Add("Evidencia", 322);
            candidates.Columns.Add("Confianza", 73);
            candidates.Columns.Add("Tipo propuesto", 136);
            var candidateControls = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
            var type = RelationshipTypeSelector();
            type.Margin = new Padding(3, 7, 3, 3);
            candidateControls.Controls.Add(type);
            review.Controls.Add(candidates);
            review.Controls.Add(candidateControls);

            var saved = new ListView { Dock = DockStyle.Fill, FullRowSelect = true, View = System.Windows.Forms.View.Details, MultiSelect = false, HideSelection = false };
            saved.AccessibleName = "Vínculos guardados";
            saved.Columns.Add("Ficha principal", 290);
            saved.Columns.Add("Ficha relacionada", 290);
            saved.Columns.Add("Tipo", 165);
            var savedControls = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(6) };
            var savedType = RelationshipTypeSelector();
            savedType.Margin = new Padding(3, 7, 3, 3);
            savedControls.Controls.Add(savedType);
            editor.Controls.Add(saved);
            editor.Controls.Add(savedControls);

            void RefreshRows()
            {
                GameRelationshipState state = ReadGameRelationships(LibraryUserState.Read(GameRelationshipsPath));
                var groups = BuildGameFamilies(ordered, legacyIdentity ?? KnownGameGroupId, state, galaxyRelations).Groups;
                candidates.BeginUpdate();
                saved.BeginUpdate();
                try
                {
                    candidates.Items.Clear();
                    saved.Items.Clear();
                    var suggestions = GameRelationshipIndex.Candidates(ordered.Where(game => !IsAuxiliaryContent(game)), groups, state, Searchable, Emulator);
                    foreach (GameRelationshipCandidate candidate in suggestions)
                    {
                        GameRelationship proposal = candidate.Proposal;
                        candidates.Items.Add(new ListViewItem(new[] { Describe(proposal.ParentId), Describe(proposal.RelatedId),
                            candidate.Evidence, candidate.Confidence == 3 ? "Alta" : "Media", RelationshipKindLabel(proposal.Kind) })
                        { Tag = candidate });
                    }
                    foreach (GameRelationship link in state.Links)
                        saved.Items.Add(new ListViewItem(new[] { Describe(link.ParentId), Describe(link.RelatedId),
                            RelationshipKindLabel(link.Kind) }) { Tag = link });

                    status.Text = suggestions.Count + " coincidencias para revisar · " + state.Links.Count +
                        " vínculos · " + state.Rejected.Count + " propuestas descartadas";
                }
                finally
                {
                    saved.EndUpdate();
                    candidates.EndUpdate();
                }
            }

            void PerformRelationshipEdit(Action action)
            {
                try { action(); RefreshRows(); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                    error is InvalidOperationException || error is ArgumentException)
                {
                    status.Text = error.Message;
                }
            }

            void AddButton(FlowLayoutPanel row, string label, Action click, bool primary = false)
            {
                Button button = GButton(label, primary);
                button.AutoSize = true;
                button.MinimumSize = new Size(118, 34);
                button.Click += (_, __) => PerformRelationshipEdit(click);
                row.Controls.Add(button);
            }

            GameRelationshipCandidate SelectedCandidate() => candidates.SelectedItems.Count == 0 ? null
                : candidates.SelectedItems[0].Tag as GameRelationshipCandidate;
            GameRelationship SelectedLink() => saved.SelectedItems.Count == 0 ? null
                : saved.SelectedItems[0].Tag as GameRelationship;
            candidates.SelectedIndexChanged += (_, __) =>
            {
                if (SelectedCandidate() is GameRelationshipCandidate candidate)
                    type.SelectedIndex = (int)candidate.Proposal.Kind;
            };
            saved.SelectedIndexChanged += (_, __) =>
            {
                if (SelectedLink() is GameRelationship link)
                    savedType.SelectedIndex = (int)link.Kind;
            };
            AddButton(candidateControls, "Confirmar relación", () =>
            {
                GameRelationship proposal = SelectedCandidate()?.Proposal;
                if (proposal == null) return;
                ConfirmGameRelationship(new GameRelationship { ParentId = proposal.ParentId,
                    RelatedId = proposal.RelatedId, Kind = (GameRelationshipKind)type.SelectedIndex });
            }, true);
            AddButton(candidateControls, "Descartar propuesta", () =>
            {
                if (SelectedCandidate() is GameRelationshipCandidate candidate)
                    RejectGameRelationship(candidate.Proposal);
            });
            AddButton(candidateControls, "Revisar descartes", () =>
            {
                if (MessageBox.Show(dialog, "¿Volver a mostrar todas las propuestas descartadas?", "Coincidencias",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    EditGameRelationships(state => state.Rejected.Clear());
            });
            AddButton(savedControls, "Añadir vínculo manual…", () => ShowManualGameRelationship(dialog, ordered), true);
            AddButton(savedControls, "Cambiar tipo", () =>
            {
                if (SelectedLink() is GameRelationship link)
                    ConfirmGameRelationship(new GameRelationship { ParentId = link.ParentId,
                        RelatedId = link.RelatedId, Kind = (GameRelationshipKind)savedType.SelectedIndex });
            });
            AddButton(savedControls, "Quitar vínculo seleccionado", () =>
            {
                if (SelectedLink() is GameRelationship link)
                    UnlinkGameRelationship(link);
            });
            PerformRelationshipEdit(() => { });
            dialog.ShowDialog(parent);
        }
    }

    private static void ShowManualGameRelationship(Form parent, Entry[] games)
    {
        using (var dialog = new Form
        {
            Text = "Añadir relación", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(710, 415), MinimumSize = new Size(480, 330),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(10) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            ListBox Picker(int column, string caption)
            {
                var label = GLabel(caption, 9f, GInk);
                label.AutoSize = true;
                var search = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Buscar " + caption.ToLowerInvariant() };
                var list = new ListBox { Dock = DockStyle.Fill, AccessibleName = caption,
                    FormattingEnabled = true, IntegralHeight = false, HorizontalScrollbar = true };
                list.Format += (_, e) =>
                {
                    if (e.ListItem is Entry game)
                        e.Value = game.title + " · " + Source(game);
                };
                void Filter()
                {
                    string value = Searchable(search.Text);
                    list.BeginUpdate();
                    list.Items.Clear();
                    list.Items.AddRange(games.Where(game => Searchable(game.title).Contains(value)).Cast<object>().ToArray());
                    list.EndUpdate();
                }
                search.TextChanged += (_, __) => Filter();
                Filter();
                layout.Controls.Add(label, column, 0);
                layout.Controls.Add(search, column, 1);
                layout.Controls.Add(list, column, 2);
                return list;
            }

            ListBox main = Picker(0, "Ficha principal");
            ListBox related = Picker(1, "Ficha relacionada");
            ComboBox type = RelationshipTypeSelector();
            Button save = GButton("Guardar relación", true);
            save.AutoSize = true;
            save.MinimumSize = new Size(130, 35);
            layout.Controls.Add(type, 0, 3);
            layout.Controls.Add(save, 1, 3);
            save.Click += (_, __) =>
            {
                if (!(main.SelectedItem is Entry first) || !(related.SelectedItem is Entry second) ||
                    String.Equals(first.id, second.id, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(dialog, "Selecciona dos fichas diferentes.", "Añadir relación");
                    return;
                }
                try
                {
                    ConfirmGameRelationship(new GameRelationship
                    { ParentId = first.id, RelatedId = second.id, Kind = (GameRelationshipKind)type.SelectedIndex });
                    dialog.Close();
                }
                catch (Exception error) when (error is IOException || error is InvalidOperationException ||
                    error is UnauthorizedAccessException || error is ArgumentException)
                {
                    MessageBox.Show(dialog, error.Message, "Añadir relación");
                }
            };
            dialog.ShowDialog(parent);
        }
    }
}
