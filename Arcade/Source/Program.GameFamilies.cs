using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Relations that GOG Galaxy already keeps in its local database. Keys are store release keys.
internal sealed class GalaxyRelations
{
    public Dictionary<string, string> work { get; set; }
    public Dictionary<string, string> dlc { get; set; }
    public Dictionary<string, int> year { get; set; }
}

internal partial class Program
{
    private static GalaxyRelations galaxyRelations;
    private static IReadOnlyDictionary<string, string> addOnParents = new Dictionary<string, string>();

    private static readonly Regex EditionSuffix = new Regex(
        @"\s(?:(?:the )?(?:game of the year|goty|definitive|deathinitive|complete|ultimate|deluxe|gold|enhanced|standard|premium|voidheart|decapitation|gourmet)(?: edition)?(?: deluxe)?|edition|(?:the )?complete (?:collection|pack)|directors cut|the final cut|(?:the )?windows(?: 10)?|win(?:10)?|pc|game preview|for xbox one|2010 edition)$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    // Demos, tests and the separate modes that Steam lists as if they were games.
    private static readonly Regex TrialSuffix = new Regex(
        @"\s(?:demo|trial|free trial|beta|open beta|tech beta|alpha|alpha version|ptr|playtest|testing|alpha testing|test branch|preview test|test server|public test(?: server)?|experimental|prologue|multiplayer|single player|(?<!vs )zombies)$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // A title without marks, accents or punctuation. Every rule below works on this form.
    private static string PlainTitle(string title) =>
        Searchable((title ?? "").Replace("'", "").Replace("’", "").Replace("Ⅲ", "3"));

    private static string StripSuffix(Regex suffix, string plain)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            string shorter = suffix.Replace(plain, "").TrimEnd();
            if (shorter.Length < 2 || shorter == plain) return plain;
            plain = shorter;
        }
        return plain;
    }

    private static bool IsTrialEdition(Entry entry) =>
        ContentKind(entry) == LibraryContentKind.Demo || TrialSuffix.IsMatch(PlainTitle(entry.originalTitle ?? entry.title));

    private static string ReleaseKey(Entry entry)
    {
        if (entry.id.StartsWith("galaxy-", StringComparison.OrdinalIgnoreCase)) return entry.id.Substring(7);
        if (entry.id.StartsWith("owned-steam-", StringComparison.OrdinalIgnoreCase)) return "steam_" + entry.id.Substring(12);
        if (IsSteamEntry(entry)) return "steam_" + entry.args[1];
        string store = VerifiedStoreGroupIdentity(entry);
        return store != null && store.StartsWith("galaxy-", StringComparison.OrdinalIgnoreCase) ? store.Substring(7) : null;
    }

    private static void ApplyGalaxyFacts(IEnumerable<Entry> games, GalaxyRelations relations)
    {
        if (relations == null) return;
        foreach (Entry entry in games)
        {
            string key = ReleaseKey(entry);
            if (key == null) continue;
            bool changed = false;
            if (entry.ownedOnly && String.IsNullOrWhiteSpace(entry.contentKind) && relations.dlc?.ContainsKey(key) == true)
            {
                entry.contentKind = "dlc";
                changed = true;
            }
            if (!entry.releaseYear.HasValue && relations.year != null && relations.year.TryGetValue(key, out int year))
            {
                entry.releaseYear = year;
                changed = true;
            }
            if (changed) CaptureMetadataValues(entry, "GOG Galaxy", true);
        }
    }

    private sealed class GameFamilies
    {
        internal IReadOnlyDictionary<string, string> Groups;
        internal IReadOnlyDictionary<string, string> AddOns;
    }

    // Joins the copies and editions of one game. Links made by the user come first, a discarded pair never joins.
    private static GameFamilies BuildGameFamilies(IEnumerable<Entry> source, Func<Entry, string> baseIdentity,
        GameRelationshipState state, GalaxyRelations relations)
    {
        Entry[] games = source.ToArray();
        var ids = StringComparer.OrdinalIgnoreCase;
        IReadOnlyDictionary<string, string> manual = GameRelationshipIndex.Groups(games, baseIdentity, state.Links);
        var members = games.GroupBy(entry => manual[entry.id], ids).ToDictionary(group => group.Key, group => group.ToList(), ids);
        var groupOf = new Dictionary<string, string>(ids);
        foreach (var pair in manual) groupOf[pair.Key] = pair.Value;
        var entryIds = new HashSet<string>(games.Select(entry => entry.id), ids);
        var rejected = new HashSet<string>(state.Rejected.Where(GameRelationshipIndex.IsValid)
            .Where(link => link.Kind != GameRelationshipKind.AddOn).Select(GameRelationshipIndex.LinkKey), StringComparer.Ordinal);
        var plain = games.ToDictionary(entry => entry.id, entry => PlainTitle(entry.originalTitle ?? entry.title), ids);

        bool Separated(List<Entry> left, List<Entry> right) => rejected.Count > 0 && left.Any(a => right.Any(b =>
            rejected.Contains(GameRelationshipIndex.LinkKey(new GameRelationship { ParentId = a.id, RelatedId = b.id }))));

        void Join(Entry first, Entry second)
        {
            string a = groupOf[first.id], b = groupOf[second.id];
            if (ids.Equals(a, b) || Separated(members[a], members[b])) return;
            // Identities that are not entry ids cannot be translated later, so they stay as the group name.
            bool keepFirst = entryIds.Contains(a) == entryIds.Contains(b) ? ids.Compare(a, b) < 0 : !entryIds.Contains(a);
            if (!keepFirst) (a, b) = (b, a);
            foreach (Entry moved in members[b]) groupOf[moved.id] = a;
            members[a].AddRange(members[b]);
            members.Remove(b);
        }

        Entry[] playable = games.Where(entry => !IsAuxiliaryContent(entry)).ToArray();
        if (relations?.work != null)
            foreach (var work in playable.Select(entry => (entry, key: ReleaseKey(entry)))
                .Where(item => item.key != null && relations.work.ContainsKey(item.key))
                .GroupBy(item => relations.work[item.key], StringComparer.Ordinal))
            {
                Entry[] same = work.Select(item => item.entry).ToArray();
                for (int i = 1; i < same.Length; i++) Join(same[0], same[i]);
            }

        // The same full title is the same game. Without an edition suffix, distant years mean a remake.
        void JoinTitles(Func<Entry, string> name, bool checkYears)
        {
            foreach (var copies in playable.GroupBy(name, StringComparer.Ordinal).Where(group => group.Key.Length >= 3))
            {
                Entry[] same = copies.ToArray();
                for (int i = 1; i < same.Length; i++)
                    for (int j = 0; j < i; j++)
                    {
                        if (checkYears && plain[same[i].id] != plain[same[j].id])
                        {
                            int[] left = Years(same[i]), right = Years(same[j]);
                            if (left.Length > 0 && right.Length > 0 && Math.Abs(left.Min() - right.Min()) > 3) continue;
                        }
                        Join(same[j], same[i]);
                    }
            }
        }
        int[] Years(Entry entry) => members[groupOf[entry.id]].Where(x => x.releaseYear.HasValue)
            .Select(x => x.releaseYear.Value).ToArray();
        JoinTitles(entry => plain[entry.id], false);
        JoinTitles(entry => StripSuffix(EditionSuffix, plain[entry.id]), true);

        // Copies of the same program share a card and are told apart by version.
        foreach (var program in games.Where(IsDetectedSoftware).GroupBy(entry => plain[entry.id], StringComparer.Ordinal))
            foreach (Entry copy in program.Skip(1)) Join(program.First(), copy);

        var bases = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (Entry entry in playable.Where(entry => !IsTrialEdition(entry)))
        {
            string full = plain[entry.id], core = StripSuffix(EditionSuffix, full);
            bases[full] = entry;
            if (!bases.ContainsKey(core)) bases[core] = entry;
        }
        foreach (Entry trial in playable.Where(IsTrialEdition))
            if (bases.TryGetValue(StripSuffix(EditionSuffix, StripSuffix(TrialSuffix, plain[trial.id])), out Entry full))
                Join(full, trial);

        var addOns = new Dictionary<string, string>(ids);
        var byKey = new Dictionary<string, Entry>(ids);
        foreach (Entry entry in playable)
            if (ReleaseKey(entry) is string key && !byKey.ContainsKey(key)) byKey[key] = entry;
        var byId = games.ToDictionary(entry => entry.id, ids);
        foreach (Entry extra in games.Where(entry => ContentKind(entry) == LibraryContentKind.Dlc ||
            ContentKind(entry) == LibraryContentKind.Soundtrack))
        {
            GameRelationship link = state.Links.LastOrDefault(item => item.Kind == GameRelationshipKind.AddOn && ids.Equals(item.RelatedId, extra.id));
            Entry parent = null;
            if (link != null) byId.TryGetValue(link.ParentId, out parent);
            string owner = null;
            if (parent == null && ReleaseKey(extra) is string key && relations?.dlc?.TryGetValue(key, out owner) == true && owner != null)
                byKey.TryGetValue(owner, out parent);
            string[] words = plain[extra.id].Split(' ');
            for (int length = words.Length - 1; parent == null && length > 0; length--)
            {
                string prefix = String.Join(" ", words.Take(length));
                if (prefix.Length >= 4) bases.TryGetValue(prefix, out parent);
            }
            if (parent != null) addOns[extra.id] = groupOf[parent.id];
        }
        return new GameFamilies { Groups = groupOf, AddOns = addOns };
    }

    // Remembers that an edition does not belong with the rest of its card.
    private static bool SeparateEdition(Entry edition, IEnumerable<Entry> siblings)
    {
        Entry[] others = siblings.Where(entry => entry.id != edition.id).ToArray();
        if (others.Length == 0) return false;
        EditGameRelationships(state =>
        {
            foreach (Entry other in others)
            {
                var pair = new GameRelationship { ParentId = other.id, RelatedId = edition.id, Kind = GameRelationshipKind.Edition };
                string key = GameRelationshipIndex.LinkKey(pair);
                state.Links.RemoveAll(link => GameRelationshipIndex.LinkKey(link) == key);
                if (!state.Rejected.Any(link => GameRelationshipIndex.SuggestionKey(link) == GameRelationshipIndex.SuggestionKey(pair)))
                    state.Rejected.Add(pair);
            }
        });
        return true;
    }

    private static string FamilySummary(int editions, int addOns, bool software) =>
        (editions > 1 ? "   ·   " + editions + (software ? " versiones" : " ediciones") : "") +
        (addOns == 0 ? "" : "   ·   " + addOns + (addOns == 1 ? " complemento" : " complementos"));

    private static void VerifyGameFamilies()
    {
        Entry Owned(string id, string title, int? year = null, string kind = null) =>
            new Entry { id = id, title = title, ownedOnly = true, releaseYear = year, contentKind = kind, system = "PC", engine = "Prueba" };
        var games = new List<Entry>
        {
            Owned("owned-steam-1", "Órbita™"), Owned("galaxy-epic_a", "ORBITA"), Owned("galaxy-gog_b", "Orbita: Game of the Year Edition"),
            Owned("galaxy-xboxone_c", "Nombre distinto"), Owned("galaxy-gog_d", "Orbita: Expansión lunar", null, "dlc"),
            Owned("galaxy-epic_e", "Orbita Demo"), Owned("owned-steam-3", "Orbita - Multiplayer"), Owned("owned-steam-2", "Orbita 2", 2015),
            Owned("galaxy-epic_f", "Faro", 2002), Owned("galaxy-gog_g", "Faro: Definitive Edition", 2020),
            Owned("galaxy-gog_h", "Pieza suelta", null, "dlc")
        };
        var relations = new GalaxyRelations
        {
            work = new Dictionary<string, string> { ["steam_1"] = "1", ["xboxone_c"] = "1" },
            dlc = new Dictionary<string, string> { ["gog_d"] = "xboxone_c", ["gog_h"] = null }
        };
        var state = new GameRelationshipState();
        GameFamilies result = BuildGameFamilies(games, entry => entry.id, state, relations);
        string orbit = result.Groups["owned-steam-1"];
        if (new[] { "galaxy-epic_a", "galaxy-gog_b", "galaxy-xboxone_c", "galaxy-epic_e", "owned-steam-3" }.Any(id => result.Groups[id] != orbit) ||
            result.Groups["owned-steam-2"] == orbit || result.Groups["galaxy-epic_f"] == result.Groups["galaxy-gog_g"] ||
            !result.AddOns.TryGetValue("galaxy-gog_d", out string parent) || parent != orbit || result.AddOns.ContainsKey("galaxy-gog_h"))
            throw new InvalidOperationException("Las copias, ediciones o complementos no se agrupan como deben.");
        state.Rejected.AddRange(games.Where(entry => entry.id != "galaxy-gog_b").Select(entry =>
            new GameRelationship { ParentId = entry.id, RelatedId = "galaxy-gog_b", Kind = GameRelationshipKind.Edition }));
        result = BuildGameFamilies(games, entry => entry.id, state, relations);
        if (result.Groups["galaxy-gog_b"] != "galaxy-gog_b" || result.Groups["galaxy-epic_a"] != result.Groups["owned-steam-1"])
            throw new InvalidOperationException("Separar una edición no se respeta o deshace el resto del grupo.");
    }
}
