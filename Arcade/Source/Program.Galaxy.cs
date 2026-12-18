using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal partial class Program
{
	private static Form Galaxy(List<Entry> games, string openingEntry = null, string openingCollection = null,
		Func<Form, Entry, IEnumerable<Entry>, bool> showDiagnosis = null, Func<Form, Rectangle> sofaDisplayBounds = null,
		Func<Form, bool> returnWindow = null)
	{
		bool demoCapture = Environment.GetCommandLineArgs().Contains("--captura-demo");
		bool test = demoCapture || ArcadePerformanceEnabled || Environment.GetCommandLineArgs().Any(
			z => z == "--check" || z == "--render-preview" || z == "--render-real-preview");
		ApplyArcadeAccessibilityPreferences();
		ArcadeKeyboard keyboard = test ? new ArcadeKeyboard() : ReadArcadeKeyboard();
		Action refreshKeyboardHints = () => { };
		Dictionary<string, string> local = games.ToDictionary((Entry x) => x.id, (Entry x) => Reason(x));
		Dictionary<string, string> canonicalIds = games.ToDictionary(x => x.id, GameGroupId, StringComparer.OrdinalIgnoreCase);
		Func<string, string> canonical = id => canonicalIds.TryGetValue(id, out string groupId) ? groupId : id;
		Dictionary<string, Entry[]> editions = games.GroupBy(GameGroupId)
			.ToDictionary(group => group.Key, group => group.ToArray());
		Dictionary<string, string> states = games.ToDictionary(x => x.id, EffectiveState);
		ArcadeSearch Index(IEnumerable<Entry> entries) => new ArcadeSearch(entries, Searchable,
			x => x.system + " " + x.engine + " " + Source(x) + " " + x.genre + " " + x.series + " " +
				String.Join(" ", x.tags ?? Array.Empty<string>()), test ? null : SearchIndexPath);
		ArcadeSearch searchIndex = Index(games);
		HashSet<string> covers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string folder in new[] { "Portadas", "Portadas-Verticales" })
		{
			string images = Path.Combine(Home, folder);
			if (Directory.Exists(images))
				foreach (string image in Directory.EnumerateFiles(images))
					covers.Add(Path.GetFileNameWithoutExtension(image));
		}
		var manualCoveredIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		void RefreshManualCovers()
		{
			manualCoveredIds.Clear();
			if (!Directory.Exists(ManualCoverDirectory)) return;
			var filenames = new HashSet<string>(Directory.EnumerateFiles(ManualCoverDirectory, "*.jpg")
				.Select(Path.GetFileNameWithoutExtension), StringComparer.OrdinalIgnoreCase);
			if (filenames.Count == 0) return;
			foreach (Entry game in games)
				if (filenames.Contains(ManualCoverKey(game.id))) manualCoveredIds.Add(game.id);
		}
		RefreshManualCovers();
		string path = Path.Combine(Home, "Favoritos.txt");
		string prefPath = Path.Combine(Home, "Preferencias.txt");
		string initialHome = "todos";
		bool compactHome = false;
		bool returnFocus = false;
		HashSet<string> favorites = LibraryUserState.Favorites("", canonical);
		string userStateError = null;
		string[] array;
		if (!test)
		{
			try
			{
				string preferences = LibraryUserState.Read(prefPath).Trim();
				initialHome = LibraryHomePreference(preferences);
				compactHome = preferences.Contains("vista=lista");
				returnFocus = preferences.Contains("volverAlCerrar=si");
				favorites = LibraryUserState.Favorites(LibraryUserState.Read(path), canonical);
			}
			catch (IOException ex) { userStateError = ex.Message; }
			catch (UnauthorizedAccessException ex) { userStateError = ex.Message; }
		}
		string runningVersion = "v" + typeof(Program).Assembly.GetName().Version.ToString(3);
        var f = new ArcadeShellForm(demoCapture)
		{
			Text = "RuFFy Arcade " + runningVersion + " | Bibliotecas conectadas",
			ClientSize = new Size(1330, 850),
			MinimumSize = new Size(750, 470),
			StartPosition = FormStartPosition.CenterScreen,
			BackColor = GBack,
			ForeColor = GInk,
			Font = Typeface(10f, FontStyle.Regular),
			KeyPreview = true,
			Name = "GalaxyShell"
		};
		Icon arcadeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		f.Icon = arcadeIcon;
		f.HandleCreated += (_, _) => StyleArcadeWindow(f);
		f.Disposed += (_, _) => arcadeIcon?.Dispose();
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
		tableLayoutPanel.Dock = DockStyle.Fill;
		tableLayoutPanel.ColumnCount = 2;
		tableLayoutPanel.RowCount = 2;
		tableLayoutPanel.BackColor = GBack;
		tableLayoutPanel.Margin = Padding.Empty;
		TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
		tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
		tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 219f));
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		f.Controls.Add(tableLayoutPanel2);
        var workspace = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, TabIndex = 1 };
        tableLayoutPanel2.Controls.Add(workspace, 0, 1);
        tableLayoutPanel2.SetColumnSpan(workspace, 2);
        var libraryWorkspace = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = GBack, ColumnCount = 2, RowCount = 1
        };
        libraryWorkspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        libraryWorkspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 219));
        libraryWorkspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        workspace.Controls.Add(libraryWorkspace);
        Control settingsWorkspace = null;
        bool SettingsOpen() => settingsWorkspace != null;
        void CloseSettingsWorkspace()
        {
            if (settingsWorkspace == null) return;
            workspace.Controls.Remove(settingsWorkspace);
            settingsWorkspace.Dispose();
            settingsWorkspace = null;
            libraryWorkspace.Visible = true;
        }
		Panel rail = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = GSide,
			Margin = Padding.Empty
		};
		libraryWorkspace.Controls.Add(rail, 0, 0);
		Label label = GLabel("RuFFy Arcade", 14f, GInk, bold: true);
		label.SetBounds(60, 22, 157, 30);
		rail.Controls.Add(label);
		RailLogo railLogo = new RailLogo();
		railLogo.Left = 16;
		railLogo.Top = 21;
		railLogo.Width = 35;
		railLogo.Height = 35;
		RailLogo value = railLogo;
		rail.Controls.Add(value);
		Label label2 = GLabel("BIBLIOTECA LOCAL", 8f, GAccent, bold: true);
		label2.SetBounds(62, 50, 145, 16);
		rail.Controls.Add(label2);
		Panel panel = new Panel();
		panel.Left = 16;
		panel.Top = 73;
		panel.Width = 185;
		panel.Height = 1;
		panel.BackColor = GEdge;
		Panel value2 = panel;
		rail.Controls.Add(value2);
		FlowLayoutPanel nav = new LibraryRail
		{
			Left = 12,
			Top = 83,
			Width = 198,
			Height = 620,
			Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
			AutoScroll = true,
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false,
			Margin = Padding.Empty
		};
		rail.Controls.Add(nav);
		var panel3 = new TableLayoutPanel
		{
			Dock = DockStyle.Bottom, Height = 126, BackColor = GSide,
			ColumnCount = 1, RowCount = 3, Padding = new Padding(12, 4, 12, 8)
		};
		panel3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		for (int i = 0; i < 3; i++) panel3.RowStyles.Add(new RowStyle(SizeType.Percent, 1f));
		rail.Controls.Add(panel3);
		var button = GButton("Configuración", icon: "settings");
		var sofaToggle = GButton("Modo sofá", icon: "sofa");
		var button2 = GButton("Gestionar plataformas", icon: "platforms");
		var moreFilters = GButton("Filtros", icon: "filter");
		InterfaceButton[] footerActions = { button2, moreFilters, sofaToggle };
		for (int i = 0; i < footerActions.Length; i++)
		{
			InterfaceButton action = footerActions[i];
			action.Dock = DockStyle.Fill;
			action.AlignIconLeft = true;
			action.Margin = new Padding(0, 0, 0, 4);
			panel3.Controls.Add(action, 0, i);
		}
		        var libraryButton = GButton("Biblioteca");
        var viewButton = GButton("Vista");
        var toolsButton = GButton("Herramientas");
        var helpButton = GButton("Ayuda");
        var updateButton = GButton("Actualizaciones");
        var appToolbar = new FlowLayoutPanel
        {
            Name = "ArcadeAppToolbar", AccessibleName = "Controles generales",
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = GSide,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoScroll = true, TabIndex = 0
        };
        InterfaceButton[] appActions = { libraryButton, viewButton, button, toolsButton, helpButton, updateButton };
        for (int i = 0; i < appActions.Length; i++)
        {
            appActions[i].TabIndex = i;
            appActions[i].AccessibleName = appActions[i].Text;
            appToolbar.Controls.Add(appActions[i]);
        }
        rail.TabIndex = 1;
        var toolbarFrame = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = GSide, TabIndex = 0 };
        var versionBadge = GLabel(runningVersion, 10f, GAccent, bold: true);
        versionBadge.Name = "ArcadeRunningVersion";
        versionBadge.AccessibleName = "Versi\u00f3n en ejecuci\u00f3n " + runningVersion;
        versionBadge.AutoSize = false;
        versionBadge.Dock = DockStyle.Right;
        versionBadge.TextAlign = ContentAlignment.MiddleCenter;
        toolbarFrame.Controls.Add(appToolbar);
        toolbarFrame.Controls.Add(versionBadge);
        tableLayoutPanel2.Controls.Add(toolbarFrame, 0, 0);
        tableLayoutPanel2.SetColumnSpan(toolbarFrame, 2);
		void FitRailItems()
		{
			int dpi = Dpi(rail);
			int width = Math.Max(0, nav.ClientSize.Width - Math.Max(SystemInformation.VerticalScrollBarWidth, Px(17, dpi)) - Px(5, dpi));
			foreach (Control child in nav.Controls)
				child.Width = Math.Max(0, width - child.Margin.Horizontal);
		}
		rail.SizeChanged += delegate
		{
			int dpi = Dpi(rail);
			nav.Height = Math.Max(Px(32, dpi), rail.ClientSize.Height - nav.Top - panel3.Height - Px(4, dpi));
			nav.Width = Math.Max(0, rail.ClientSize.Width - Px(20, dpi));
			FitRailItems();
		};
		TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel();
		tableLayoutPanel3.Dock = DockStyle.Fill;
		tableLayoutPanel3.ColumnCount = 1;
		tableLayoutPanel3.RowCount = 4;
		tableLayoutPanel3.Padding = new Padding(24, 16, 24, 12);
		tableLayoutPanel3.Margin = Padding.Empty;
		tableLayoutPanel3.BackColor = GBack;
		TableLayoutPanel tableLayoutPanel4 = tableLayoutPanel3;
		tableLayoutPanel4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, 66f));
		tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, 48f));
		tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel4.RowStyles.Add(new RowStyle(SizeType.Absolute, 116f));
		tableLayoutPanel4.TabIndex = 2;
		libraryWorkspace.Controls.Add(tableLayoutPanel4, 1, 0);
		Label title = GLabel("Todos los juegos", 24f, GInk, bold: true);
		title.Dock = DockStyle.Fill;
		title.AutoEllipsis = true;
		title.TextAlign = ContentAlignment.MiddleLeft;
		title.AccessibleRole = AccessibleRole.StaticText;
		var header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
		var viewActions = new FlowLayoutPanel
		{
			Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Margin = Padding.Empty,
			FlowDirection = FlowDirection.LeftToRight
		};
		var groupingShortcut = GButton("Agrupar", icon: "group");
		groupingShortcut.AccessibleName = "Agrupar biblioteca";
		var actionsShortcut = GButton("Acciones", icon: "actions");
		actionsShortcut.AccessibleName = "Acciones de biblioteca";
		viewActions.Controls.AddRange(new Control[] { groupingShortcut, actionsShortcut });
		header.Controls.Add(title);
		header.Controls.Add(viewActions);
		tableLayoutPanel4.Controls.Add(header, 0, 0);
		TableLayoutPanel tableLayoutPanel5 = new TableLayoutPanel();
		tableLayoutPanel5.Dock = DockStyle.Fill;
		tableLayoutPanel5.ColumnCount = 5;
		tableLayoutPanel5.RowCount = 1;
		tableLayoutPanel5.Margin = Padding.Empty;
		TableLayoutPanel tableLayoutPanel6 = tableLayoutPanel5;
		tableLayoutPanel6.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 193f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 139f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 114f));
		TextBox input = new LibrarySearchBox
		{
			BackColor = GPanel,
			ForeColor = GInk,
			BorderStyle = BorderStyle.None,
			Font = Typeface(11f, FontStyle.Regular),
			AccessibleName = "Buscar juego",
			Margin = Padding.Empty
		};
		ComboBox filter = new LibraryComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = GPanel,
			ForeColor = GInk,
			AccessibleName = "Filtrar por plataforma",
			Margin = new Padding(10, 0, 0, 0)
		};
		var clearSearch = GButton("×", icon: "search-clear", iconOnly: true);
		clearSearch.Name = "ClearLibrarySearch";
		clearSearch.AccessibleName = "Borrar búsqueda";
		clearSearch.Visible = false;
		var searchBox = new LibrarySearchSurface(input, clearSearch) { Dock = DockStyle.Top, Margin = Padding.Empty };
		filter.Items.Add("Todas las plataformas");
		foreach (string item2 in from z in games.Select((Entry z) => z.system).Distinct()
			orderby z
			select z)
		{
			filter.Items.Add(item2);
		}
		filter.SelectedIndex = 0;
		ComboBox order = new LibraryComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = GPanel,
			ForeColor = GInk,
			AccessibleName = "Orden de juegos",
			Margin = new Padding(10, 0, 0, 0)
		};
		order.Items.AddRange(new object[] { "Destacados", "Nombre A–Z", "Nombre Z–A", "Saga", "Publicación" });
		order.SelectedIndex = 0;
		Label count = GLabel("", 9f, GFog);
		count.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		count.TextAlign = ContentAlignment.MiddleRight;
		count.AutoEllipsis = true;
		count.AccessibleName = "Resultados de biblioteca";
		tableLayoutPanel6.Controls.Add(searchBox, 0, 0);
		tableLayoutPanel6.Controls.Add(filter, 1, 0);
		tableLayoutPanel6.Controls.Add(order, 2, 0);
		tableLayoutPanel6.Controls.Add(count, 3, 0);
		tableLayoutPanel4.Controls.Add(tableLayoutPanel6, 0, 1);
		var density = GButton(compactHome ? "Portadas" : "Lista", icon: compactHome ? "grid" : "list");
		density.Dock = DockStyle.Top;
		density.AccessibleName = "Cambiar entre vista de lista y portadas";
		density.Margin = new Padding(3, 0, 0, 12);
		tableLayoutPanel6.Controls.Add(density, 4, 0);
		LibraryShelf shelf = new LibraryShelf { Dock = DockStyle.Fill, Margin = Padding.Empty, Compact = compactHome };
		var grouped = new GroupedLibraryView { Visible = false, BackColor = GBack, ForeColor = GInk };
		var shelfHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
		shelfHost.Controls.Add(shelf);
		shelfHost.Controls.Add(grouped);
		tableLayoutPanel4.Controls.Add(shelfHost, 0, 2);
		TableLayoutPanel tableLayoutPanel7 = new GameDetailsSurface();
		tableLayoutPanel7.Dock = DockStyle.Fill;
		tableLayoutPanel7.BackColor = GPanel;
		tableLayoutPanel7.ColumnCount = 3;
		tableLayoutPanel7.RowCount = 3;
		tableLayoutPanel7.Padding = new Padding(15, 9, 13, 7);
		tableLayoutPanel7.Margin = new Padding(0, 8, 0, 0);
		TableLayoutPanel tableLayoutPanel8 = tableLayoutPanel7;
		tableLayoutPanel8.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tableLayoutPanel8.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 123f));
		tableLayoutPanel8.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170f));
		tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
		tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Absolute, 27f));
		tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		Label dTitle = GLabel("", 14f, GInk, bold: true);
		Label dSub = GLabel("", 9f, GFog);
		Label dNote = GLabel("", 9f, GFog);
		dTitle.AutoEllipsis = true;
		dSub.AutoEllipsis = true;
		dNote.AutoEllipsis = true;
		dTitle.AccessibleName = "Título seleccionado";
		dSub.AccessibleName = "Plataforma y disponibilidad";
		dNote.AccessibleName = "Detalles de la ficha";
		var star = GButton("Favorito", icon: "star");
		var play = GButton("Jugar", primary: true, icon: "play");
		play.AccessibleName = "Jugar al seleccionado";
		var detailHints = new ToolTip { UseAnimation = !ReduceArcadeMotion, UseFading = !ReduceArcadeMotion };
		foreach (Label line in new[] { dTitle, dSub, dNote })
			line.TextChanged += (_, _) =>
			{
				line.AccessibleName = line.Text;
				detailHints.SetToolTip(line, line.Text);
			};
		Control[] array2 = new Control[5] { dTitle, dSub, dNote, star, play };
		foreach (Control control in array2)
		{
			control.Dock = DockStyle.Fill;
		}
		tableLayoutPanel8.Controls.Add(dTitle, 0, 0);
		tableLayoutPanel8.Controls.Add(dSub, 0, 1);
		tableLayoutPanel8.Controls.Add(dNote, 0, 2);
		tableLayoutPanel8.Controls.Add(star, 1, 0);
		tableLayoutPanel8.SetRowSpan(star, 2);
		tableLayoutPanel8.Controls.Add(play, 2, 0);
		tableLayoutPanel8.SetRowSpan(play, 2);
		tableLayoutPanel4.Controls.Add(tableLayoutPanel8, 0, 3);
		ComboBox launchChoice = new LibraryComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList,
			AccessibleName = "Edición seleccionada",
			BackColor = GPanel,
			ForeColor = GInk,
			FlatStyle = FlatStyle.Flat,
			Margin = new Padding(3, 2, 3, 2),
			Visible = false
		};
		tableLayoutPanel8.Controls.Add(launchChoice, 1, 2);
		var diagnosis = GButton("Diagnóstico", icon: "diagnostic");
		diagnosis.Dock = DockStyle.Fill;
		tableLayoutPanel8.Controls.Add(diagnosis, 2, 2);
		void StyleLibrarySelector(ComboBox selector)
		{
			if (SystemInformation.HighContrast) return;
			selector.DrawMode = DrawMode.OwnerDrawFixed;
			selector.DrawItem += (_, e) =>
			{
				bool highlighted = (e.State & DrawItemState.Selected) != 0;
				bool enabled = (e.State & DrawItemState.Disabled) == 0;
				using var fill = new SolidBrush(highlighted ? GAccent : GPanel);
				e.Graphics.FillRectangle(fill, e.Bounds);
				string value = e.Index >= 0 && e.Index < selector.Items.Count ? selector.GetItemText(selector.Items[e.Index]) : selector.Text;
				int inset = Math.Min(Px(4, Dpi(selector)), Math.Max(0, (e.Bounds.Width - 1) / 2));
				var textBounds = Rectangle.Inflate(e.Bounds, -inset, 0);
				TextRenderer.DrawText(e.Graphics, value, selector.Font, textBounds,
					highlighted ? GBack : enabled ? GInk : GFog,
					TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				e.DrawFocusRectangle();
			};
		}
		StyleLibrarySelector(filter);
		StyleLibrarySelector(order);
		StyleLibrarySelector(launchChoice);
		Entry selected = null;
		bool choosingEdition = false;
		var advancedFilters = new LibraryFilters();
		IReadOnlyDictionary<string, PlayProgressMark> playProgress = test
			? new Dictionary<string, PlayProgressMark>() : ReadPlayProgressIndex(games);
		PlayProgressMark ProgressFor(Entry entry) => playProgress.TryGetValue(GameGroupId(entry), out PlayProgressMark mark) ? mark : null;
		GameCollection personalCollection = null;
		int grouping = 0;
		bool reloading = false;
		bool compactByWindow = false;
		int mode = 0;
		string sourceFilter = null;
		bool defaultCompact = compactHome;
		string ViewKey() => personalCollection?.Id ?? ("vista-" + mode + "-" + (sourceFilter ?? "todas"));
		void SavePersonalView()
		{
			if (test) return;
			try
			{
				SaveCollectionView(ViewKey(), new CollectionViewPreference
				{
					Search = input.Text, System = filter.SelectedItem as string, Order = order.SelectedIndex,
					Compact = compactHome, Group = grouping, Genre = advancedFilters.Genre,
					Availability = advancedFilters.Availability, FavoritesOnly = advancedFilters.FavoritesOnly,
					ShowHidden = advancedFilters.ShowHidden
				});
			}
			catch (Exception error) { dNote.Text = error.Message; }
		}
		void RestorePersonalView()
		{
			if (test) return;
			try
			{
				var views = ReadCollectionViews(LibraryUserState.Read(CollectionViewsPath));
				if (!views.TryGetValue(ViewKey(), out CollectionViewPreference view))
					view = new CollectionViewPreference { Compact = defaultCompact };
				reloading = true;
				input.Text = view.Search ?? "";
				filter.SelectedIndex = Math.Max(0, filter.Items.IndexOf(view.System ?? ""));
				order.SelectedIndex = Math.Max(0, Math.Min(order.Items.Count - 1, view.Order));
				compactHome = view.Compact;
				shelf.Compact = compactHome || compactByWindow;
				density.Text = shelf.Compact ? "Portadas" : "Lista";
				density.IconKey = shelf.Compact ? "grid" : "list";
				grouping = Math.Max(0, Math.Min(3, view.Group));
				advancedFilters = new LibraryFilters
				{
					Genre = view.Genre, Availability = Math.Max(0, Math.Min(3, view.Availability)),
					FavoritesOnly = view.FavoritesOnly, ShowHidden = view.ShowHidden
				};
				moreFilters.Text = advancedFilters.Count > 0 ? "Filtros (" + advancedFilters.Count + ")" : "Filtros";
			}
			catch (Exception error) { dNote.Text = error.Message; }
			finally { reloading = false; }
		}
		const int recentMode = 8;
		var recentOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		var launchesInProgress = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		long lastLaunchRequest = 0;
		Entry[] choices = Array.Empty<Entry>();
		bool narrowLayout = false;
		string[] query = Array.Empty<string>();
		List<Button> buttons = new List<Button>();
		Dictionary<Button, Action> navigationActions = new Dictionary<Button, Action>();
		Func<Entry> effective = () => launchChoice.SelectedIndex >= 0
			&& launchChoice.SelectedIndex < choices.Length ? choices[launchChoice.SelectedIndex] : selected;
		string ActionLabel(Entry entry) => mode == recentMode && entry != null && Reason(entry).Length == 0
			? "Continuar" : LaunchButtonLabel(entry);
		Action updateDetails = delegate
		{
			Entry entry = effective();
			dTitle.Text = ((selected?.id == "tp-dolphin") ? "Zelda: Twilight Princess" : selected?.title)
				?? "Ningún juego en esta vista";
			dSub.Text = entry != null
				? entry.system + "   ·   " + Source(entry) + "   ·   " + EffectiveState(entry)
				: "Cambia los filtros o marca un juego como favorito.";
			PlayProgressMark progress = entry == null ? null : ProgressFor(entry);
			if (progress != null && progress.Status != PlayProgressStatus.None)
				dSub.Text += "   ·   " + PlayProgressLabel(progress.Status) + " " + progress.ChangedUtc.LocalDateTime.ToString("d");
			string reason = entry != null ? Reason(entry) : null;
			dNote.Text = catalogRecoveryMessage ?? (!string.IsNullOrEmpty(reason) ? reason : entry?.note ?? userStateError ?? "");
			star.Enabled = selected != null;
			bool favoriteSelected = selected != null && favorites.Contains(GameGroupId(selected));
			star.Text = "Favorito";
			star.IconKey = favoriteSelected ? "star-filled" : "star";
			star.AccessibleName = favoriteSelected ? "Quitar de favoritos" : "Añadir a favoritos";
			bool launchInProgress = entry != null && launchesInProgress.Contains(entry.id);
			play.Enabled = entry != null && !launchInProgress;
			play.Text = launchInProgress ? "Abriendo…" : ActionLabel(entry);
			play.IconKey = !launchInProgress && entry != null && String.IsNullOrEmpty(reason) ? "play" : "diagnostic";
			play.AccessibleName = play.Text;
			diagnosis.Enabled = entry != null;
		};
		Action<Entry> select = entry =>
		{
			bool changed = selected != entry;
			selected = entry;
			if (changed || (entry != null && choices.Length == 0))
			{
				choosingEdition = true;
				try
				{
					choices = entry == null ? Array.Empty<Entry>() : editions[GameGroupId(entry)];
					launchChoice.Items.Clear();
					foreach (Entry choice in choices)
					{
						string platform = Source(choice);
						string engine = choice.engine;
						launchChoice.Items.Add(string.IsNullOrWhiteSpace(engine) || engine == platform
							? platform : platform + " · " + engine);
					}
					launchChoice.Visible = choices.Length > 1;
					launchChoice.SelectedIndex = Array.IndexOf(choices, entry);
				}
				finally { choosingEdition = false; }
			}
			shelf.SetSelected(entry);
			updateDetails();
		};
		void PlayWithGamepad()
		{
			if (!play.Enabled) return;
			if (choices.Length > 1)
			{
				int edition = launchChoice.SelectedIndex;
				using Form picker = BuildGamepadEditionPicker(choices, edition, index => edition = index);
				if (picker.ShowDialog(f) != DialogResult.OK) return;
				launchChoice.SelectedIndex = edition;
			}
			play.PerformClick();
		}
		shelf.Selected += select;
		shelf.ActivateSelection += () => play.PerformClick();
		grouped.Pick += select;
		grouped.ActivateSelection += () => play.PerformClick();
		launchChoice.SelectedIndexChanged += delegate
		{
			if (choosingEdition || effective() == null) return;
			updateDetails();
			if (!test)
			{
				try { RememberEdition(effective()); }
				catch (IOException ex) { dNote.Text = "No se pudo guardar la edición: " + ex.Message; }
				catch (UnauthorizedAccessException ex) { dNote.Text = "No se pudo guardar la edición: " + ex.Message; }
				catch (InvalidOperationException ex) { dNote.Text = "No se pudo guardar la edición: " + ex.Message; }
			}
		};
		Action render = null;
		diagnosis.Click += async (_, __) =>
		{
			Entry entry = effective();
			if (test || entry == null) return;
			bool retry = (showDiagnosis ?? ShowLaunchDiagnosis)(f, entry, games);
			playProgress = ReadPlayProgressIndex(games);
			int scroll = shelf.ScrollOffset;
			RefreshManualCovers();
			local[entry.id] = Reason(entry);
			states[entry.id] = EffectiveState(entry);
			render();
			int repairedEdition = Array.FindIndex(choices, choice => String.Equals(choice.id, entry.id, StringComparison.OrdinalIgnoreCase));
			if (repairedEdition >= 0 && launchChoice.SelectedIndex != repairedEdition)
			{
				choosingEdition = true;
				try { launchChoice.SelectedIndex = repairedEdition; }
				finally { choosingEdition = false; }
				updateDetails();
			}
			shelf.RestoreScrollOffset(scroll);
			if (retry) await PlaySelected(entry);
		};
		Func<Entry, bool> view = x => !IsAuxiliaryContent(x)
			&& (mode != 1 || local[x.id] == "" || x.id == "fortnite" || x.id == "absolum")
			&& (mode != 2 || favorites.Contains(GameGroupId(x))) && (mode != 3 || Emulator(x))
			&& (mode != 4 || (!Emulator(x) && !x.ownedOnly))
			&& (mode != 5 || (!x.ownedOnly && states[x.id] != "Ruta comprobada"))
			&& (mode != 6 || x.ownedOnly)
			&& (filter.SelectedIndex == 0 || x.system == (string)filter.SelectedItem)
			&& (sourceFilter == null || Source(x) == sourceFilter)
			&& advancedFilters.Includes(x, states[x.id], favorites.Contains(GameGroupId(x)))
			&& (personalCollection == null || personalCollection.Includes(GameGroupId(x), Source(x), x.genre,
				states[x.id], favorites.Contains(GameGroupId(x)), ProgressFor(x)?.Status ?? PlayProgressStatus.None))
			&& (mode != recentMode || recentOrder.ContainsKey(x.id));
		Func<Entry, string> demoBase = (Entry x) => Regex.Replace(x.title.Trim(), "(?:\\s*[-–—:]\\s*|\\s+)Demo$", "", RegexOptions.IgnoreCase).Trim();
		Func<Entry, bool> demo = x => ContentKind(x) == LibraryContentKind.Demo;
		HashSet<string> fullSteam = new HashSet<string>(from x in games
			where Source(x) == "Steam" && !demo(x)
			select x.title.Trim(), StringComparer.OrdinalIgnoreCase);
		Func<Entry, bool> pairedDemo = x => Source(x) == "Steam" && demo(x) && fullSteam.Contains(demoBase(x));
		render = delegate
		{
			if (mode == recentMode && !test)
				recentOrder = RecentSessionEditions(games).Select((session, index) => new { session.Edition.id, index })
					.ToDictionary(row => row.id, row => row.index, StringComparer.OrdinalIgnoreCase);
			string text = Searchable(input.Text);
			query = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			Entry[] scope = games.Where(entry => mode == 7 ? demo(entry) : mode == 2 || !pairedDemo(entry))
				.Where(view).ToArray();
			var ranks = scope.ToDictionary(x => x.id, x => searchIndex.Rank(x, text, query));
			bool suggestions = query.Length > 0 && ranks.Values.All(rank => rank == Int32.MaxValue);
			if (suggestions)
				ranks = scope.ToDictionary(x => x.id, x => searchIndex.SuggestionRank(x, query));
			IEnumerable<Entry> source = scope.Where(entry => ranks[entry.id] != Int32.MaxValue).GroupBy(GameGroupId)
				.Select(group => PreferEdition(group.Where(entry => ranks[entry.id] == group.Min(x => ranks[x.id]))));
			IEnumerable<Entry> ordered = order.SelectedIndex == 1 && !suggestions ? source.OrderBy(SortTitle)
				: order.SelectedIndex == 2 && !suggestions ? source.OrderByDescending(SortTitle)
				: order.SelectedIndex == 3 && !suggestions ? source.OrderBy(x => String.IsNullOrWhiteSpace(x.series))
					.ThenBy(x => x.series).ThenBy(x => x.seriesOrder ?? Int32.MaxValue)
					.ThenBy(x => x.releaseYear ?? Int32.MaxValue).ThenBy(SortTitle)
				: order.SelectedIndex == 4 && !suggestions ? source.OrderBy(x => x.releaseYear ?? Int32.MaxValue).ThenBy(SortTitle)
				: source.OrderBy(x => ranks[x.id]).ThenBy(x => !covers.Contains(x.id) && !manualCoveredIds.Contains(x.id)).ThenBy(x => x.ownedOnly)
					.ThenBy(x => x.id != "oot").ThenBy(SortTitle);
			if (mode == recentMode) ordered = source.OrderBy(x => recentOrder[x.id]);
			else if (personalCollection?.Smart == false && query.Length == 0 && order.SelectedIndex == 0)
				ordered = source.OrderBy(x => personalCollection.Members.IndexOf(GameGroupId(x)));
			if (suggestions) ordered = ordered.Take(12);
			List<Entry> list = ordered.ToList();
			string emptyMessage = query.Length > 0 ? "No se encontró ningún juego. Prueba otro título o borra la búsqueda."
				: mode == 2 ? "Aún no tienes favoritos. Marca un juego con la estrella."
				: mode == recentMode ? "Aquí aparecerán las ediciones que hayas abierto."
				: mode == 5 ? "No hay fichas por revisar con esta selección."
				: "No hay juegos con estos filtros.";
			shelf.ShowEntries(list, emptyMessage, x => states[x.id], x => favorites.Contains(GameGroupId(x)), test);
			count.Text = list.Count.ToString("N0") + (suggestions && list.Count > 0
				? list.Count == 1 ? " sugerencia" : " sugerencias"
				: list.Count == 1 ? " juego" : " juegos");
			count.AccessibleName = count.Text;
			Entry next = selected == null ? null : list.FirstOrDefault(x => GameGroupId(x) == GameGroupId(selected));
			select(next ?? list.FirstOrDefault());
			if (next != null) shelf.EnsureVisible(next);
			bool showGroups = grouping != 0 && list.Count != 0;
			shelf.Visible = !showGroups;
			grouped.Visible = showGroups;
			if (grouping != 0)
			{
				grouped.ShowGroups(list, x => grouping == 1 ? Source(x) : grouping == 2
					? (String.IsNullOrWhiteSpace(x.series) ? "Sin saga" : x.series) : states[x.id], selected);
			}
		};
		density.Click += delegate
		{
			bool compact = !shelf.Compact;
			try
			{
				if (!test && personalCollection == null)
				{
					SaveLibraryPreferences(prefPath, null, compact);
					defaultCompact = compact;
				}
				shelf.Compact = compact;
				compactHome = compact;
				SavePersonalView();
				density.Text = compact ? "Portadas" : "Lista";
				density.IconKey = compact ? "grid" : "list";
				render();
			}
			catch (IOException ex) { dNote.Text = ex.Message; }
			catch (UnauthorizedAccessException ex) { dNote.Text = ex.Message; }
		};
		string[] names = { "Todos los juegos", "Instalados", "Favoritos", "Emulación", "PC y ports", "Por revisar", "No instalados", "Demos", "Recientes" };
		string[] sourceNames = new string[9] { "Steam", "GOG", "Xbox / Microsoft", "Epic Games", "EA app", "Ubisoft Connect", "PlayStation", "Emuladores", "Local y ports" };
		void ChooseRail(Button chosen)
		{
			foreach (RailItem station in buttons.OfType<RailItem>())
				station.Chosen = station == chosen;
		}
		for (int num2 = 0; num2 < names.Length; num2++)
		{
			if (num2 == 3)
			{
				Label label3 = GLabel("COLECCIONES", 7f, GFog, bold: true);
				label3.Width = 185;
				label3.Height = 25;
				label3.Padding = new Padding(9, 8, 0, 0);
				nav.Controls.Add(label3);
			}
			int n = num2;
			RailItem b = new RailItem(names[num2], (new[] { "library", "installed", "star", "emulator", "pc", "review", "owned", "demo", "recent" })[num2], -1, GAccent);
			Action navigate = delegate
			{
				SavePersonalView();
				mode = n;
				personalCollection = null;
				sourceFilter = null;
				title.Text = names[n];
				ChooseRail(b);
				RestorePersonalView();
				render();
			};
			b.Click += (_, __) => navigate();
			navigationActions.Add(b, navigate);
			buttons.Add(b);
			nav.Controls.Add(b);
		}
		var personal = new RailItem("Mis colecciones", "collections", -1, GAccent);
		Action openCollections = () =>
		{
			SavePersonalView();
			personalCollection = ShowCollections(f, games, effective(), personalCollection,
				entry => favorites.Contains(GameGroupId(entry)), EffectiveState, playProgress);
			mode = 0;
			sourceFilter = null;
			title.Text = personalCollection?.Name ?? names[0];
			ChooseRail(personalCollection == null ? buttons[0] : personal);
			RestorePersonalView();
			render();
		};
		personal.Click += (_, __) => openCollections();
		navigationActions.Add(personal, openCollections);
		buttons.Add(personal);
		nav.Controls.Add(personal);
		var upcoming = new RailItem("Próximos juegos", "queue", -1, GAccent);
		Action openUpcoming = () =>
		{
			SavePersonalView();
			if (!ShowUpcomingQueue(f, games, effective())) return;
			personalCollection = new GameCollection
			{
				Id = "cola-personal", Name = "Próximos juegos", Members = ReadUpcomingQueue(games)
			};
			mode = 0;
			sourceFilter = null;
			title.Text = personalCollection.Name;
			ChooseRail(upcoming);
			RestorePersonalView();
			render();
		};
		upcoming.Click += (_, __) => openUpcoming();
		navigationActions.Add(upcoming, openUpcoming);
		buttons.Add(upcoming);
		nav.Controls.Add(upcoming);
		Label label4 = GLabel("PLATAFORMAS", 7f, GFog, bold: true);
		label4.Width = 185;
		label4.Height = 27;
		label4.Padding = new Padding(9, 8, 0, 0);
		nav.Controls.Add(label4);
		array = sourceNames;
		foreach (string text2 in array)
		{
			string platform = text2;
			int num3 = Array.IndexOf(sourceNames, platform);
			RailItem b2 = new RailItem(platform, (new string[9] { "S", "G", "X", "E", "EA", "U", "PS", "E", "L" })[num3], games.Count((Entry x) => x.id != "tp-jarf" && Source(x) == platform), (new Color[9]
			{
				Color.FromArgb(153, 195, 247),
				GAccent,
				GGreen,
				GFog,
				GGold,
				GFog,
				GAccent,
				GGold,
				GFog
			})[num3]);
			b2.BackColor = GSide;
			b2.AccessibleName = "Mostrar juegos de " + platform;
			buttons.Add(b2);
			nav.Controls.Add(b2);
			Action navigate = delegate
			{
				SavePersonalView();
				mode = 0;
				personalCollection = null;
				sourceFilter = platform;
				title.Text = platform;
				ChooseRail(b2);
				filter.SelectedIndex = 0;
				RestorePersonalView();
				render();
			};
			b2.Click += (_, __) => navigate();
			navigationActions.Add(b2, navigate);
		}
		if (!String.IsNullOrWhiteSpace(openingCollection))
			initialHome = "coleccion-" + openingCollection;
		else if (!String.IsNullOrWhiteSpace(openingEntry))
			initialHome = "todos";
		if (initialHome == "instalados")
		{
			mode = 1;
			title.Text = names[1];
		}
		else if (initialHome == "recientes")
		{
			mode = recentMode;
			title.Text = names[recentMode];
		}
		else if (initialHome.StartsWith("coleccion-", StringComparison.Ordinal))
		{
			try
			{
				personalCollection = ReadCollections(LibraryUserState.Read(CollectionsPath))
					.FirstOrDefault(x => initialHome == "coleccion-" + x.Id);
				if (personalCollection != null)
				{
					title.Text = personalCollection.Name;
				}
			}
			catch (Exception error) { userStateError = error.Message; }
		}
		if (String.IsNullOrWhiteSpace(openingEntry)) RestorePersonalView();
		ChooseRail(personalCollection == null ? buttons[mode] : personal);
		Action changeFavorite = delegate
		{
			if (selected != null)
			{
				string id = GameGroupId(selected);
				try
				{
					if (test)
					{
						if (!favorites.Add(id)) favorites.Remove(id);
					}
					else favorites = LibraryUserState.ToggleFavorite(path, id, canonical);
				}
				catch (IOException ex) { dNote.Text = "No se pudo guardar: " + ex.Message; return; }
				catch (UnauthorizedAccessException ex) { dNote.Text = "No se pudo guardar: " + ex.Message; return; }
				if (mode == 2 || personalCollection?.Favorites == true || advancedFilters.FavoritesOnly)
				{
					render();
				}
				else
				{
					select(selected);
				}
			}
		};
		star.Click += delegate
		{
			changeFavorite();
		};
		async Task PlaySelected(Entry requested = null)
		{
			Entry entry = requested ?? effective();
			if (test || entry == null || !launchesInProgress.Add(entry.id)) return;
			long launchRequest = ++lastLaunchRequest;
			string selectionAtLaunch = effective()?.id;
			updateDetails();
			string reported = null;
			try
			{
				await StartFromLibraryAsync(f, entry, status =>
				{
					reported = status;
					if (!f.IsDisposed && effective()?.id == entry.id) dNote.Text = status;
				}, () =>
				{
					if (!returnFocus || launchRequest != lastLaunchRequest) return;
					bool returned = returnWindow != null ? returnWindow(f) : TryReturnToArcade(f);
					if (!returned) return;
					if (!String.Equals(effective()?.id, selectionAtLaunch, StringComparison.OrdinalIgnoreCase)) return;
					Entry played = shelf.Entries.FirstOrDefault(x => GameGroupId(x) == GameGroupId(entry));
					if (played != null)
					{
						select(played);
						int playedEdition = Array.FindIndex(choices, option => option.id == entry.id);
						if (playedEdition >= 0)
						{
							choosingEdition = true;
							try { launchChoice.SelectedIndex = playedEdition; }
							finally { choosingEdition = false; }
							updateDetails();
						}
					}
				});
			}
			catch (Exception ex)
			{
				if (!f.IsDisposed && effective() == entry) dNote.Text = "No se pudo abrir: " + ex.Message;
			}
			finally
			{
				launchesInProgress.Remove(entry.id);
				if (!f.IsDisposed)
				{
					string state = EffectiveState(entry);
					string reason = Reason(entry);
					if (states.TryGetValue(entry.id, out string knownState) &&
						(knownState != state || local[entry.id] != reason))
					{
						states[entry.id] = state;
						local[entry.id] = reason;
						render();
						if (reported != null && effective() == entry) dNote.Text = reported;
					}
					bool stillSubmitting = effective() != null && launchesInProgress.Contains(effective().id);
					play.Enabled = effective() != null && !stillSubmitting;
					play.Text = stillSubmitting ? "Abriendo…" : ActionLabel(effective());
					play.AccessibleName = play.Text;
				}
			}
		}
		play.Click += async (_, __) => await PlaySelected();
		Action<List<Entry>> replaceLibrary = updated =>
		{
			int scroll = shelf.ScrollOffset;
			string previousFilter = filter.SelectedItem as string;
			string previousEdition = effective()?.id;
			var newLocal = updated.ToDictionary(x => x.id, Reason);
			var newStates = updated.ToDictionary(x => x.id, EffectiveState);
			ArcadeSearch newSearch = Index(updated);
			canonicalIds = updated.ToDictionary(x => x.id, GameGroupId, StringComparer.OrdinalIgnoreCase);
			editions = updated.GroupBy(GameGroupId).ToDictionary(group => group.Key, group => group.ToArray());
			local = newLocal;
			states = newStates;
			searchIndex = newSearch;
			games = updated;
			if (!test) playProgress = ReadPlayProgressIndex(games);
			RefreshManualCovers();
			fullSteam = new HashSet<string>(games.Where(x => Source(x) == "Steam" && !demo(x)).Select(x => x.title.Trim()),
				StringComparer.OrdinalIgnoreCase);
			favorites = new HashSet<string>(favorites.Select(canonical), StringComparer.OrdinalIgnoreCase);
			foreach (RailItem station in buttons.OfType<RailItem>().Where(item => item.Total >= 0))
			{
				station.Total = games.Count(x => x.id != "tp-jarf" && Source(x) == station.Text);
				station.Invalidate();
			}
			reloading = true;
			try
			{
				filter.Items.Clear();
				filter.Items.Add("Todas las plataformas");
				filter.Items.AddRange(games.Select(x => x.system).Where(x => !String.IsNullOrWhiteSpace(x))
					.Distinct().OrderBy(x => x).ToArray());
				filter.SelectedIndex = Math.Max(0, filter.Items.IndexOf(previousFilter ?? ""));
				choices = Array.Empty<Entry>();
				render();
				int variant = Array.FindIndex(choices, entry => entry.id == previousEdition);
				if (variant >= 0)
				{
					choosingEdition = true;
					try { launchChoice.SelectedIndex = variant; }
					finally { choosingEdition = false; }
					updateDetails();
				}
				shelf.RestoreScrollOffset(scroll);
			}
			finally { reloading = false; }
		};
		Action reloadLibrary = () =>
		{
			try { replaceLibrary(ReadLibrary()); }
			catch (Exception error) { dNote.Text = "No se pudo recargar la biblioteca. " + error.Message; }
		};
		var portableMonitor = test || IsArcadeDemo ? null : PortableLibraryMonitor(reloadLibrary, f);
		var libraryMonitor = test || IsArcadeDemo ? null : LibraryChangeMonitor(() => games, reloadLibrary);
		GamepadNavigation gamepad = null;
		void OpenAdvanced(ArcadeSettingsPage page = ArcadeSettingsPage.Detection)
		{
			if (test) return;
			Entry requested = null;
			ShowLibraryMaintenance(f, games, entry => requested = entry, page,
                owner => ShowGamepadSettings(owner, gamepad),
                owner => { if (ShowArcadeAccessibilitySettings(owner, keyboard)) refreshKeyboardHints(); });
			reloadLibrary();
			if (requested != null)
			{
				navigationActions[buttons[0]]();
				filter.SelectedIndex = 0;
				advancedFilters = new LibraryFilters { ShowHidden = requested.hidden };
				moreFilters.Text = "Filtros";
				input.Clear();
				render();
				Entry listed = shelf.Entries.FirstOrDefault(entry => GameGroupId(entry) == GameGroupId(requested));
				if (listed != null)
				{
					shelf.Reveal(listed);
					int choice = Array.FindIndex(choices, entry => entry.id == requested.id);
					if (choice >= 0)
					{
						choosingEdition = true;
						try { launchChoice.SelectedIndex = choice; }
						finally { choosingEdition = false; }
						updateDetails();
					}
				}
			}
		}
        Action openPlatforms = () => OpenAdvanced();
        Action openFilters = () =>
		{
			advancedFilters = PickLibraryFilters(f, games, advancedFilters);
			moreFilters.Text = advancedFilters.Count > 0 ? "Filtros (" + advancedFilters.Count + ")" : "Filtros";
			render();
		};
		moreFilters.Click += (_, __) => openFilters();
		navigationActions.Add(moreFilters, openFilters);
		button2.Click += (_, __) => openPlatforms();
		navigationActions.Add(button2, openPlatforms);
		Action openWelcome = () =>
		{
			try { ShowArcadeWelcome(f, games, openPlatforms, entry => shelf.Reveal(entry)); }
			catch (Exception error) { dNote.Text = error.Message; }
		};
		void ShowSettingsWorkspace(bool advancedPage)
        {
            CloseSettingsWorkspace();
            libraryWorkspace.Visible = false;
            var page = new Panel
            {
                Name = "ArcadeSettingsWorkspace", AccessibleName = "Configuraci\u00f3n",
                Dock = DockStyle.Fill, AutoScroll = true, BackColor = GBack
            };
            settingsWorkspace = page;
            var content = new Panel { Name = "ArcadeSettingsContent", BackColor = GBack, Margin = Padding.Empty };
            page.Controls.Add(content);
            workspace.Controls.Add(page);
            page.BringToFront();

            var back = GButton("Volver a la biblioteca", icon: "back");
            back.Name = "BackToLibrary";
            back.Click += (_, _) => { CloseSettingsWorkspace(); button.Focus(); };
            var kicker = GLabel(advancedPage ? "RUFFY ARCADE   /   AJUSTES AVANZADOS" : "RUFFY ARCADE   /   PREFERENCIAS", 9f, GAccent, bold: true);
            var heading = GLabel(advancedPage ? "Configuraci\u00f3n avanzada" : "Configuraci\u00f3n", 23f, GInk, bold: true);
            var lead = GLabel(advancedPage
                ? "Entra en la secci\u00f3n que necesitas. Abrirla no aplica cambios."
                : "Decide c\u00f3mo se comporta Arcade en el d\u00eda a d\u00eda.", 10f, GFog);
            var switchLevel = GButton(advancedPage ? "Volver a lo esencial" : "Ver ajustes avanzados", icon: "settings");
            switchLevel.Name = "SwitchSettingsLevel";
            switchLevel.Click += (_, _) => ShowSettingsWorkspace(!advancedPage);
            content.Controls.AddRange(new Control[] { back, kicker, heading, lead, switchLevel });
            var blocks = new List<(Panel Card, Label Heading, Label Description, Control Input, int Height)>();
            void AddBlock(string caption, string description, Control input, int height = 112)
            {
                var card = new Panel { BackColor = GPanel, AccessibleName = caption };
                var section = GLabel(caption, 12f, GInk, bold: true);
                var explainer = GLabel(description, 9.5f, GFog);
                card.Controls.AddRange(new[] { section, explainer, input });
                content.Controls.Add(card);
                blocks.Add((card, section, explainer, input, height));
            }
            Button save = null, cancel = null;
            Label status = null;
            if (!advancedPage)
            {
                var homes = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("todos", "Todos los juegos"),
                    new KeyValuePair<string, string>("instalados", "Instalados"),
                    new KeyValuePair<string, string>("recientes", "Recientes")
                };
                homes.AddRange(ReadCollections(LibraryUserState.Read(CollectionsPath))
                    .Select(x => new KeyValuePair<string, string>("coleccion-" + x.Id, x.Name)));
                var startup = new LibraryComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Vista de inicio",
                    ForeColor = GInk, BackColor = GPanel
                };
                StyleLibrarySelector(startup);
                startup.Items.AddRange(homes.Select(x => x.Value).ToArray());
                startup.SelectedIndex = Math.Max(0, homes.FindIndex(x => x.Key == initialHome));
                var listByDefault = new LibraryComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Aspecto de la biblioteca",
                    ForeColor = GInk, BackColor = GPanel
                };
                StyleLibrarySelector(listByDefault);
                listByDefault.Items.AddRange(new[] { "Portadas", "Lista" });
                listByDefault.SelectedIndex = defaultCompact ? 1 : 0;
                var after = new CheckBox
                {
                    Text = "Volver al cerrar el juego", AutoSize = false,
                    ForeColor = GInk, BackColor = GPanel, Checked = returnFocus
                };
                AddBlock("Al abrir", "Elige la vista de inicio; tus colecciones tambi\u00e9n aparecen aqu\u00ed.", startup);
                AddBlock("C\u00f3mo ves la biblioteca", "Portadas para explorar; lista para ver m\u00e1s t\u00edtulos de un vistazo.", listByDefault);
                AddBlock("Al terminar de jugar", "Arcade puede recuperar el foco si ha detectado el cierre.", after);
                save = GButton("Guardar cambios", primary: true);
                save.Name = "SaveArcadeSettings";
                cancel = GButton("Cancelar");
                cancel.Click += (_, _) => { CloseSettingsWorkspace(); button.Focus(); };
                status = GLabel("No hay cambios pendientes.", 9.5f, GFog);
                void MarkChanges()
                {
                    bool dirty = homes[startup.SelectedIndex].Key != initialHome ||
                        (listByDefault.SelectedIndex == 1) != defaultCompact || after.Checked != returnFocus;
                    status.Text = dirty ? "Cambios sin guardar." : "No hay cambios pendientes.";
                    save.Enabled = dirty;
                }
                startup.SelectedIndexChanged += (_, _) => MarkChanges();
                listByDefault.SelectedIndexChanged += (_, _) => MarkChanges();
                after.CheckedChanged += (_, _) => MarkChanges();
                save.Click += (_, _) =>
                {
                    try
                    {
                        string home = homes[startup.SelectedIndex].Key;
                        bool compact = listByDefault.SelectedIndex == 1;
                        SaveLibraryPreferences(prefPath, home, compact, after.Checked);
                        initialHome = home;
                        returnFocus = after.Checked;
                        defaultCompact = compact;
                        if (personalCollection == null)
                        {
                            compactHome = compact;
                            shelf.Compact = compactHome || compactByWindow;
                            density.Text = shelf.Compact ? "Portadas" : "Lista";
                            density.IconKey = shelf.Compact ? "grid" : "list";
                            SavePersonalView();
                            render();
                        }
                        MarkChanges();
                        status.Text = "Preferencias guardadas.";
                    }
                    catch (Exception error) { status.Text = "No se pudo guardar: " + error.Message; }
                };
                content.Controls.AddRange(new Control[] { status, save, cancel });
                MarkChanges();
            }
            else
            {
                void AddArea(string titleText, string description, string labelText, string iconKey, Action run)
                {
                    var action = GButton(labelText, icon: iconKey);
                    action.Click += (_, _) => run();
                    AddBlock(titleText, description, action);
                }
                AddArea("Detecci\u00f3n", "Busca instalaciones y revisa sus cambios antes de incorporarlas.",
                    "Abrir detecci\u00f3n", "search", () => OpenAdvanced(ArcadeSettingsPage.Detection));
                AddArea("Bibliotecas y cuentas", "Rutas locales, bibliotecas port\u00e1tiles, Steam y sincronizaci\u00f3n de Galaxy.",
                    "Abrir bibliotecas", "library", () => OpenAdvanced(ArcadeSettingsPage.Libraries));
                AddArea("Cat\u00e1logo y ediciones", "Metadatos por lotes, duplicados, relaciones y miniaturas.",
                    "Abrir cat\u00e1logo", "collections", () => OpenAdvanced(ArcadeSettingsPage.Catalog));
                AddArea("Mando y accesibilidad", "Atajos, alto contraste, movimiento reducido y controles.",
                    "Abrir controles", "sofa", () => OpenAdvanced(ArcadeSettingsPage.Controls));
                AddArea("Sistema y mantenimiento", "Historial, versiones, copias, herramientas y actualizaciones locales.",
                    "Abrir mantenimiento", "diagnostic", () => OpenAdvanced(ArcadeSettingsPage.System));
            }
            void FitWorkspaceSettings()
            {
                if (page.IsDisposed) return;
                int dpi = Dpi(f);
                int px(int value) => Px(value, dpi);
                int canvas = Math.Max(px(305), page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
                int width = Math.Min(px(840), canvas - px(36));
                bool tight = width < px(520);
                bool split = width >= px(620);
                int first = tight ? 238 : 171;
                int gap = split ? 10 : 13;
                int CardHeight(int normal) => split ? 82 : tight ? normal + 19 : normal;
                int bottom = first + blocks.Sum(block => CardHeight(block.Height) + gap) + (save == null ? 16 : 80);
                if (content.Size != new Size(width, px(bottom))) content.Size = new Size(width, px(bottom));
                int left = Math.Max(px(18), (canvas - width) / 2);
                content.Location = new Point(left + page.AutoScrollPosition.X, page.AutoScrollPosition.Y);
                var extent = new Size(canvas > page.ClientSize.Width ? canvas : 0, px(bottom + 10));
                if (page.AutoScrollMinSize != extent) page.AutoScrollMinSize = extent;
                back.SetBounds(0, px(14), px(211), px(35));
                kicker.SetBounds(0, px(61), width, px(20));
                heading.SetBounds(0, px(82), width, px(48));
                lead.SetBounds(0, px(133), width, px(tight ? 52 : 30));
                switchLevel.SetBounds(tight ? 0 : width - px(215), px(tight ? 192 : 14), px(215), px(35));
                int top = first;
                foreach (var (card, section, detail, input, height) in blocks)
                {
                    int cardHeight = CardHeight(height);
                    int textWidth = width - px(split ? 273 : 32);
                    card.SetBounds(0, px(top), width, px(cardHeight));
                    section.SetBounds(px(16), px(10), textWidth, px(25));
                    detail.SetBounds(px(16), px(37), textWidth, px(split || tight ? 39 : 28));
                    if (input is ComboBox combo && !SystemInformation.HighContrast) combo.ItemHeight = px(25);
                    input.SetBounds(split ? width - px(241) : px(16),
                        px(split ? 25 : tight ? 86 : 70), split ? px(225) : width - px(32), px(32));
                    top += cardHeight + gap;
                }
                if (save != null)
                {
                    status.SetBounds(0, px(top), width, px(25));
                    cancel.SetBounds(0, px(top + 31), px(112), px(36));
                    save.SetBounds(width - px(148), px(top + 31), px(148), px(36));
                }
            }
            page.SizeChanged += (_, _) => FitWorkspaceSettings();
            DpiChangedEventHandler fitOnDpi = (_, _) => FitWorkspaceSettings();
            f.DpiChanged += fitOnDpi;
            page.Disposed += (_, _) => f.DpiChanged -= fitOnDpi;
            FitWorkspaceSettings();
            back.Focus();
        }
        Action openSettings = () => ShowSettingsWorkspace(false);
        button.Click += (_, __) => openSettings();
		navigationActions.Add(button, openSettings);
		
		Timer searchDelay = new Timer { Interval = 145 };
		void ApplySearch()
		{
			searchDelay.Stop();
			render();
		}
		void ClearSearch()
		{
			searchDelay.Stop();
			if (input.TextLength == 0) render();
			else input.Clear();
			input.Focus();
		}
		void FocusSearch()
		{
			input.Focus();
			input.SelectAll();
		}
		void FocusResults()
		{
			ApplySearch();
			if (grouping == 0 || selected == null) shelf.FocusSelection();
			else grouped.FocusGame(selected);
		}
		clearSearch.Click += (_, _) => ClearSearch();
		input.KeyDown += (_, e) =>
		{
			if (e.Modifiers != Keys.None || (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Down)) return;
			FocusResults();
			e.SuppressKeyPress = true;
		};
		searchDelay.Tick += delegate { ApplySearch(); };
		input.TextChanged += delegate
		{
			searchDelay.Stop();
			clearSearch.Visible = input.TextLength > 0;
			if (reloading) return;
			if (test || input.TextLength == 0) render();
			else searchDelay.Start();
		};
		filter.SelectedIndexChanged += delegate
		{
			if (!reloading) render();
		};
		order.SelectedIndexChanged += delegate
		{
			if (!reloading) render();
		};
		ContextMenuStrip navigationMenu = ArcadeMenu(showsCheckmarks: true);
		var groupingMenu = ArcadeMenu(showsCheckmarks: true);
		foreach (string groupingLabel in new[] { "Galería", "Agrupar por plataforma", "Agrupar por saga", "Agrupar por estado" })
		{
			int group = groupingMenu.Items.Count;
			groupingMenu.Items.Add(groupingLabel).Click += (_, __) =>
			{
				grouping = group;
				SavePersonalView();
				render();
			};
		}
		var groupingChoices = groupingMenu.Items.OfType<ToolStripMenuItem>().ToArray();
		groupingMenu.Opening += (_, _) =>
		{
			for (int i = 0; i < groupingChoices.Length; i++)
				groupingChoices[i].Checked = grouping == i;
		};
		groupingShortcut.Click += (_, _) => groupingMenu.Show(groupingShortcut, new Point(0, groupingShortcut.Height));
		moreFilters.ContextMenuStrip = groupingMenu;
		var quickActions = ArcadeMenu();
		var revealAction = quickActions.Items.Add("Seleccionar ficha");
		revealAction.Click += (_, __) =>
		{
			if (grouping == 0) shelf.Reveal(selected);
			else grouped.FocusGame(selected);
		};
		var playAction = quickActions.Items.Add("Jugar edición preferida");
		playAction.Click += async (_, __) =>
		{
			if (choices.Length == 0) return;
			Entry preferred = PreferEdition(choices);
			launchChoice.SelectedIndex = Array.IndexOf(choices, preferred);
			await PlaySelected();
		};
		var favoriteAction = quickActions.Items.Add("Alternar favorito");
		favoriteAction.Click += (_, __) => changeFavorite();
		var suggestAction = quickActions.Items.Add("Sugerir un juego");
		suggestAction.Click += (_, __) =>
			ShowGameSuggestion(f, shelf.Entries, entry =>
			{
				if (grouping == 0) shelf.Reveal(entry);
				else grouped.FocusGame(entry);
			});
		var diagnosticAction = quickActions.Items.Add("Abrir diagnóstico");
		diagnosticAction.Click += (_, _) => diagnosis.PerformClick();
		quickActions.Items.Add("Ir a búsqueda").Click += (_, _) => FocusSearch();
		quickActions.Items.Add(new ToolStripSeparator());
		var resetConstraints = quickActions.Items.Add("Borrar búsqueda y filtros");
		resetConstraints.Click += (_, _) =>
		{
			reloading = true;
			try
			{
				input.Clear();
				filter.SelectedIndex = 0;
				advancedFilters = new LibraryFilters();
				moreFilters.Text = "Filtros";
			}
			finally { reloading = false; }
			ApplySearch();
			SavePersonalView();
		};
		var compare = quickActions.Items.Add("Comparar instalaciones");
		compare.Click += (_, __) =>
		{
			Entry preferred = ShowInstallationComparison(f, games, effective());
			if (preferred == null) return;
			render();
			int index = Array.FindIndex(choices, entry => entry.id == preferred.id);
			if (index >= 0) launchChoice.SelectedIndex = index;
		};
		quickActions.Opening += (_, e) =>
		{
			bool hasGame = effective() != null;
			revealAction.Enabled = playAction.Enabled = favoriteAction.Enabled = diagnosticAction.Enabled = compare.Enabled = hasGame;
			suggestAction.Enabled = shelf.Entries.Count != 0;
			resetConstraints.Enabled = input.TextLength > 0 || filter.SelectedIndex > 0 || advancedFilters.Count > 0;
		};
		actionsShortcut.Click += (_, _) => quickActions.Show(actionsShortcut, new Point(0, actionsShortcut.Height));
		shelf.ContextMenuStrip = quickActions;
		grouped.ContextMenuStrip = quickActions;
		bool sofaMode = false;
		Rectangle desktopBounds = f.Bounds;
		FormWindowState desktopState = FormWindowState.Normal;
		FormBorderStyle desktopBorder = f.FormBorderStyle;
		Size desktopMinimumSize = f.MinimumSize;
		var sofaFont = Typeface(13f, FontStyle.Bold);
		Font originalPlayFont = play.Font;
		Action fitWindow = null;
		Action toggleSofa = () =>
		{
			sofaMode = !sofaMode;
			if (sofaMode)
			{
				desktopState = f.WindowState;
				desktopBounds = desktopState == FormWindowState.Normal ? f.Bounds : f.RestoreBounds;
				desktopBorder = f.FormBorderStyle;
				desktopMinimumSize = f.MinimumSize;
				Rectangle display = sofaDisplayBounds?.Invoke(f) ?? Screen.FromControl(f).Bounds;
				f.WindowState = FormWindowState.Normal;
				f.MinimumSize = Size.Empty;
				f.FormBorderStyle = FormBorderStyle.None;
				f.Bounds = display;
			}
			else
			{
				f.WindowState = FormWindowState.Normal;
				f.FormBorderStyle = desktopBorder;
				f.MinimumSize = desktopMinimumSize;
				f.Bounds = desktopBounds;
				f.WindowState = desktopState;
			}
			sofaToggle.Text = sofaMode ? "Salir del modo sofá" : "Modo sofá";
			play.Font = sofaMode ? sofaFont : originalPlayFont;
			fitWindow?.Invoke();
			if (grouping == 0) shelf.Focus();
			else grouped.Focus();
		};
		sofaToggle.Click += (_, _) => toggleSofa();
		navigationActions.Add(sofaToggle, toggleSofa);
        void AddAppMenu(Button owner, params (string Title, Action Run)[] entries) =>
            AttachAppMenu(f, owner, owner == libraryButton || owner == viewButton ? CloseSettingsWorkspace : null, entries);
        AddAppMenu(libraryButton,
            ("Todos los juegos", () => navigationActions[buttons[0]]()),
            ("Instalados", () => navigationActions[buttons[1]]()),
            ("Favoritos", () => navigationActions[buttons[2]]()),
            ("Recientes", () => navigationActions[buttons[8]]()),
            ("Mis colecciones", openCollections), ("Pr\u00f3ximos juegos", openUpcoming),
            ("", null),
            ("Gestionar bibliotecas", () => OpenAdvanced(ArcadeSettingsPage.Libraries)),
            ("Actualizar vista de biblioteca", () => { if (!test) reloadLibrary(); }));
        AddAppMenu(viewButton,
            ("Buscar juego", FocusSearch), ("Filtros", openFilters),
            ("Agrupar biblioteca", () => groupingShortcut.PerformClick()),
            ("Cambiar entre portadas y lista", () => density.PerformClick()),
            ("Entrar o salir del modo sof\u00e1", toggleSofa));
        AddAppMenu(toolsButton,
            ("Configuraci\u00f3n avanzada", () => ShowSettingsWorkspace(true)),
            ("Detectar instalaciones", () => OpenAdvanced(ArcadeSettingsPage.Detection)),
            ("Cat\u00e1logo, ediciones y duplicados", () => OpenAdvanced(ArcadeSettingsPage.Catalog)),
            ("Mando, accesibilidad y atajos", () => OpenAdvanced(ArcadeSettingsPage.Controls)),
            ("Mantenimiento, copias e historial", () => OpenAdvanced(ArcadeSettingsPage.System)));
        AddAppMenu(helpButton,
            ("Primeros pasos", openWelcome),
            ("Estado y diagn\u00f3stico", () => ShowArcadeStatus(f, games.ToArray(), new[]
            {
                new KeyValuePair<string, Action>("Versi\u00f3n e integridad", () => ShowArcadeAbout(f)),
                new KeyValuePair<string, Action>("Historial de arranques", () => ShowSessionHistory(f, games))
            })),
            ("Preparar informe de incidencia", () => ShowArcadeIncident(f)),
            ("Acerca de RuFFy Arcade", () => ShowArcadeAbout(f)));
        AddAppMenu(updateButton,
            ("Revisar e instalar un paquete local", () => { if (!test) ShowArcadeUpdate(f); }),
            ("Ver versi\u00f3n instalada", () => ShowArcadeAbout(f)));
		foreach (Button navigation in buttons.Concat(new[] { moreFilters, sofaToggle, button2, button }))
		{
			var shortcut = (ToolStripMenuItem)navigationMenu.Items.Add(navigation.Text);
			shortcut.Click += (_, __) => navigationActions[navigation]();
			navigation.TextChanged += (_, __) => shortcut.Text = navigation.Text;
			navigationMenu.Opening += (_, _) => shortcut.Checked = navigation is RailItem item && item.Chosen;
		}
		var navigationShortcut = GButton("☰", icon: "menu", iconOnly: true);
		navigationShortcut.AccessibleName = "Colecciones, plataformas y configuración";
		navigationShortcut.Visible = false;
		navigationShortcut.Click += (_, __) => navigationMenu.Show(navigationShortcut, new Point(navigationShortcut.Width, 0));
		rail.Controls.Add(navigationShortcut);
		var narrowSofaExit = GButton("↩", icon: "back", iconOnly: true);
		narrowSofaExit.AccessibleName = "Salir del modo sofá";
		narrowSofaExit.Visible = false;
		narrowSofaExit.Click += (_, _) => toggleSofa();
		rail.Controls.Add(narrowSofaExit);
		Font normalTitleFont = title.Font;
		Font narrowTitleFont = Typeface(15f, FontStyle.Bold);
		fitWindow = delegate
		{
			int dpi = Dpi(f);
			shelf.SetLayoutDpi(dpi);
			Func<int, int> px = units => Px(units, dpi);
			bool narrow = f.ClientSize.Width < px(760);
			compactByWindow = f.ClientSize.Height < px(395);
			tableLayoutPanel2.SuspendLayout();
			tableLayoutPanel6.SuspendLayout();
			try
			{
				narrowLayout = narrow;
				libraryWorkspace.ColumnStyles[0].Width = px(narrow ? 47 : 219);
                versionBadge.Width = px(81);
                appToolbar.Padding = new Padding(px(8), px(6), px(8), 0);
                foreach (InterfaceButton action in appActions)
                {
                    int labelWidth = TextRenderer.MeasureText(action.Text, action.Font, Size.Empty,
                        TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                    int width = Math.Max(px(52), labelWidth + px(String.IsNullOrEmpty(action.IconKey) ? 27 : 52));
                    action.Size = new Size(width, px(34));
                    action.Margin = new Padding(0, 0, px(4), 0);
                }
                int barNeed = versionBadge.Width + appToolbar.Padding.Horizontal +
                    appActions.Sum(action => action.Width + action.Margin.Horizontal);
                tableLayoutPanel2.RowStyles[0].Height = px(46) +
                    (f.ClientSize.Width < barNeed ? SystemInformation.HorizontalScrollBarHeight : 0);
				tableLayoutPanel4.Padding = narrow ? new Padding(px(7), px(6), px(7), px(5))
					: new Padding(px(24), px(16), px(24), px(12));
				tableLayoutPanel4.RowStyles[0].Height = px(narrow ? 33 : 66);
				tableLayoutPanel4.RowStyles[1].Height = px(narrow ? 53 : 48);
				tableLayoutPanel4.RowStyles[3].Height = px(narrow ? 87 : sofaMode ? 150 : 120);
				title.Font = narrow ? narrowTitleFont : normalTitleFont;
				foreach (Control control in new Control[] { label, value, label2, value2, nav, panel3 })
					control.Visible = !narrow;
				navigationShortcut.Visible = narrow;
				navigationShortcut.SetBounds(px(3), px(5), px(41), px(34));
				ConfigureNarrowSofaExit(narrowSofaExit, narrow, sofaMode, dpi);
				int toolbarHeight = px(narrow ? 27 : 36);
				if (!SystemInformation.HighContrast)
				{
					filter.ItemHeight = order.ItemHeight = px(narrow ? 19 : 29);
					launchChoice.ItemHeight = px(narrow ? 16 : 20);
				}
				searchBox.Height = toolbarHeight;
				density.Height = toolbarHeight;
				count.Height = px(narrow ? 23 : 36);
				groupingShortcut.Size = new Size(px(narrow ? 32 : 119), px(narrow ? 27 : 36));
				actionsShortcut.Size = new Size(px(narrow ? 32 : 119), px(narrow ? 27 : 36));
				star.IconOnly = narrow;
				diagnosis.IconOnly = narrow;
				groupingShortcut.IconOnly = narrow;
				actionsShortcut.IconOnly = narrow;
				groupingShortcut.Margin = actionsShortcut.Margin = new Padding(px(4), px(2), 0, 0);
				tableLayoutPanel8.ColumnStyles[1].Width = px(narrow ? 74 : 123);
				tableLayoutPanel8.ColumnStyles[2].Width = px(narrow ? 130 : 170);
				tableLayoutPanel8.RowStyles[0].Height = px(narrow ? 23 : sofaMode ? 36 : 28);
				tableLayoutPanel8.RowStyles[1].Height = px(narrow ? 20 : sofaMode ? 36 : 27);
				tableLayoutPanel6.RowCount = narrow ? 2 : 1;
				if (tableLayoutPanel6.RowStyles.Count == 1)
					tableLayoutPanel6.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
				tableLayoutPanel6.RowStyles[0].Height = narrow ? 50 : 100;
				tableLayoutPanel6.RowStyles[1].Height = narrow ? 50 : 0;
				for (int col = 0; col < 5; col++)
				{
					ColumnStyle style = tableLayoutPanel6.ColumnStyles[col];
					style.SizeType = narrow && col < 4 || col == 0 ? SizeType.Percent : SizeType.Absolute;
					style.Width = col == 0 ? (narrow ? 25 : 100) : narrow && col < 4 ? 25
						: px(narrow ? 84 : new[] { 0, 193, 139, 78, 114 }[col]);
				}
				tableLayoutPanel6.SetColumnSpan(searchBox, narrow ? 4 : 1);
				tableLayoutPanel6.SetCellPosition(filter, new TableLayoutPanelCellPosition(narrow ? 0 : 1, narrow ? 1 : 0));
				tableLayoutPanel6.SetColumnSpan(filter, narrow ? 2 : 1);
				tableLayoutPanel6.SetCellPosition(order, new TableLayoutPanelCellPosition(2, narrow ? 1 : 0));
				tableLayoutPanel6.SetColumnSpan(order, narrow ? 2 : 1);
				tableLayoutPanel6.SetCellPosition(count, new TableLayoutPanelCellPosition(narrow ? 4 : 3, narrow ? 1 : 0));
				filter.Margin = narrow ? new Padding(0, 0, px(3), 0) : new Padding(px(10), 0, 0, 0);
				density.Margin = narrow ? Padding.Empty : new Padding(px(3), 0, 0, 0);
				density.Enabled = !compactByWindow;
			}
			finally
			{
				tableLayoutPanel6.ResumeLayout();
				tableLayoutPanel2.ResumeLayout();
			}
			bool compact = compactHome || compactByWindow;
			if (shelf.Compact != compact)
			{
				shelf.Compact = compact;
				density.Text = compact ? "Portadas" : "Lista";
				density.IconKey = compact ? "grid" : "list";
				render();
			}
		};
		bool restoredPlacement = !test && RestoreWindowPlacement(f);
		var displayMonitor = test ? null : WatchWindowDisplays(f, displays =>
		{
			Size minimum = new Size(Px(750, Dpi(f)), Px(470, Dpi(f)));
			if (sofaMode)
			{
				desktopBounds = BoundsAfterDisplayChange(desktopBounds, displays, minimum);
				desktopMinimumSize = new Size(Math.Min(minimum.Width, desktopBounds.Width), Math.Min(minimum.Height, desktopBounds.Height));
				f.Bounds = DisplayForWindow(f.Bounds, displays).Bounds;
				return;
			}
			Rectangle bounds = BoundsAfterDisplayChange(f.Bounds, displays, minimum);
			f.MinimumSize = new Size(Math.Min(minimum.Width, bounds.Width), Math.Min(minimum.Height, bounds.Height));
			f.Bounds = bounds;
		});
		f.Shown += delegate
		{
			Rectangle work = Screen.FromControl(f).WorkingArea;
			Rectangle bounds = f.Bounds;
			f.MinimumSize = new Size(Math.Min(Px(750, Dpi(f)), work.Width), Math.Min(Px(470, Dpi(f)), work.Height));
			if (restoredPlacement && f.WindowState == FormWindowState.Normal)
				f.Bounds = VisibleWindowBounds(bounds, work, f.MinimumSize);
			if (!restoredPlacement && (Dpi(f) >= 144 || f.Width > work.Width || f.Height > work.Height))
			{
				f.WindowState = FormWindowState.Maximized;
			}
			if (!test && games.Count == 0 && !File.Exists(WelcomePath))
				f.BeginInvoke(openWelcome);
			fitWindow();
			FitRailItems();
			render();
		};
		f.ClientSizeChanged += (_, __) =>
		{
			int dpi = Dpi(f);
			if (f.IsHandleCreated && (narrowLayout != (f.ClientSize.Width < Px(760, dpi))
				|| compactByWindow != (f.ClientSize.Height < Px(395, dpi)))) fitWindow();
		};
		gamepad = test ? null : new GamepadNavigation(f,
			(dx, dy) =>
			{
				if (SettingsOpen()) return;
                if (grouping == 0) shelf.MoveSelection(dx, dy);
				else grouped.MoveSelection(dx, dy);
			},
			() =>
			{
				if (SettingsOpen()) return;
                if (grouping == 0 || grouped.HasSelectedGame) PlayWithGamepad();
				else grouped.ActivateGamepadSelection();
			},
			() =>
			{
				if (SettingsOpen()) return;
                if (grouping == 0 || grouped.HasSelectedGame) changeFavorite();
			},
			() => { if (!SettingsOpen()) navigationActions[buttons[(Array.IndexOf(names, title.Text) + 1) % names.Length]](); },
			() => { if (!SettingsOpen()) navigationActions[buttons[(Math.Max(0, Array.IndexOf(names, title.Text)) + names.Length - 1) % names.Length]](); },
			ReadGamepadSettings());
		var libraryKeys = new Dictionary<ArcadeKeyAction, Action>
		{
			[ArcadeKeyAction.Search] = FocusSearch,
			[ArcadeKeyAction.Favorite] = changeFavorite,
			[ArcadeKeyAction.View] = () => density.PerformClick(),
			[ArcadeKeyAction.Play] = () => play.PerformClick(),
			[ArcadeKeyAction.Filters] = openFilters,
			[ArcadeKeyAction.Actions] = () => quickActions.Show(input, new Point(0, input.Height)),
			[ArcadeKeyAction.Group] = () => groupingMenu.Show(input, new Point(0, input.Height)),
			[ArcadeKeyAction.Sofa] = toggleSofa
		};
        keyboard.Bind(f, libraryKeys.ToDictionary(item => item.Key, item => (Action)(() => { if (!SettingsOpen()) item.Value(); })));
		f.KeyDown += (_, e) =>
		{
			if (e.Modifiers != Keys.None || e.KeyCode != Keys.Escape) return;
			if (SettingsOpen()) { CloseSettingsWorkspace(); button.Focus(); }			else if (input.Focused && input.TextLength > 0) ClearSearch();
			else if (sofaMode) toggleSofa();
			else return;
			e.SuppressKeyPress = true;
		};
		ToolTip hint = new ToolTip { UseAnimation = !ReduceArcadeMotion, UseFading = !ReduceArcadeMotion };
		refreshKeyboardHints = () =>
		{
			hint.SetToolTip(input, "Buscar (" + keyboard.Describe(ArcadeKeyAction.Search) + ") · Acciones (" +
				keyboard.Describe(ArcadeKeyAction.Actions) + ") · Agrupar (" + keyboard.Describe(ArcadeKeyAction.Group) + ")");
			hint.SetToolTip(star, "Favorito (" + keyboard.Describe(ArcadeKeyAction.Favorite) + ")");
			hint.SetToolTip(play, "Acción de juego (" + keyboard.Describe(ArcadeKeyAction.Play) + ")");
			hint.SetToolTip(density, "Cambiar la vista (" + keyboard.Describe(ArcadeKeyAction.View) + ")");
			hint.SetToolTip(sofaToggle, "Modo sofá (" + keyboard.Describe(ArcadeKeyAction.Sofa) + ")");
			hint.SetToolTip(shelf, "Flechas para moverte · Inicio y Fin para saltar · Intro o A para jugar");
			hint.SetToolTip(clearSearch, "Borrar la búsqueda (Esc)");
			hint.SetToolTip(groupingShortcut, "Agrupar (" + keyboard.Describe(ArcadeKeyAction.Group) + ")");
			hint.SetToolTip(actionsShortcut, "Acciones (" + keyboard.Describe(ArcadeKeyAction.Actions) + ")");
			hint.SetToolTip(diagnosis, "Ver disponibilidad y reparar rutas");
		};
		refreshKeyboardHints();
		f.Disposed += delegate
		{
			hint.Dispose();
			detailHints.Dispose();
			searchDelay.Dispose();
			gamepad?.Dispose();
			portableMonitor?.Dispose();
			libraryMonitor?.Dispose();
			displayMonitor?.Dispose();
			navigationMenu.Dispose();
			groupingMenu.Dispose();
			quickActions.Dispose();
			sofaFont.Dispose();
			narrowTitleFont.Dispose();
		};
		f.FormClosing += (_, _) =>
		{
			SavePersonalView();
			if (test) return;
			try
			{
				Rectangle normal = sofaMode ? desktopBounds : f.WindowState == FormWindowState.Normal ? f.Bounds : f.RestoreBounds;
				SaveWindowPlacement(normal, sofaMode ? desktopState : f.WindowState);
			}
			catch (Exception error) { dNote.Text = error.Message; }
		};
		f.AutoScaleDimensions = new SizeF(96f, 96f);
		f.AutoScaleMode = AutoScaleMode.Dpi;
		f.PerformAutoScale();
		_ = f.Handle;
		f.PerformLayout();
		fitWindow();
		FitRailItems();
		render();
		if (ArcadePerformanceEnabled)
		{
			MeasureArcadeViewAndFilter(f, shelf, input);
			return f;
		}
		if ((!test || demoCapture) && !String.IsNullOrWhiteSpace(openingEntry))
		{
			Entry requested = games.FirstOrDefault(entry => String.Equals(entry.id, openingEntry, StringComparison.OrdinalIgnoreCase));
			Entry found = requested == null ? null : shelf.Entries.FirstOrDefault(x => GameGroupId(x) == GameGroupId(requested));
			if (found == null) dNote.Text = "El juego del acceso directo no está en la vista actual.";
			else
			{
				shelf.Reveal(found);
				int edition = Array.FindIndex(choices, entry => entry.id == requested.id);
				if (edition >= 0)
				{
					choosingEdition = true;
					try { launchChoice.SelectedIndex = edition; }
					finally { choosingEdition = false; }
					updateDetails();
				}
			}
		}
		bool runCheck = Environment.GetCommandLineArgs().Contains("--check");
		bool runPreview = Environment.GetCommandLineArgs().Contains("--render-real-preview");
		if (runCheck || runPreview)
		{
			var checkContext = new GalaxyCheckContext
			{
				Form = f,
				Shelf = shelf,
				Input = input,
				Play = play,
				Filter = filter,
				Order = order,
				MainPanel = tableLayoutPanel2,
				ContentPanel = tableLayoutPanel4,
				FooterPanel = tableLayoutPanel8,
				GetGames = () => games,
				States = states,
				SourceNames = sourceNames,
				SetMode = value => mode = value,
				SetSourceFilter = value => sourceFilter = value,
				GetSelected = () => selected,
				Render = render,
				SelectEntry = select,
				ChangeFavorite = changeFavorite,
				IsDemo = demo,
				IsPairedDemo = pairedDemo,
				ReplaceLibrary = replaceLibrary
			};
			if (runCheck && !RunGalaxyShellCheck(checkContext))
				return f;
			if (runPreview)
				RunGalaxyRenderPreview(checkContext);
		}
		return f;
	}

	private static string Searchable(string value)
	{
		string clean = new string(value.Normalize(NormalizationForm.FormD)
			.Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch)
				!= System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
		return Regex.Replace(clean.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();
	}


	private static string LibraryHomePreference(string text)
	{
		if (text.Trim() == "instalados") return "instalados";
		string line = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
			.FirstOrDefault(x => x.StartsWith("inicio=", StringComparison.Ordinal));
		return line?.Substring("inicio=".Length) ?? "todos";
	}

	private static void SaveLibraryPreferences(string path, string initialHome, bool? compact, bool? returnFocus = null)
	{
		LibraryUserState.Update(path, current =>
		{
			string home = initialHome ?? LibraryHomePreference(current);
			bool list = compact ?? current.Contains("vista=lista");
			bool returnAfterPlay = returnFocus ?? current.Contains("volverAlCerrar=si");
			return "inicio=" + home + Environment.NewLine
				+ "vista=" + (list ? "lista" : "portadas") + Environment.NewLine
				+ "volverAlCerrar=" + (returnAfterPlay ? "si" : "no") + Environment.NewLine;
		});
	}

}
