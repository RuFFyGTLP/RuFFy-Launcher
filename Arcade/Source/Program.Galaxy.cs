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
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal partial class Program
{
	private static Form Galaxy(List<Entry> games)
	{
		bool test = Environment.GetCommandLineArgs().Any((string z) => z == "--check" || z == "--render-preview" || z == "--render-real-preview");
		Dictionary<string, string> local = games.ToDictionary((Entry x) => x.id, (Entry x) => Reason(x));
		Dictionary<string, string> canonicalIds = games.ToDictionary(x => x.id, GameGroupId, StringComparer.OrdinalIgnoreCase);
		Func<string, string> canonical = id => canonicalIds.TryGetValue(id, out string groupId) ? groupId : id;
		Dictionary<string, Entry[]> editions = games.GroupBy(GameGroupId)
			.ToDictionary(group => group.Key, group => group.ToArray());
		Dictionary<string, string> states = games.ToDictionary(x => x.id, EffectiveState);
		Dictionary<string, string> searchable = games.ToDictionary(x => x.id, x =>
			Searchable(x.title + " " + x.system + " " + x.engine + " " + Source(x)));
		HashSet<string> covers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string folder in new[] { "Portadas", "Portadas-Verticales" })
		{
			string images = Path.Combine(Home, folder);
			if (Directory.Exists(images))
				foreach (string image in Directory.EnumerateFiles(images))
					covers.Add(Path.GetFileNameWithoutExtension(image));
		}
		string path = Path.Combine(Home, "Favoritos.txt");
		string prefPath = Path.Combine(Home, "Preferencias.txt");
		bool installedHome = false;
		bool compactHome = false;
		HashSet<string> favorites = LibraryUserState.Favorites("", canonical);
		string userStateError = null;
		string[] array;
		if (!test)
		{
			try
			{
				string preferences = LibraryUserState.Read(prefPath).Trim();
				installedHome = preferences == "instalados" || preferences.Contains("inicio=instalados");
				compactHome = preferences.Contains("vista=lista");
				favorites = LibraryUserState.Favorites(LibraryUserState.Read(path), canonical);
			}
			catch (IOException ex) { userStateError = ex.Message; }
			catch (UnauthorizedAccessException ex) { userStateError = ex.Message; }
		}
		Form f = new Form
		{
			Text = "RuFFy Arcade | Bibliotecas conectadas",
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
		f.Disposed += (_, _) => arcadeIcon?.Dispose();
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel();
		tableLayoutPanel.Dock = DockStyle.Fill;
		tableLayoutPanel.ColumnCount = 2;
		tableLayoutPanel.RowCount = 1;
		tableLayoutPanel.BackColor = GBack;
		tableLayoutPanel.Margin = Padding.Empty;
		TableLayoutPanel tableLayoutPanel2 = tableLayoutPanel;
		tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 219f));
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		f.Controls.Add(tableLayoutPanel2);
		Panel rail = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = GSide,
			Margin = Padding.Empty
		};
		tableLayoutPanel2.Controls.Add(rail, 0, 0);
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
		FlowLayoutPanel nav = new FlowLayoutPanel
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
		Panel panel2 = new Panel();
		panel2.Dock = DockStyle.Bottom;
		panel2.Height = 78;
		panel2.BackColor = GSide;
		Panel panel3 = panel2;
		rail.Controls.Add(panel3);
		Button button = GButton("Configuración");
		button.Dock = DockStyle.Bottom;
		button.Height = 37;
		button.FlatAppearance.BorderSize = 0;
		button.BackColor = GSide;
		panel3.Controls.Add(button);
		Button button2 = GButton("Gestionar plataformas");
		button2.Dock = DockStyle.Top;
		button2.Height = 37;
		button2.FlatAppearance.BorderSize = 0;
		panel3.Controls.Add(button2);
		rail.SizeChanged += delegate
		{
			int dpi = Dpi(rail);
			nav.Height = Math.Max(Px(40, dpi), rail.ClientSize.Height - Px(162, dpi));
			nav.Width = Math.Max(0, rail.ClientSize.Width - Px(20, dpi));
			int width = Math.Max(0, nav.Width - Math.Max(SystemInformation.VerticalScrollBarWidth, Px(17, dpi)) - Px(4, dpi));
			foreach (Control child in nav.Controls) child.Width = width;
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
		tableLayoutPanel2.Controls.Add(tableLayoutPanel4, 1, 0);
		Label title = GLabel("Todos los juegos", 24f, GInk, bold: true);
		title.Dock = DockStyle.Fill;
		tableLayoutPanel4.Controls.Add(title, 0, 0);
		TableLayoutPanel tableLayoutPanel5 = new TableLayoutPanel();
		tableLayoutPanel5.Dock = DockStyle.Fill;
		tableLayoutPanel5.ColumnCount = 5;
		tableLayoutPanel5.RowCount = 1;
		tableLayoutPanel5.Margin = Padding.Empty;
		TableLayoutPanel tableLayoutPanel6 = tableLayoutPanel5;
		tableLayoutPanel6.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 167f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78f));
		tableLayoutPanel6.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84f));
		TextBox input = new TextBox
		{
			Dock = DockStyle.Fill,
			BackColor = GPanel,
			ForeColor = GInk,
			BorderStyle = BorderStyle.FixedSingle,
			Font = Typeface(11f, FontStyle.Regular),
			AccessibleName = "Buscar juego",
			Margin = Padding.Empty
		};
		ComboBox filter = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = GPanel,
			ForeColor = GInk,
			AccessibleName = "Filtrar por plataforma",
			Margin = new Padding(10, 0, 0, 0)
		};
		filter.Items.Add("Todas las plataformas");
		foreach (string item2 in from z in games.Select((Entry z) => z.system).Distinct()
			orderby z
			select z)
		{
			filter.Items.Add(item2);
		}
		filter.SelectedIndex = 0;
		ComboBox order = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = GPanel,
			ForeColor = GInk,
			AccessibleName = "Orden de juegos",
			Margin = new Padding(10, 0, 0, 0)
		};
		order.Items.AddRange(new object[3] { "Destacados", "Nombre A–Z", "Nombre Z–A" });
		order.SelectedIndex = 0;
		Label count = GLabel("", 9f, GFog);
		count.Dock = DockStyle.Fill;
		count.TextAlign = ContentAlignment.TopRight;
		tableLayoutPanel6.Controls.Add(input, 0, 0);
		tableLayoutPanel6.Controls.Add(filter, 1, 0);
		tableLayoutPanel6.Controls.Add(order, 2, 0);
		tableLayoutPanel6.Controls.Add(count, 3, 0);
		tableLayoutPanel4.Controls.Add(tableLayoutPanel6, 0, 1);
		Button density = GButton(compactHome ? "Portadas" : "Lista");
		density.Dock = DockStyle.Fill;
		density.AccessibleName = "Cambiar entre vista de lista y portadas";
		density.Margin = new Padding(3, 0, 0, 12);
		tableLayoutPanel6.Controls.Add(density, 4, 0);
		LibraryShelf shelf = new LibraryShelf { Dock = DockStyle.Fill, Margin = Padding.Empty, Compact = compactHome };
		tableLayoutPanel4.Controls.Add(shelf, 0, 2);
		TableLayoutPanel tableLayoutPanel7 = new TableLayoutPanel();
		tableLayoutPanel7.Dock = DockStyle.Fill;
		tableLayoutPanel7.BackColor = GPanel;
		tableLayoutPanel7.ColumnCount = 3;
		tableLayoutPanel7.RowCount = 3;
		tableLayoutPanel7.Padding = new Padding(15, 9, 13, 7);
		tableLayoutPanel7.Margin = new Padding(0, 8, 0, 0);
		TableLayoutPanel tableLayoutPanel8 = tableLayoutPanel7;
		tableLayoutPanel8.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tableLayoutPanel8.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 109f));
		tableLayoutPanel8.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145f));
		tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
		tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Absolute, 27f));
		tableLayoutPanel8.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		Label dTitle = GLabel("", 14f, GInk, bold: true);
		Label dSub = GLabel("", 9f, GFog);
		Label dNote = GLabel("", 8f, GFog);
		Button star = GButton("Favorito");
		Button play = GButton("Jugar", primary: true);
		play.AccessibleName = "Jugar al seleccionado";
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
		ComboBox launchChoice = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList,
			AccessibleName = "Perfil de Twilight Princess",
			Margin = new Padding(3, 2, 3, 2),
			Visible = false
		};
		tableLayoutPanel8.Controls.Add(launchChoice, 1, 2);
		Button profiles = GButton("Perfiles y partidas");
		profiles.Dock = DockStyle.Fill;
		profiles.Visible = false;
		tableLayoutPanel8.Controls.Add(profiles, 2, 2);
		Entry selected = null;
		bool choosingEdition = false;
		bool launchInProgress = false;
		Entry[] choices = Array.Empty<Entry>();
		int mode = 0;
		bool narrowLayout = false;
		bool compactByWindow = false;
		string sourceFilter = null;
		string[] query = Array.Empty<string>();
		List<Button> buttons = new List<Button>();
		Dictionary<Button, Action> navigationActions = new Dictionary<Button, Action>();
		Func<Entry> effective = () => launchChoice.SelectedIndex >= 0
			&& launchChoice.SelectedIndex < choices.Length ? choices[launchChoice.SelectedIndex] : selected;
		Action updateDetails = delegate
		{
			Entry entry = effective();
			dTitle.Text = ((selected?.id == "tp-dolphin") ? "Zelda: Twilight Princess" : selected?.title)
				?? "Ningún juego en esta vista";
			dSub.Text = entry != null
				? entry.system + "   ·   " + Source(entry) + "   ·   " + EffectiveState(entry)
				: "Cambia los filtros o marca un juego como favorito.";
			string reason = entry != null ? Reason(entry) : null;
			dNote.Text = !string.IsNullOrEmpty(reason) ? reason : entry?.note ?? userStateError ?? "";
			star.Enabled = selected != null;
			star.Text = selected != null && favorites.Contains(GameGroupId(selected)) ? "★ Favorito" : "☆ Favorito";
			play.Enabled = entry != null && !launchInProgress;
			play.Text = launchInProgress ? "Abriendo…" : LaunchButtonLabel(entry);
			play.AccessibleName = play.Text;
			profiles.Visible = entry != null && Emulator(entry);
			tableLayoutPanel8.SetColumnSpan(launchChoice, profiles.Visible ? 1 : 2);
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
		shelf.Selected += select;
		shelf.ActivateSelection += () => play.PerformClick();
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
		profiles.Click += (_, __) =>
		{
			if (!test && effective() != null) ShowSaveProfiles(f, effective());
		};
		Func<Entry, bool> view = x => (mode != 1 || local[x.id] == "" || x.id == "fortnite" || x.id == "absolum")
			&& (mode != 2 || favorites.Contains(GameGroupId(x))) && (mode != 3 || Emulator(x))
			&& (mode != 4 || (!Emulator(x) && !x.ownedOnly))
			&& (mode != 5 || (!x.ownedOnly && states[x.id] != "Ruta comprobada"))
			&& (mode != 6 || x.ownedOnly)
			&& (filter.SelectedIndex == 0 || x.system == (string)filter.SelectedItem)
			&& (sourceFilter == null || Source(x) == sourceFilter)
			&& query.All(token => searchable[x.id].IndexOf(token, StringComparison.Ordinal) >= 0);
		Func<Entry, string> demoBase = (Entry x) => Regex.Replace(x.title.Trim(), "(?:\\s*[-–—:]\\s*|\\s+)Demo$", "", RegexOptions.IgnoreCase).Trim();
		Func<Entry, bool> demo = (Entry x) => Source(x) == "Steam" && !string.Equals(demoBase(x), x.title.Trim(), StringComparison.OrdinalIgnoreCase);
		HashSet<string> fullSteam = new HashSet<string>(from x in games
			where Source(x) == "Steam" && !demo(x)
			select x.title.Trim(), StringComparer.OrdinalIgnoreCase);
		Func<Entry, bool> pairedDemo = (Entry x) => demo(x) && fullSteam.Contains(demoBase(x));
		Action render = delegate
		{
			query = Searchable(input.Text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			IEnumerable<Entry> source = games.Where(entry => mode == 7 ? demo(entry) : mode == 2 || !pairedDemo(entry))
				.Where(view).GroupBy(GameGroupId).Select(PreferEdition);
			IEnumerable<Entry> ordered = order.SelectedIndex == 1 ? source.OrderBy(SortTitle)
				: order.SelectedIndex == 2 ? source.OrderByDescending(SortTitle)
				: source.OrderBy(x => query.Length > 0 && !Searchable(x.title).StartsWith(string.Join(" ", query), StringComparison.Ordinal))
					.ThenBy(x => !covers.Contains(x.id)).ThenBy(x => x.ownedOnly)
					.ThenBy(x => x.id != "oot").ThenBy(SortTitle);
			List<Entry> list = ordered.ToList();
			shelf.ShowEntries(list, mode == 2 ? "Aún no tienes favoritos. Marca uno con la estrella."
				: "No hay juegos con estos filtros.", x => states[x.id], x => favorites.Contains(GameGroupId(x)), test);
			count.Text = list.Count + " juegos";
			Entry next = selected == null ? null : list.FirstOrDefault(x => GameGroupId(x) == GameGroupId(selected));
			select(next ?? list.FirstOrDefault());
		};
		density.Click += delegate
		{
			bool compact = !shelf.Compact;
			try
			{
				if (!test) SaveLibraryPreferences(prefPath, null, compact);
				shelf.Compact = compact;
				compactHome = compact;
				density.Text = compact ? "Portadas" : "Lista";
				render();
			}
			catch (IOException ex) { dNote.Text = ex.Message; }
			catch (UnauthorizedAccessException ex) { dNote.Text = ex.Message; }
		};
		string[] names = new string[8] { "Todos los juegos", "Instalados", "Favoritos", "Emulación", "PC y ports", "Por revisar", "No instalados", "Demos" };
		string[] sourceNames = new string[9] { "Steam", "GOG", "Xbox / Microsoft", "Epic Games", "EA app", "Ubisoft Connect", "PlayStation", "Emuladores", "Local y ports" };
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
			RailItem b = new RailItem(names[num2], (new string[8] { "▦", "↓", "☆", "◇", "▤", "!", "○", "▷" })[num2], -1, GAccent);
			b.BackColor = ((num2 == 0) ? GPanel : GSide);
			Action navigate = delegate
			{
				mode = n;
				sourceFilter = null;
				title.Text = names[n];
				foreach (Button item4 in buttons)
				{
					item4.BackColor = ((item4 == b) ? GPanel : GSide);
					item4.ForeColor = ((item4 == b) ? GAccent : GInk);
				}
				render();
			};
			b.Click += (_, __) => navigate();
			navigationActions.Add(b, navigate);
			buttons.Add(b);
			nav.Controls.Add(b);
		}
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
				mode = 0;
				sourceFilter = platform;
				title.Text = platform;
				foreach (Button item5 in buttons)
				{
					item5.BackColor = ((item5 == b2) ? GPanel : GSide);
					item5.ForeColor = ((item5 == b2) ? GAccent : GInk);
				}
				filter.SelectedIndex = 0;
				render();
			};
			b2.Click += (_, __) => navigate();
			navigationActions.Add(b2, navigate);
		}
		if (installedHome)
		{
			mode = 1;
			title.Text = names[1];
		}
		buttons[mode].BackColor = GPanel;
		buttons[mode].ForeColor = GAccent;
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
				if (mode == 2)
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
		play.Click += async (_, __) =>
		{
			Entry entry = effective();
			if (test || entry == null || launchInProgress) return;
			launchInProgress = true;
			updateDetails();
			string reported = null;
			try
			{
				await StartFromLibraryAsync(entry, status =>
				{
					reported = status;
					if (!f.IsDisposed && effective() == entry) dNote.Text = status;
				});
			}
			catch (Exception ex)
			{
				if (!f.IsDisposed && effective() == entry) dNote.Text = "No se pudo abrir: " + ex.Message;
			}
			finally
			{
				launchInProgress = false;
				if (!f.IsDisposed)
				{
					string state = EffectiveState(entry);
					string reason = Reason(entry);
					if (states[entry.id] != state || local[entry.id] != reason)
					{
						states[entry.id] = state;
						local[entry.id] = reason;
						render();
						if (reported != null && effective() == entry) dNote.Text = reported;
					}
					play.Enabled = effective() != null;
					play.Text = LaunchButtonLabel(effective());
					play.AccessibleName = play.Text;
				}
			}
		};
		Action openPlatforms = () =>
		{
			if (test) return;
			ShowLibraryMaintenance(f, games);
			canonicalIds = games.ToDictionary(x => x.id, GameGroupId, StringComparer.OrdinalIgnoreCase);
			editions = games.GroupBy(GameGroupId).ToDictionary(group => group.Key, group => group.ToArray());
			favorites = new HashSet<string>(favorites.Select(canonical), StringComparer.OrdinalIgnoreCase);
			choices = Array.Empty<Entry>();
			render();
		};
		button2.Click += (_, __) => openPlatforms();
		navigationActions.Add(button2, openPlatforms);
		Action openSettings = delegate
		{
			Form dialog = new Form
			{
				Text = "Configuración",
				ClientSize = new Size(424, 202),
				FormBorderStyle = FormBorderStyle.FixedDialog,
				MaximizeBox = false,
				MinimizeBox = false,
				StartPosition = FormStartPosition.CenterParent,
				BackColor = GSide,
				ForeColor = GInk
			};
			try
			{
				Label label5 = GLabel("Vista de la biblioteca", 15f, GInk, bold: true);
				label5.SetBounds(17, 12, 390, 36);
				dialog.Controls.Add(label5);
				Label info = GLabel("Filtra por plataforma o cambia el orden. No se modifica la configuración de los juegos.", 10f, GFog);
				info.SetBounds(18, 54, 383, 44);
				dialog.Controls.Add(info);
				CheckBox startup = new CheckBox
				{
					Text = "Abrir directamente en Instalados",
					Checked = installedHome,
					ForeColor = GInk,
					BackColor = GSide
				};
				startup.SetBounds(18, 100, 380, 30);
				dialog.Controls.Add(startup);
				Button button3 = GButton("Restablecer filtros");
				button3.SetBounds(18, 147, 184, 36);
				button3.Click += delegate
				{
					filter.SelectedIndex = 0;
					order.SelectedIndex = 0;
					input.Clear();
					mode = 0;
					sourceFilter = null;
					title.Text = names[0];
					foreach (Button item6 in buttons)
					{
						item6.BackColor = ((item6 == buttons[0]) ? GPanel : GSide);
						item6.ForeColor = ((item6 == buttons[0]) ? GAccent : GInk);
					}
					render();
					dialog.Close();
				};
				Button button4 = GButton("Guardar", primary: true);
				button4.SetBounds(268, 147, 131, 36);
				button4.Click += delegate
				{
					try
					{
						SaveLibraryPreferences(prefPath, startup.Checked, null);
						installedHome = startup.Checked;
						dialog.Close();
					}
					catch (Exception ex5)
					{
						info.Text = "No se pudo guardar: " + ex5.Message;
					}
				};
				dialog.AcceptButton = button4;
				dialog.Controls.AddRange(new Control[2] { button3, button4 });
				dialog.ShowDialog(f);
			}
			finally
			{
				if (dialog != null)
				{
					((IDisposable)dialog).Dispose();
				}
			}
		};
		button.Click += (_, __) => openSettings();
		navigationActions.Add(button, openSettings);
		Timer searchDelay = new Timer { Interval = 145 };
		searchDelay.Tick += delegate { searchDelay.Stop(); render(); };
		input.TextChanged += delegate
		{
			searchDelay.Stop();
			if (test) render();
			else searchDelay.Start();
		};
		filter.SelectedIndexChanged += delegate
		{
			render();
		};
		order.SelectedIndexChanged += delegate
		{
			render();
		};
		ContextMenuStrip navigationMenu = new ContextMenuStrip();
		foreach (Button navigation in buttons.Concat(new[] { button2, button }))
		{
			ToolStripItem shortcut = navigationMenu.Items.Add(navigation.Text);
			shortcut.Click += (_, __) => navigationActions[navigation]();
		}
		Button navigationShortcut = GButton("☰");
		navigationShortcut.AccessibleName = "Colecciones, plataformas y configuración";
		navigationShortcut.Visible = false;
		navigationShortcut.Click += (_, __) => navigationMenu.Show(navigationShortcut, new Point(navigationShortcut.Width, 0));
		rail.Controls.Add(navigationShortcut);
		Font normalTitleFont = title.Font;
		Font narrowTitleFont = Typeface(15f, FontStyle.Bold);
		Action fitWindow = delegate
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
				tableLayoutPanel2.ColumnStyles[0].Width = px(narrow ? 47 : 219);
				tableLayoutPanel4.Padding = narrow ? new Padding(px(7), px(6), px(7), px(5))
					: new Padding(px(24), px(16), px(24), px(12));
				tableLayoutPanel4.RowStyles[0].Height = px(narrow ? 33 : 66);
				tableLayoutPanel4.RowStyles[1].Height = px(narrow ? 53 : 48);
				tableLayoutPanel4.RowStyles[3].Height = px(narrow ? 84 : 116);
				title.Font = narrow ? narrowTitleFont : normalTitleFont;
				foreach (Control control in new Control[] { label, value, label2, value2, nav, panel3 })
					control.Visible = !narrow;
				navigationShortcut.Visible = narrow;
				navigationShortcut.SetBounds(px(3), px(5), px(41), px(34));
				tableLayoutPanel8.ColumnStyles[1].Width = px(narrow ? 74 : 109);
				tableLayoutPanel8.ColumnStyles[2].Width = px(narrow ? 102 : 145);
				tableLayoutPanel8.RowStyles[0].Height = px(narrow ? 23 : 28);
				tableLayoutPanel8.RowStyles[1].Height = px(narrow ? 20 : 27);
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
						: px(new[] { 0, 167, 118, 78, 84 }[col]);
				}
				tableLayoutPanel6.SetColumnSpan(input, narrow ? 4 : 1);
				tableLayoutPanel6.SetCellPosition(filter, new TableLayoutPanelCellPosition(narrow ? 0 : 1, narrow ? 1 : 0));
				tableLayoutPanel6.SetColumnSpan(filter, narrow ? 2 : 1);
				tableLayoutPanel6.SetCellPosition(order, new TableLayoutPanelCellPosition(2, narrow ? 1 : 0));
				tableLayoutPanel6.SetColumnSpan(order, narrow ? 2 : 1);
				tableLayoutPanel6.SetCellPosition(count, new TableLayoutPanelCellPosition(narrow ? 4 : 3, narrow ? 1 : 0));
				filter.Margin = narrow ? new Padding(0, 0, px(3), 0) : new Padding(px(10), 0, 0, 0);
				density.Margin = narrow ? Padding.Empty : new Padding(px(3), 0, 0, px(12));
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
				render();
			}
		};
		input.HandleCreated += delegate
		{
			CueBanner(input.Handle, 5377, new IntPtr(1), "Buscar juego o plataforma…");
		};
		if (input.IsHandleCreated)
		{
			CueBanner(input.Handle, 5377, new IntPtr(1), "Buscar juego o plataforma…");
		}
		f.Shown += delegate
		{
			Rectangle work = Screen.FromControl(f).WorkingArea;
			f.MinimumSize = new Size(Math.Min(Px(750, Dpi(f)), work.Width), Math.Min(Px(470, Dpi(f)), work.Height));
			if (Dpi(f) >= 144 || f.Width > work.Width || f.Height > work.Height)
			{
				f.WindowState = FormWindowState.Maximized;
			}
			fitWindow();
			render();
		};
		f.ClientSizeChanged += (_, __) =>
		{
			int dpi = Dpi(f);
			if (f.IsHandleCreated && (narrowLayout != (f.ClientSize.Width < Px(760, dpi))
				|| compactByWindow != (f.ClientSize.Height < Px(395, dpi)))) fitWindow();
		};
		GamepadNavigation gamepad = test ? null : new GamepadNavigation(f,
			(dx, dy) => shelf.MoveSelection(dx, dy), () => play.PerformClick(), changeFavorite,
			() => navigationActions[buttons[(Array.IndexOf(names, title.Text) + 1) % names.Length]](),
			() => navigationActions[buttons[(Math.Max(0, Array.IndexOf(names, title.Text)) + names.Length - 1) % names.Length]]());
		f.KeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.Control && e.KeyCode == Keys.F)
			{
				input.Focus();
				e.SuppressKeyPress = true;
			}
		};
		ToolTip hint = new ToolTip();
		hint.SetToolTip(input, "Buscar por nombre, plataforma o lanzador (Ctrl+F)");
		hint.SetToolTip(star, "Favorito · mando X");
		hint.SetToolTip(shelf, "Flechas para moverte · Intro o A para jugar · LB/RB para cambiar de colección");
		f.Disposed += delegate
		{
			hint.Dispose();
			searchDelay.Dispose();
			gamepad?.Dispose();
			navigationMenu.Dispose();
			narrowTitleFont.Dispose();
		};
		f.AutoScaleDimensions = new SizeF(96f, 96f);
		f.AutoScaleMode = AutoScaleMode.Dpi;
		f.PerformAutoScale();
		_ = f.Handle;
		f.PerformLayout();
		fitWindow();
		render();
		if (Environment.GetCommandLineArgs().Contains("--check"))
		{
			VerifySteamImport();
			if (shelf.Entries.Count != games.Where(x => !pairedDemo(x)).Select(GameGroupId).Distinct().Count())
			{
				throw new Exception("Biblioteca o portadas de prueba incompletas.");
			}
			input.Text = "__sin_coincidencias__";
			if (shelf.Entries.Count != 0 || play.Enabled)
			{
				throw new Exception("Búsqueda vacía incorrecta.");
			}
			input.Clear();
			mode = 2;
			render();
			if (shelf.Entries.Count != 0)
			{
				throw new Exception("Favoritos no empieza vacío en la prueba.");
			}
			mode = 0;
			render();
			select(games[0]);
			changeFavorite();
			mode = 2;
			render();
			if (shelf.Entries.Count != 1 || GameGroupId(shelf.Entries[0]) != GameGroupId(games[0]))
			{
				throw new Exception("Favoritos no filtra.");
			}
			changeFavorite();
			if (shelf.Entries.Count != 0)
			{
				throw new Exception("Favorito no eliminado.");
			}
			mode = 0;
			sourceFilter = "Steam";
			render();
			if (shelf.Entries.Count != games.Where(x => !pairedDemo(x) && Source(x) == "Steam").Select(GameGroupId).Distinct().Count())
			{
				throw new Exception("Plataformas laterales no filtran.");
			}
			sourceFilter = null;
			mode = 5;
			render();
			if (shelf.Entries.Count != games.Where(x => !x.ownedOnly && !pairedDemo(x) && states[x.id] != "Ruta comprobada").Select(GameGroupId).Distinct().Count())
			{
				throw new Exception("Por revisar no filtra.");
			}
			mode = 0;
			filter.SelectedIndex = 1;
			render();
			if (shelf.Entries.Count != games.Where(x => !pairedDemo(x) && x.system == (string)filter.SelectedItem).Select(GameGroupId).Distinct().Count())
			{
				throw new Exception("Filtro incorrecto.");
			}
			filter.SelectedIndex = 0;
			order.SelectedIndex = 1;
			render();
			if (!shelf.Entries.Select(x => x.id).SequenceEqual(games.Where(x => !pairedDemo(x))
				.GroupBy(GameGroupId).Select(PreferEdition).OrderBy(SortTitle).Select(x => x.id)))
			{
				throw new Exception("Orden incorrecto.");
			}
			order.SelectedIndex = 0;
			render();
			select(shelf.Entries.First());
			string text3 = "Fichas indexadas=" + shelf.Entries.Count + "; tarjetas activas=" + shelf.Cards.Count()
				+ "; " + LibraryShelf.VerifyVirtualLayout();
			File.WriteAllText(Path.Combine(Home, "COMPROBACION-INTERFAZ.txt"), text3 + "; filtros, búsqueda, favoritos, orden y lanzamientos desactivados durante la prueba.", Encoding.UTF8);
		}
		if (Environment.GetCommandLineArgs().Contains("--render-real-preview"))
		{
			f.ShowInTaskbar = false;
			f.Opacity = 0.0;
			f.Show();
			Application.DoEvents();
			f.PerformLayout();
			tableLayoutPanel2.PerformLayout();
			tableLayoutPanel4.PerformLayout();
			render();
			Application.DoEvents();
			if (shelf.Cards.Select((Poster c) => c.Size).Distinct().Count() != 1 || shelf.Cards.Any((Poster c) => c.Width > Px(170, Dpi(f))) || shelf.Cards.Any((Poster c) => pairedDemo(c.Game)))
			{
				throw new Exception("Cuadrícula compacta o demos incorrectas.");
			}
			if (GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(f.Handle)) < 1)
			{
				throw new Exception("Windows esta ampliando la ventana como bitmap.");
			}
			if (GalaxyNames.Values.Any((string text4) => !games.Any((Entry x) => Source(x) == text4 && x.id.StartsWith("galaxy-"))))
			{
				throw new Exception("Falta alguna biblioteca de Galaxy.");
			}
			if (games.Any((Entry x) => x.id.StartsWith("galaxy-") && Reason(x) == ""))
			{
				throw new Exception("Ficha de cuenta con lanzamiento indebido.");
			}
			if (shelf.Cards.Any(card => card.Art != null && card.Art.Width * 3 != card.Art.Height * 2))
			{
				throw new Exception("Falta portada vertical.");
			}
			using (Bitmap bitmap = new Bitmap(tableLayoutPanel2.Width, tableLayoutPanel2.Height))
			{
				tableLayoutPanel2.DrawToBitmap(bitmap, new Rectangle(Point.Empty, tableLayoutPanel2.Size));
				bitmap.Save(Path.Combine(Home, "Vista-bibliotecas-conectadas.png"));
			}
			mode = 7;
			render();
			if (shelf.Entries.Count == 0 || shelf.Cards.Any((Poster c) => !demo(c.Game)))
			{
				throw new Exception("No se conservaron las demos en su sección.");
			}
			File.WriteAllText(Path.Combine(Home, "COMPROBACION-PLATAFORMAS.txt"), string.Concat("DPI=", Dpi(f), "; awareness=", GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(f.Handle)), "; ventana=", f.ClientSize, "; panel=", tableLayoutPanel2.Size, "; main=", tableLayoutPanel4.Bounds, "; pie=", tableLayoutPanel8.Bounds, "; tarjeta=", shelf.Cards.First().Size, "; fuentes=", string.Join(", ", sourceNames.Select((string s) => s + "=" + games.Count((Entry g) => Source(g) == s))), "; demos que no duplican su juego base en la galería: ", games.Count(pairedDemo), "; todas las demos disponibles en su sección."), Encoding.UTF8);
			f.Hide();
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


	private static void SaveLibraryPreferences(string path, bool? installedHome, bool? compact)
	{
		LibraryUserState.Update(path, current =>
		{
			bool installed = installedHome ?? (current.Trim() == "instalados" || current.Contains("inicio=instalados"));
			bool list = compact ?? current.Contains("vista=lista");
			return "inicio=" + (installed ? "instalados" : "todos") + Environment.NewLine
				+ "vista=" + (list ? "lista" : "portadas") + Environment.NewLine;
		});
	}

}
