using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class GalaxyRenderHost
    {
        public bool Test { get; set; }
        public int RecentMode { get; set; }
        public Func<int> GetMode { get; set; }
        public Func<List<Entry>> GetGames { get; set; }
        public Func<Dictionary<string, int>> GetRecentOrder { get; set; }
        public Action<Dictionary<string, int>> SetRecentOrder { get; set; }
        public TextBox Input { get; set; }
        public Action<string[]> SetQuery { get; set; }
        public Func<Entry, bool> IsDemo { get; set; }
        public Func<Entry, bool> IsPairedDemo { get; set; }
        public Func<Entry, bool> ViewFilter { get; set; }
        public Func<ArcadeSearch> GetSearchIndex { get; set; }
        public Func<IEnumerable<Entry>, Entry> PreferEdition { get; set; }
        public ComboBox Order { get; set; }
        public HashSet<string> Covers { get; set; }
        public HashSet<string> ManualCoveredIds { get; set; }
        public Func<GameCollection> GetPersonalCollection { get; set; }
        public LibraryShelf Shelf { get; set; }
        public Func<Dictionary<string, string>> GetStates { get; set; }
        public Func<HashSet<string>> GetFavorites { get; set; }
        public Func<Dictionary<string, PlayStats>> GetPlayStats { get; set; }
        public Label CountLabel { get; set; }
        public Func<Entry> GetSelected { get; set; }
        public Action<Entry> SelectEntry { get; set; }
        public Func<int> GetGrouping { get; set; }
        public Func<Entry, string> GetSection { get; set; }
        public int SoftwareMode { get; set; }
        public int SagaMode { get; set; }
        public GroupedLibraryView Grouped { get; set; }
    }

    private static void RenderGalaxyShelf(GalaxyRenderHost host)
    {
        int mode = host.GetMode();
        List<Entry> games = host.GetGames();
        if (mode == host.RecentMode && !host.Test)
        {
            host.SetRecentOrder(RecentSessionEditions(games)
                .Select((session, index) => new { session.Edition.id, index })
                .ToDictionary(row => row.id, row => row.index, StringComparer.OrdinalIgnoreCase));
        }

        string text = Searchable(host.Input.Text);
        string[] query = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        host.SetQuery(query);
        Entry[] scope = games.Where(entry => mode == 7 ? host.IsDemo(entry) : mode == 2 || !host.IsPairedDemo(entry))
            .Where(host.ViewFilter).ToArray();
        ArcadeSearch searchIndex = host.GetSearchIndex();
        var ranks = scope.ToDictionary(x => x.id, x => searchIndex.Rank(x, text, query));
        bool suggestions = query.Length > 0 && ranks.Values.All(rank => rank == Int32.MaxValue);
        if (suggestions)
            ranks = scope.ToDictionary(x => x.id, x => searchIndex.SuggestionRank(x, query));

        IEnumerable<Entry> source = scope.Where(entry => ranks[entry.id] != Int32.MaxValue)
            .GroupBy(GameGroupId)
            .Select(group => host.PreferEdition(group.Where(entry => ranks[entry.id] == group.Min(x => ranks[x.id]))));

        int orderIndex = host.Order.SelectedIndex;
        HashSet<string> favorites = host.GetFavorites();
        Dictionary<string, string> states = host.GetStates();
        Dictionary<string, PlayStats> played = host.GetPlayStats();
        PlayStats Stats(Entry entry) => played.TryGetValue(GameGroupId(entry), out PlayStats stats) ? stats : null;
        IEnumerable<Entry> ordered = orderIndex == 1 && !suggestions ? source.OrderBy(SortTitle)
            : orderIndex == 2 && !suggestions ? source.OrderByDescending(SortTitle)
            : orderIndex == 3 && !suggestions ? source.OrderBy(x => String.IsNullOrWhiteSpace(x.series))
                .ThenBy(x => x.series).ThenBy(x => x.seriesOrder ?? Int32.MaxValue)
                .ThenBy(x => x.releaseYear ?? Int32.MaxValue).ThenBy(SortTitle)
            : orderIndex == 4 && !suggestions ? source.OrderBy(x => x.releaseYear ?? Int32.MaxValue).ThenBy(SortTitle)
            : orderIndex == 5 && !suggestions ? source.OrderByDescending(x => Stats(x)?.LastPlayed ?? DateTimeOffset.MinValue)
                .ThenBy(x => x.ownedOnly).ThenBy(SortTitle)
            : orderIndex == 6 && !suggestions ? source.OrderByDescending(x => Stats(x)?.TotalMilliseconds ?? -1)
                .ThenBy(x => x.ownedOnly).ThenBy(SortTitle)
            : source.OrderBy(x => ranks[x.id])
                .ThenBy(x => x.ownedOnly)
                .ThenBy(x => !favorites.Contains(GameGroupId(x)))
                .ThenBy(x => states[x.id] != "Ruta comprobada")
                .ThenByDescending(x => Stats(x)?.LastPlayed ?? DateTimeOffset.MinValue)
                .ThenBy(x => !host.Covers.Contains(x.id) && !host.ManualCoveredIds.Contains(x.id))
                .ThenBy(SortTitle);

        Dictionary<string, int> recentOrder = host.GetRecentOrder();
        GameCollection personalCollection = host.GetPersonalCollection();
        if (mode == host.RecentMode)
            ordered = source.OrderBy(x => recentOrder[x.id]);
        else if (personalCollection?.Smart == false && query.Length == 0 && orderIndex == 0)
            ordered = source.OrderBy(x => personalCollection.Members.IndexOf(GameGroupId(x)));
        if (suggestions) ordered = ordered.Take(12);

        int grouping = host.GetGrouping();
        bool byCategory = mode == host.SoftwareMode;
        List<Entry> list = ordered.ToList();
        if (grouping != 0)
        {
            var sections = list.GroupBy(host.GetSection, StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(section => byCategory ? Array.IndexOf(SoftwareCategories, section.Key) : 0)
                .ThenBy(section => section.Key == "Sin saga")
                .ThenBy(section => section.Key, StringComparer.CurrentCultureIgnoreCase);
            // Within a saga the default order is the order in which its games came out.
            list = (grouping == 2 && orderIndex == 0 && !byCategory
                ? sections.SelectMany(section => section.OrderBy(x => x.seriesOrder ?? Int32.MaxValue)
                    .ThenBy(x => x.releaseYear ?? Int32.MaxValue).ThenBy(EpisodeNumber).ThenBy(SortTitle))
                : sections.SelectMany(section => section)).ToList();
        }
        string emptyMessage = query.Length > 0 ? "No se encontr\u00f3 ning\u00fan juego. Prueba otro t\u00edtulo o borra la b\u00fasqueda."
            : mode == 2 ? "A\u00fan no tienes favoritos. Marca un juego con la estrella."
            : mode == host.RecentMode ? "Aqu\u00ed aparecer\u00e1n las ediciones que hayas abierto."
            : mode == host.SagaMode ? "No hay sagas con estos filtros. Una saga aparece cuando tienes al menos dos de sus juegos."
            : byCategory ? "Todav\u00eda no se ha detectado software. Usa Herramientas > Buscar emuladores y herramientas."
            : mode == 5 ? "No hay fichas por revisar con esta selecci\u00f3n."
            : "No hay juegos con estos filtros.";
        host.Shelf.ShowEntries(list, emptyMessage, x => states[x.id], x => host.GetFavorites().Contains(GameGroupId(x)), host.Test,
            grouping == 0 ? null : host.GetSection);
        host.CountLabel.Text = list.Count.ToString("N0") + (suggestions && list.Count > 0
            ? list.Count == 1 ? " sugerencia" : " sugerencias"
            : byCategory ? list.Count == 1 ? " programa" : " programas"
            : list.Count == 1 ? " juego" : " juegos");
        host.CountLabel.AccessibleName = host.CountLabel.Text;

        Entry current = host.GetSelected();
        Entry next = current == null ? null : list.FirstOrDefault(x => GameGroupId(x) == GameGroupId(current));
        host.SelectEntry(next ?? list.FirstOrDefault());
        if (next != null) host.Shelf.EnsureVisible(next);

        bool showGroups = grouping != 0 && host.Shelf.Compact && list.Count != 0;
        host.Shelf.Visible = !showGroups;
        host.Grouped.Visible = showGroups;
        if (grouping != 0)
        {
            host.Grouped.ShowGroups(list, host.GetSection, host.GetSelected());
        }
    }
}
