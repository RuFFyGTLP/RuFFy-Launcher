using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

internal partial class Program
{
    // Sagas whose titles do not share a common beginning. Patterns read titles from PlainTitle.
    private static readonly (string Name, Regex Match)[] KnownSagas = SagaTable(
        "The Legend of Zelda", "^(?:the legend of )?zelda\\b",
        "Super Mario", "^(?:super mario|mario kart|mario party|luigis mansion)\\b",
        "Donkey Kong", "^donkey kong\\b",
        "Final Fantasy", "^final fantasy\\b",
        "Dragon Quest", "^dragon quest\\b",
        "Dragon Ball", "^dragon ball\\b",
        "Kingdom Hearts", "^kingdom hearts\\b",
        "Mana", "^(?:legend|trials|visions|secret) of mana\\b",
        "NieR", "^nier\\b",
        "Persona", "^persona \\d",
        "Grand Theft Auto", "^(?:grand theft auto|gta)\\b",
        "The Witcher", "^(?:the witcher|thronebreaker)\\b",
        "The Elder Scrolls", "^the elder scrolls\\b|^daggerfall unity\\b|^nehrim\\b",
        "Fallout", "^fallout\\b",
        "DOOM", "^(?:the ultimate |final )?doom\\b",
        "Quake", "^quake\\b",
        "Wolfenstein", "^wolfenstein\\b",
        "Half-Life", "^half life\\b",
        "Counter-Strike", "^counter strike\\b",
        "Call of Duty", "^call of duty\\b",
        "Battlefield", "^battlefield\\b",
        "Star Wars", "^(?:lego )?star wars\\b",
        "LEGO", "^(?:the )?lego\\b",
        "Batman: Arkham", "^batman arkham\\b",
        "Tomb Raider", "\\btomb raider\\b|^lara croft\\b",
        "Resident Evil", "^resident evil\\b",
        "Mortal Kombat", "^mortal kombat\\b",
        "Assassin's Creed", "^assassins creed\\b",
        "Far Cry", "^far cry\\b",
        "Watch Dogs", "^watch dogs\\b",
        "Prince of Persia", "\\bprince of persia\\b",
        "Tom Clancy's Ghost Recon", "\\bghost recon\\b",
        "Tom Clancy's Rainbow Six", "\\brainbow six\\b",
        "Tom Clancy's The Division", "\\btom clancys the division\\b",
        "Tom Clancy's Splinter Cell", "\\bsplinter cell\\b",
        "Might & Magic", "\\bmight (?:and )?magic\\b",
        "EA SPORTS FC · FIFA", "^(?:ea sports )?(?:fifa|fc \\d)",
        "Football Manager", "^football manager\\b",
        "Need for Speed", "^need for speed\\b|^burnout paradise\\b",
        "Plants vs. Zombies", "^plants vs zombies\\b",
        "Dragon Age", "^dragon age\\b",
        "Mass Effect", "^mass effect\\b",
        "Dead Space", "^dead space\\b",
        "Dead Island", "^dead island\\b",
        "The Sims", "^the sims\\b",
        "Metro", "^metro (?:2033|exodus|last light)\\b",
        "Mafia", "^mafia\\b",
        "BioShock", "^bioshock\\b",
        "Borderlands", "\\bborderlands\\b|^tiny tinas\\b",
        "Sid Meier's Civilization", "^sid meiers civilization\\b",
        "XCOM", "^xcom\\b",
        "Total War", "\\btotal war\\b",
        "Age of Empires", "^age of (?:empires|mythology)\\b",
        "Warhammer", "^warhammer\\b|^space hulk\\b|^necromunda\\b|^mordheim\\b",
        "Forza", "^forza\\b",
        "Halo", "^halo\\b",
        "Gears of War", "^gears(?: of war| 5)\\b",
        "Fable", "^fable\\b",
        "Hellblade", "\\bhellblade\\b",
        "Minecraft", "^minecraft\\b",
        "Microsoft Flight Simulator", "^microsoft flight simulator\\b",
        "Ori", "^ori and\\b",
        "Crash Bandicoot", "^crash bandicoot\\b",
        "Tony Hawk's Pro Skater", "^tony hawks\\b",
        "Teenage Mutant Ninja Turtles", "^teenage mutant ninja turtles\\b",
        "Oddworld", "^oddworld\\b",
        "Worms", "^worms\\b",
        "SteamWorld", "^steamworld\\b",
        "Trine", "^trine\\b",
        "Deus Ex", "^deus ex\\b",
        "Thief", "^thief\\b",
        "Hitman", "^hitman\\b",
        "Legacy of Kain", "\\blegacy of kain\\b",
        "Dishonored", "^dishonored\\b",
        "Darksiders", "^darksiders\\b",
        "Saints Row", "^saints row\\b",
        "Life is Strange", "^life is strange\\b",
        "Vampire: The Masquerade", "^vampire the masquerade\\b",
        "A Plague Tale", "\\bplague tale\\b",
        "The Walking Dead", "\\bwalking dead\\b",
        "Killing Floor", "^killing floor\\b",
        "Red Orchestra · Rising Storm", "^(?:red orchestra|rising storm)\\b",
        "WWI Game Series", "^(?:verdun|tannenberg|isonzo)$",
        "Warframe", "^warframe\\b",
        "Sniper Elite · Zombie Army", "^(?:sniper elite|zombie army)\\b",
        "MudRunner", "^(?:mudrunner|expeditions a mudrunner)\\b",
        "Kingdom", "^kingdom (?:classic|new lands)\\b",
        "Pinball", "^pinball arcade\\b",
        "Atari Recharged", "\\brecharged$",
        "Dungeons & Dragons", "^(?:baldurs gate|neverwinter|eye of the beholder|dungeon hack|dark sun|ravenloft|menzoberranzan|al qadim|curse of the azure bonds|pool of radiance|pools of darkness|secret of the silver blades|gateway to the savage frontier|treasures of the savage frontier|heroes of the lance|dragons of flame|war of the lance|shadow sorcerer|hillsfar|spelljammer|forgotten realms|idle champions|d d stronghold)\\b",
        "Ultima", "\\bultima\\b|^akalabeth\\b",
        "Dungeon Keeper", "^dungeon keeper\\b",
        "Lords of Midnight", "^(?:the lords of midnight|doomdarks revenge)$",
        "The Coma", "^the coma\\b",
        "FATE", "^fate(?:$| the | undiscovered)",
        "Syberia", "^syberia\\b",
        "Naruto", "^naruto\\b",
        "Mortal Shell", "^mortal shell\\b",
        "Shadowrun", "^shadowrun\\b",
        "Shadow Warrior", "^shadow warrior\\b",
        "Amnesia", "^amnesia\\b",
        "Deponia", "^deponia\\b",
        "The Whispered World", "\\bwhispered world\\b",
        "The Talos Principle", "^the talos principle\\b",
        "Orwell", "^orwell\\b",
        "Pillars of Eternity", "^(?:pillars of eternity|avowed)\\b");

    private static readonly Regex SagaNumber = new Regex(
        @"(?:\s(?:ep|episode|part|chapter))?\s(?:\d{1,4}(?:k\d+)?|i{1,3}|iv|vi{0,3}|ix|x|xi{1,3}|xiv|xv|two|three)$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly HashSet<string> CommonBeginnings = new HashSet<string>(StringComparer.Ordinal)
    { "the", "a", "world war", "stories", "symphonia", "dark", "escape", "hell", "return", "prologue" };

    private static (string, Regex)[] SagaTable(params string[] pairs) =>
        Enumerable.Range(0, pairs.Length / 2).Select(i => (pairs[2 * i],
            new Regex(pairs[2 * i + 1], RegexOptions.CultureInvariant))).ToArray();

    // The name before the subtitle and without its number: "Cat Quest II" and "Anno 1404 - History Edition".
    private static string SagaRoot(string title)
    {
        string name = Regex.Replace(title ?? "", "[™®©]", "").Trim();
        Match cut = Regex.Match(name, @"\s*:\s*|\s+[-–—]\s+");
        if (cut.Success && cut.Index > 1) name = name.Substring(0, cut.Index);
        string plain = StripSuffix(EditionSuffix, PlainTitle(name));
        string root = SagaNumber.Replace(plain, "").Trim();
        if (root.Length < 2 || CommonBeginnings.Contains(root)) return null;
        int words = root.Split(' ').Length;
        string[] visible = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return String.Join(" ", visible.Take(Math.Min(words, visible.Length))).TrimEnd(' ', ',', ':', '-', '!');
    }

    // Fills in the saga of the games that do not have one. A guess needs at least two different games.
    private static void InferSagas(IEnumerable<Entry> source)
    {
        var groups = source.Where(entry => !IsAuxiliaryContent(entry))
            .GroupBy(GameGroupId, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Entries: group.ToArray(), Main: group.OrderBy(IsTrialEdition).ThenBy(entry => entry.title.Length).First()))
            .ToArray();
        var proposals = new List<(Entry[] Entries, string Name)>();
        foreach (var group in groups)
        {
            string known = group.Entries.Select(entry => entry.series).FirstOrDefault(name => !String.IsNullOrWhiteSpace(name));
            if (known == null)
            {
                string[] titles = group.Entries.Select(entry => PlainTitle(entry.originalTitle ?? entry.title)).Distinct().ToArray();
                known = KnownSagas.FirstOrDefault(saga => titles.Any(title => saga.Match.IsMatch(title))).Name
                    ?? SagaRoot(group.Main.originalTitle ?? group.Main.title);
            }
            if (known != null) proposals.Add((group.Entries, known));
        }
        foreach (var saga in proposals.GroupBy(item => PlainTitle(item.Name), StringComparer.Ordinal)
            .Where(saga => saga.Count(item => !item.Entries.All(IsTrialEdition)) > 1))
        {
            string name = saga.GroupBy(item => item.Name).OrderByDescending(same => same.Count())
                .ThenBy(same => same.Key.Count(Char.IsUpper)).First().Key;
            foreach (Entry entry in saga.SelectMany(item => item.Entries).Where(entry => String.IsNullOrWhiteSpace(entry.series)))
            {
                entry.series = name;
                CaptureMetadataValues(entry, "Deducida del título", true);
            }
        }
    }

    private static int EpisodeNumber(Entry entry)
    {
        Match episode = Regex.Match(PlainTitle(entry.title), @"\b(?:ep|episode|part|chapter) (\d{1,3})\b", RegexOptions.CultureInvariant);
        return episode.Success ? Int32.Parse(episode.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0;
    }

    private static void VerifySagas()
    {
        if (EpisodeNumber(new Entry { title = "Serie, Ep. 12: Final" }) != 12 || EpisodeNumber(new Entry { title = "Serie 4" }) != 0)
            throw new InvalidOperationException("El número de episodio no se lee del título.");
        string[] titles = { "Cat Quest", "Cat Quest II", "Anno 1602", "Anno 1404 - History Edition", "Solitario", "FINAL FANTASY IX", "Final Fantasy XV" };
        List<Entry> games = titles.Select((title, i) => new Entry { id = "saga-" + i, title = title, system = "PC", ownedOnly = true }).ToList();
        InferSagas(games);
        if (games[0].series != "Cat Quest" || games[1].series != "Cat Quest" || games[2].series != "Anno" || games[3].series != "Anno" ||
            games[4].series != null || games[5].series != "Final Fantasy" || games[6].series != "Final Fantasy")
            throw new InvalidOperationException("Las sagas no se deducen bien de los títulos.");
    }
}
