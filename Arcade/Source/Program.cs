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
	private class RailLogo : Panel
	{
		public RailLogo()
		{
			DoubleBuffered = true;
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(GSide);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			Rectangle rectangle = new Rectangle(0, 0, base.Width - 1, base.Height - 1);
			using (GraphicsPath path = RoundRect(rectangle, 8))
			{
				using LinearGradientBrush brush = new LinearGradientBrush(rectangle, Color.FromArgb(117, 69, 178), Color.FromArgb(57, 42, 82), 55f);
				graphics.FillPath(brush, path);
			}
			using Font font = Typeface(13f, FontStyle.Bold);
			TextRenderer.DrawText(graphics, "R", font, rectangle, GInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
		}
	}

	private class RailItem : Button
	{
		private string mark;

		private Color accent;

		public int Total;

		private bool hover;
		private bool chosen;

		public bool Chosen
		{
			get => chosen;
			set
			{
				if (chosen == value) return;
				chosen = value;
				AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
				Invalidate();
			}
		}

		protected override AccessibleObject CreateAccessibilityInstance() => new RailAccessibility(this);

		private sealed class RailAccessibility : ButtonBase.ButtonBaseAccessibleObject
		{
			private readonly RailItem item;
			public RailAccessibility(RailItem item) : base(item) { this.item = item; }
			public override AccessibleStates State => item.Chosen ? base.State | AccessibleStates.Selected : base.State;
		}

		public RailItem(string t, string m, int n, Color a)
		{
			Text = t;
			mark = m;
			accent = a;
			Total = n;
			base.Width = 185;
			base.Height = 29;
			base.Margin = new Padding(0, 0, 0, 2);
			Cursor = Cursors.Hand;
			base.FlatStyle = FlatStyle.Flat;
			base.FlatAppearance.BorderSize = 0;
			DoubleBuffered = true;
			base.UseMnemonic = false;
			base.AccessibleName = t;
			BackColor = GSide;
			ForeColor = GInk;
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			hover = true;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			hover = false;
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(GSide);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			int dpi = Dpi(this);
			Func<int, int> func = (int n) => Px(n, dpi);
			bool flag = Chosen;
			if (flag || hover || Focused)
			{
				using (GraphicsPath path = RoundRect(new Rectangle(func(1), func(1), base.Width - func(3), base.Height - func(3)), func(6)))
				{
					if (ArcadeHighContrast)
					{
						using var outline = new Pen(GInk, func(1))
						{
							DashStyle = flag ? DashStyle.Solid : DashStyle.Dot
						};
						graphics.DrawPath(outline, path);
					}
					else
					{
						using SolidBrush brush = new SolidBrush(flag ? Color.FromArgb(65, 49, 82) : GPanel);
						graphics.FillPath(brush, path);
					}
				}
				if (flag)
				{
					using SolidBrush brush = new SolidBrush(GAccent);
					graphics.FillRectangle(brush, func(1), func(7), func(2), base.Height - func(14));
				}
			}
			using Font totalFont = Typeface(7f, FontStyle.Bold);
			string total = Total < 0 ? "" : Total.ToString("N0");
			int totalWidth = Total < 0 ? 0 : Math.Max(func(25), TextRenderer.MeasureText(graphics, total, totalFont,
				Size.Empty, TextFormatFlags.NoPadding).Width + func(10));
			Rectangle rectangle = new Rectangle(func(8), func(5), func(19), func(19));
			using (GraphicsPath path = RoundRect(rectangle, func(4)))
			{
				using SolidBrush brush = new SolidBrush(Color.FromArgb(52, accent));
				graphics.FillPath(brush, path);
			}
			using (Font iconFont = Typeface(8f, FontStyle.Bold))
			{
				Color ink = ArcadeHighContrast ? GInk : accent;
				int size = func(13);
				var symbol = new Rectangle(rectangle.Left + (rectangle.Width - size) / 2,
					rectangle.Top + (rectangle.Height - size) / 2, size, size);
				if (!ArcadeIcons.Draw(graphics, mark, symbol, ink))
					TextRenderer.DrawText(graphics, mark, iconFont, rectangle, ink,
						TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			}
			using (Font labelFont = Typeface(9f, flag ? FontStyle.Bold : FontStyle.Regular))
			{
				TextRenderer.DrawText(graphics, Text, labelFont, new Rectangle(func(34), 0, Math.Max(1, base.Width - func(Total < 0 ? 40 : 44) - totalWidth), base.Height), flag ? GInk : GFog, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			}
			if (Focused) DrawArcadeFocus(graphics, ClientRectangle, dpi);
			if (Total < 0)
			{
				return;
			}
			Rectangle rectangle2 = new Rectangle(base.Width - func(8) - totalWidth, func(6), totalWidth, func(17));
			using (GraphicsPath path = RoundRect(rectangle2, func(7)))
			{
				using SolidBrush brush = new SolidBrush(GPanel);
				graphics.FillPath(brush, path);
			}
			TextRenderer.DrawText(graphics, total, totalFont, rectangle2, GFog, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
		}
	}

	private class GalaxyRecord
	{
		public string contentKind { get; set; }
		public string key { get; set; }

		public string group { get; set; }

		public string title { get; set; }
	}

	private class GalaxySnapshot
	{
		public string cacheUtc { get; set; }

		public GalaxyRelations relations { get; set; }

		public List<GalaxyRecord> games { get; set; }
	}

	private class OwnedGame
	{
		public uint appid { get; set; }

		public string name { get; set; }
	}

	private class OwnedResponse
	{
		public int? game_count { get; set; }

		public List<OwnedGame> games { get; set; }
	}

	private class OwnedEnvelope
	{
		public OwnedResponse response { get; set; }
	}

	private static string Home = AppDomain.CurrentDomain.BaseDirectory;

	private static Color Root = Color.FromArgb(16, 21, 29);

	private static Color Surface = Color.FromArgb(30, 40, 52);

	private static Color Lime = Color.FromArgb(127, 227, 188);

	private static Color Ink = Color.FromArgb(241, 245, 249);

	private static Color Muted = Color.FromArgb(177, 191, 210);

	private static Color GBack = Color.FromArgb(22, 21, 28);

	private static Color GSide = Color.FromArgb(27, 25, 34);

	private static Color GPanel = Color.FromArgb(35, 32, 44);

	private static Color GEdge = Color.FromArgb(62, 55, 76);

	private static Color GInk = Color.FromArgb(248, 246, 251);

	private static Color GFog = Color.FromArgb(185, 178, 199);

	private static Color GAccent = Color.FromArgb(208, 178, 250);

	private static Color GGreen = Color.FromArgb(157, 219, 192);

	private static Color GGold = Color.FromArgb(239, 197, 135);

	private static string GalaxyDate = "";

	private static readonly Dictionary<string, string> GalaxyNames = new Dictionary<string, string>
	{
		{ "gog", "GOG" },
		{ "epic", "Epic Games" },
		{ "xboxone", "Xbox / Microsoft" },
		{ "origin", "EA app" },
		{ "uplay", "Ubisoft Connect" },
		{ "psn", "PlayStation" }
	};

	private static Font Typeface(float p, FontStyle s)
	{
		return new Font("Segoe UI", p, s);
	}

	private static bool Inside(string p, string root)
	{
		string value = Path.GetFullPath(root).TrimEnd('\\') + "\\";
		string fullPath = Path.GetFullPath(p);
		return fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase);
	}

	private static string Reason(Entry e) => ReasonWithPortableMap(e, PortableLibraries(), out _);

	private static string ReasonWithPortableMap(Entry e, PortableLibraryMap portable, out Entry resolved)
	{
		resolved = e;
		string auxiliaryIssue = AuxiliaryLaunchIssue(e);
		if (auxiliaryIssue != null) return auxiliaryIssue;
		if (e.ownedOnly)
		{
			return "No se detectó una instalación local";
		}
		string portableIssue = portable.Issue(OriginalPortableRoute(e));
		if (!String.IsNullOrEmpty(portableIssue))
			return portableIssue;
		string storeIssue = VerifiedStoreIssue(e);
		if (storeIssue != null)
			return storeIssue;
		e = resolved = ResolvePortableRoute(e, portable);
		if (string.IsNullOrWhiteSpace(e.exe))
		{
			return DirectGameDiagnostic(e) ?? e.note ?? "Ruta pendiente. Configura el ejecutable de esta edición.";
		}
		string f;
		try
		{
			f = Path.GetFullPath(e.exe);
		}
		catch
		{
			return "Ruta inválida";
		}
		string[] source = { "D:\\Games", Path.Combine(Path.GetPathRoot(Home), "Games"), "C:\\Program Files (x86)\\Steam", "C:\\Program Files (x86)\\GOG Galaxy" };
		bool flag = string.Equals(f, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), StringComparison.OrdinalIgnoreCase);
		if (!source.Any((string x) => Inside(f, x)) && !flag && !IsApprovedClient(f) &&
			!IsExplicitRoute(e, f) && !IsTrustedSoftwarePath(e, f) && !portable.IsTrusted(f) && !IsManualGameRoute(e, f) &&
			!IsVerifiedStoreExecutable(e, f) && !IsArcadePortableExecutable(f) && !IsDetectedSteamClient(f) &&
			!string.Equals(f, "C:\\XboxGames\\Grand Theft Auto VI\\AmericasLauncher.exe", StringComparison.OrdinalIgnoreCase))
		{
			return "Ejecutable fuera de las rutas validadas";
		}
		if (!f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(f))
		{
			return "No se encuentra el ejecutable";
		}
		try
		{
			if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0)
				return "Ejecutable redirigido";
		}
		catch (IOException) { return "El ejecutable ya no está disponible. Comprueba la instalación o vuelve a conectar la unidad."; }
		catch (UnauthorizedAccessException) { return "Windows no permite acceder al ejecutable."; }
		if (!String.IsNullOrWhiteSpace(e.workingDirectory) && !Directory.Exists(e.workingDirectory))
			return "No se encuentra la carpeta de trabajo de esta ficha.";
		if ((e.args ?? new string[0]).Any((string x) => x == null || x.Contains("\"") || x.Contains("\r") || x.Contains("\n")))
		{
			return "Argumentos inválidos";
		}
		if (flag && (e.args == null || e.args.Length != 1 || !e.args[0].StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase)))
		{
			return "Acceso de Xbox no válido";
		}
		if (flag)
		{
			try
			{
				if (!RegisteredApps().Contains(e.args[0].Substring(AppsFolderPrefix.Length)))
					return "La aplicación ya no figura entre las aplicaciones de Windows.";
			}
			catch (Exception error) when (error is COMException || error is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
			{
				return "No se pudo comprobar el registro de aplicaciones de Windows.";
			}
		}
		if (IsSteamEntry(e))
		{
			string steamIssue = SteamRequirement(e);
			if (steamIssue.Length != 0)
				return steamIssue;
		}
		string[] array = e.required ?? new string[0];
		foreach (string path in array)
		{
			if (!File.Exists(path))
			{
				return "Falta un requisito de arranque: " + Path.GetFileName(path);
			}
		}
		return "";
	}

	private static string Quote(string s)
	{
		return "\"" + s.Replace("\\", "\\") + new string('\\', s.Length - s.TrimEnd('\\').Length) + "\"";
	}

	private static ProcessStartInfo Plan(Entry e)
	{
		PortableLibraryMap portable = PortableLibrariesForLaunch();
		string text = ReasonWithPortableMap(e, portable, out Entry resolved);
		if (text.Length != 0)
		{
			throw new InvalidOperationException(text);
		}
		if (TryVerifiedStorePlan(e, out ProcessStartInfo storePlan))
			return storePlan;
		e = resolved;
		ProcessStartInfo processStartInfo = new ProcessStartInfo(e.exe, string.Join(" ", (e.args ?? new string[0]).Select(Quote)));
		processStartInfo.WorkingDirectory = e.workingDirectory ?? Path.GetDirectoryName(e.exe);
		processStartInfo.UseShellExecute = false;
		processStartInfo.WindowStyle = ProcessWindowStyle.Normal;
		ApplySaveProfileLaunch(e, processStartInfo);
		return processStartInfo;
	}

	private static bool Running(Entry e)
	{
		return !e.shared && LaunchMonitor.IsExecutableRunning(e.exe);
	}

	private static Label LabelBox(string text, int x, int y, int width, int h, float size, Color color, FontStyle style)
	{
		Label label = new Label();
		label.Text = text;
		label.Left = x;
		label.Top = y;
		label.Width = width;
		label.Height = h;
		label.ForeColor = color;
		label.BackColor = Root;
		label.Font = Typeface(size, style);
		label.AutoEllipsis = true;
		return label;
	}

	private static Form View(List<Entry> games)
	{
		Form form = new Form();
		form.Text = "RuFFy Arcade · Tu biblioteca";
		form.Width = 1080;
		form.Height = 670;
		form.MinimumSize = new Size(780, 500);
		form.StartPosition = FormStartPosition.CenterScreen;
		form.BackColor = Root;
		form.ForeColor = Ink;
		form.Font = Typeface(10f, FontStyle.Regular);
		form.AutoScaleMode = AutoScaleMode.Dpi;
		Form form2 = form;
		form2.Controls.Add(LabelBox("RuFFy Arcade", 22, 17, 540, 47, 24f, Ink, FontStyle.Bold));
		form2.Controls.Add(LabelBox("Biblioteca de prueba. Tiendas, ports y emuladores en un solo sitio.", 24, 65, 620, 28, 11f, Muted, FontStyle.Regular));
		form2.Controls.Add(LabelBox("BUSCAR", 24, 107, 80, 24, 10f, Lime, FontStyle.Bold));
		TextBox txt = new TextBox
		{
			Left = 108,
			Top = 104,
			Width = 320,
			BackColor = Surface,
			ForeColor = Ink,
			BorderStyle = BorderStyle.FixedSingle,
			AccessibleName = "Buscar juego"
		};
		ComboBox filter = new ComboBox
		{
			Left = 450,
			Top = 103,
			Width = 238,
			DropDownStyle = ComboBoxStyle.DropDownList,
			BackColor = Surface,
			ForeColor = Ink,
			AccessibleName = "Filtrar por sistema"
		};
		filter.Items.Add("Todos los sistemas");
		foreach (string item in from x in games.Select((Entry g) => g.system).Distinct()
			orderby x
			select x)
		{
			filter.Items.Add(item);
		}
		filter.SelectedIndex = 0;
		ListView list = new ListView
		{
			Left = 24,
			Top = 151,
			Width = 1015,
			Height = 347,
			View = System.Windows.Forms.View.Details,
			FullRowSelect = true,
			GridLines = false,
			MultiSelect = false,
			BackColor = Surface,
			ForeColor = Ink,
			HideSelection = false,
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
			AccessibleName = "Biblioteca de juegos"
		};
		list.Columns.Add("Juego", 420);
		list.Columns.Add("Sistema", 166);
		list.Columns.Add("Motor o lanzador", 255);
		list.Columns.Add("Estado", 153);
		Label detail = LabelBox("", 24, 505, 780, 45, 10f, Muted, FontStyle.Regular);
		detail.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		Label info = LabelBox("", 24, 567, 775, 28, 10f, Lime, FontStyle.Regular);
		info.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		info.AccessibleName = "Estado de la aplicación";
		Button go = new Button
		{
			Text = "Jugar",
			Left = 868,
			Top = 549,
			Width = 171,
			Height = 42,
			FlatStyle = FlatStyle.Flat,
			BackColor = Lime,
			ForeColor = Root,
			Font = Typeface(12f, FontStyle.Bold),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Right),
			AccessibleName = "Jugar al seleccionado"
		};
		go.FlatAppearance.BorderSize = 0;
		form2.Controls.AddRange(new Control[6] { txt, filter, list, detail, info, go });
		Func<Entry> selected = () => (list.SelectedItems.Count == 1) ? ((Entry)list.SelectedItems[0].Tag) : null;
		Action refresh = delegate
		{
			string text = ((selected() == null) ? null : selected().id);
			list.BeginUpdate();
			list.Items.Clear();
			foreach (Entry game in games)
			{
				if ((filter.SelectedIndex <= 0 || !((string)filter.SelectedItem != game.system)) && (game.title + " " + game.engine + " " + game.system).IndexOf(txt.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0)
				{
					string text2 = Reason(game);
					ListViewItem listViewItem = new ListViewItem(game.title)
					{
						Tag = game,
						SubItems =
						{
							game.system,
							game.engine,
							(text2.Length == 0) ? "Ruta comprobada" : "Por revisar"
						},
						ForeColor = ((text2.Length == 0) ? Ink : Muted)
					};
					list.Items.Add(listViewItem);
					if (game.id == text)
					{
						listViewItem.Selected = true;
					}
				}
			}
			list.EndUpdate();
			if (list.SelectedItems.Count == 0 && list.Items.Count > 0)
			{
				list.Items[0].Selected = true;
			}
			go.Enabled = selected() != null && Reason(selected()).Length == 0;
			info.Text = $"{list.Items.Count} juegos visibles · solo arranca al pulsar Jugar";
		};
		Action run = delegate
		{
			Entry entry = selected();
			if (entry == null)
			{
				return;
			}
			try
			{
				ProcessStartInfo startInfo = Plan(entry);
				if (Running(entry))
				{
					info.Text = "El emulador o juego ya está abierto; no inicio una segunda instancia.";
				}
				else
				{
					using (Process process = Process.Start(startInfo))
					{
						if (process == null)
						{
							throw new Exception("Windows no devolvió un proceso.");
						}
					}
					info.Text = "Arranque solicitado: " + entry.title;
				}
			}
			catch (Exception ex)
			{
				info.Text = "No se ha abierto: " + ex.Message;
			}
		};
		list.SelectedIndexChanged += delegate
		{
			Entry entry = selected();
			go.Enabled = entry != null && Reason(entry).Length == 0;
			detail.Text = ((entry == null) ? "" : (((Reason(entry).Length > 0) ? (Reason(entry) + " · ") : "") + (entry.note ?? "Abre el ejecutable existente con la configuración que ya usas.")));
		};
		txt.TextChanged += delegate
		{
			refresh();
		};
		filter.SelectedIndexChanged += delegate
		{
			refresh();
		};
		go.Click += delegate
		{
			run();
		};
		list.DoubleClick += delegate
		{
			run();
		};
		list.KeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Return && go.Enabled)
			{
				e.Handled = true;
				run();
			}
		};
		refresh();
		return form2;
	}

	[STAThread]
	private static int Main(string[] argv)
	{
		bool flag = argv.Contains("--check");
		try
		{
			BeginArcadePerformance(argv);
			if (argv.Length == 0 && ShowRunningArcade()) return 0;
            RecoverArcadeMigration();
            if (argv.Length == 0 && TryApplyQueuedStartupUpdate()) return 0;
            List<Entry> list = ReadCatalog();
			Application.EnableVisualStyles();
			if (!flag && !argv.Contains("--render-real-preview") && !argv.Contains("--medir-rendimiento") && !argv.Contains("--captura-demo"))
			{
				CaptureUnhandledErrors();
			}
			if (flag)
            {
                VerifyStartupVersionRule();
                Entry[] localCatalog = list.ToArray();
				EnrichLibrary(list);
				List<Entry> list2 = localCatalog.Where(e => Reason(e).Length == 0).ToList();
				var report = new List<string>
				{
					"Total=" + localCatalog.Length,
					"RutasListas=" + list2.Count,
					"Pendientes=" + (localCatalog.Length - list2.Count)
				};
				foreach (Entry item in list2)
				{
					ProcessStartInfo processStartInfo = Plan(item);
					if ((processStartInfo.UseShellExecute && !IsVerifiedStoreDelegated(item)) ||
						!Directory.Exists(processStartInfo.WorkingDirectory))
					{
						throw new Exception("Plan inválido: " + item.id);
					}
				}
				foreach (Entry item2 in localCatalog)
				{
					string issue = Reason(item2);
					report.Add(item2.id + ":" + (issue.Length == 0 ? "OK" : issue));
					if (issue.Length != 0)
						report.Add("  Acción ofrecida · " + LaunchButtonLabel(item2) + " · " + Source(item2));
				}
				Entry entry2 = new Entry();
				entry2.exe = Path.Combine(Environment.SystemDirectory, "cmd.exe");
				if (Reason(entry2) == "")
				{
					throw new Exception("La validación permitió un intérprete.");
				}
				var missingApp = new Entry
				{
					exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
					args = new[] { AppsFolderPrefix + Guid.NewGuid().ToString("N") + "!App" }
				};
				if (Reason(missingApp) == "")
					throw new Exception("La validación aceptó una aplicación que no figura en Windows.");

				string storeFixture = Path.Combine(Home, "Prueba-tiendas-" + Guid.NewGuid().ToString("N"));
				Directory.CreateDirectory(storeFixture);
				try
				{
					VerifyEpicShortcutChanges(storeFixture);
					VerifyGogLaunchEditions(storeFixture);
					VerifyXboxInstallationSeparation(storeFixture);
				}
				finally { Directory.Delete(storeFixture, recursive: true); }
				report.Add("Epic=aparición y retirada de acceso y rechazo de referencias ambiguas");
				report.Add("Xbox=AppID exacto de PC y fichas de consola independientes");
				report.Add("GOG=variantes directa y de Galaxy vinculadas por producto exacto");
				var gogEntries = list.Where(entry => !entry.ownedOnly && VerifiedStoreSource(entry) == GogSource).ToArray();
				int gogDirectPlans = gogEntries.Count(entry => UsesVerifiedRoute(entry) && Reason(entry).Length == 0 &&
					!Plan(entry).UseShellExecute);
				int gogClientPlans = gogEntries.Count(entry => IsVerifiedStoreDelegated(entry) && Reason(entry).Length == 0 &&
					!Plan(entry).UseShellExecute);
				report.Add("GOG en Windows · planes directos=" + gogDirectPlans + " · planes Galaxy=" + gogClientPlans);
				report.Add("FichasBiblioteca=" + list.Count);
				report.Add("GruposBiblioteca=" + list.Select(GameGroupId).Distinct().Count());
				using (Form form = Galaxy(list))
				{
					if (form.Name != "GalaxyShell")
					{
						throw new Exception("Interfaz no montada.");
					}
				}
				report.Add("Interfaz=Biblioteca; galería, búsqueda, filtros y favoritos comprobados sin abrir juegos");
				File.WriteAllLines(Path.Combine(Home, "COMPROBACION.txt"), report, Encoding.UTF8);
				return 0;
			}
			EnrichLibrary(list);
			MarkArcadeCatalogReady(list.Count);
			if (ArcadePerformanceEnabled)
			{
				using (Galaxy(list)) { }
				return 0;
			}
			string demoCapture = RequestedOption(argv, "--captura-demo");
			if (demoCapture != null)
			{
				if (!IsArcadeDemo || !Path.GetExtension(demoCapture).Equals(".png", StringComparison.OrdinalIgnoreCase))
					throw new InvalidOperationException("La captura necesita una biblioteca de demostración y un archivo PNG.");
				using Form previewForm = Galaxy(list, RequestedOption(argv, "--entry"));
				previewForm.Opacity = 0;
				previewForm.ShowInTaskbar = false;
				previewForm.Show();
				Application.DoEvents();
				Control content = previewForm.Controls.OfType<TableLayoutPanel>().First();
				content.PerformLayout();
				using var bitmap = new Bitmap(content.Width, content.Height);
				content.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
				using var output = new FileStream(demoCapture, FileMode.CreateNew, FileAccess.Write);
				bitmap.Save(output, ImageFormat.Png);
				return 0;
			}
			if (argv.Contains("--render-real-preview"))
			{
				using (Galaxy(list))
				{
				}
				return 0;
			}
			StartSoftwareScan();
			Application.Run(Galaxy(list, RequestedOption(argv, "--entry"), RequestedOption(argv, "--collection")));
			return 0;
		}
		catch (Exception ex)
		{
			if (flag || argv.Contains("--render-real-preview") || argv.Contains("--medir-rendimiento") || argv.Contains("--captura-demo"))
			{
				File.WriteAllText(Path.Combine(Home, "COMPROBACION-ERROR.txt"), ex.Message, Encoding.UTF8);
			}
			else
			{
				LogArcadeError(ex);
				MessageBox.Show(ex.Message, "RuFFy Arcade", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			}
			return 1;
		}
		finally { ReleaseArcadeInstance(); }
	}

	private static string catalogRecoveryMessage;

	private static List<Entry> ParseCatalog(string path)
	{
		var entries = SteamJson().Deserialize<List<Entry>>(File.ReadAllText(path, Encoding.UTF8));
		if (entries == null ||
			entries.Any(e => e == null || String.IsNullOrWhiteSpace(e.id) || String.IsNullOrWhiteSpace(e.title)) ||
			entries.Select(e => e.id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Count)
			throw new InvalidDataException("Catálogo defectuoso.");
		return entries;
	}

	private static List<Entry> ReadCatalog()
	{
		List<Entry> entries;
		catalogRecoveryMessage = null;
		try { entries = ParseCatalog(Path.Combine(Home, "Catalogo.json")); }
		catch (Exception original) when (original is IOException || original is InvalidOperationException ||
			original is ArgumentException || original is UnauthorizedAccessException)
		{
			entries = null;
			foreach (string backup in Directory.EnumerateFiles(Home, "Catalogo.backup-*.json").OrderByDescending(Path.GetFileName))
			{
				try
				{
					entries = ParseCatalog(backup);
					catalogRecoveryMessage = "Catalogo.json necesita revisión. Arcade abrió la copia " +
						Path.GetFileName(backup) + ". Gestionar plataformas permite restaurarla.";
					break;
				}
				catch (Exception error) when (error is IOException || error is InvalidOperationException ||
					error is ArgumentException || error is UnauthorizedAccessException) { }
			}
			if (entries == null)
				throw new InvalidDataException("Catalogo.json no se pudo abrir y no hay una copia legible.", original);
		}
		MergeManualGames(entries);
		CaptureCatalogMetadata(entries);
		routeOverrides = null;
		ApplyManualRoutes(entries);
		ApplyPortableArcadePaths(entries);
		return entries;
	}

	private static List<Entry> ReadLibrary()
	{
		List<Entry> entries = ReadCatalog();
		EnrichLibrary(entries);
		return entries;
	}

	private static void EnrichLibrary(List<Entry> entries)
	{
		if (!IsArcadeDemo)
		{
			MergeProvidersWithMetadata(entries);
			MergeDetectedSoftware(entries);
		}
		ApplyOfflineMetadata(entries);
		ApplyManualMetadata(entries);
		ApplyGalaxyFacts(entries, galaxyRelations);
		ReloadRelationshipGroups(entries);
		InferSagas(entries);
	}

	private static string EffectiveState(Entry x)
	{
		if (x.ownedOnly)
		{
			return x.id.StartsWith("galaxy-", StringComparison.Ordinal) ? "En cuenta (caché de Galaxy)" : "No detectado en el PC";
		}
		string issue = Reason(x);
		if (issue == "Requiere revisión en Steam")
			return issue;
		if (issue.Length != 0)
		{
			return "Arranque pendiente";
		}
		return "Ruta comprobada";
	}

	private static bool Emulator(Entry e)
	{
		return e != null && !IsDetectedSoftware(e) && (ProfileArgument(e) != null || e.id == "oot" || e.id == "dkb" || e.id == "botw" ||
			e.id?.StartsWith("tp-", StringComparison.Ordinal) == true);
	}

	private static string Source(Entry e)
	{
		if (IsDetectedSoftware(e))
			return "Software";
		string verified = VerifiedStoreSource(e);
		if (verified != null)
			return verified;
		if (Emulator(e))
		{
			return "Emuladores";
		}
		if (e.ownedOnly)
		{
			return e.id.StartsWith("galaxy-", StringComparison.Ordinal) ? e.engine : "Steam";
		}
		if (e.exe?.EndsWith("steam.exe", StringComparison.OrdinalIgnoreCase) == true)
		{
			return "Steam";
		}
		if (e.exe?.EndsWith("GalaxyClient.exe", StringComparison.OrdinalIgnoreCase) == true)
		{
			return "GOG";
		}
		if (e.exe?.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase) == true || e.id == "absolum")
		{
			return "Xbox / Microsoft";
		}
		if (e.id == "fortnite")
		{
			return "Epic Games";
		}
		return "Local y ports";
	}

	private static string SortTitle(Entry e)
	{
		return e.title.StartsWith("The ", StringComparison.CurrentCultureIgnoreCase) ? e.title.Substring("The ".Length) : e.title;
	}

	private static Image SafeLoad(string p)
	{
		try
		{
			if (File.Exists(p) && new FileInfo(p).Length < 10000000)
			{
				using Image image = Image.FromFile(p);
				if (image.Width >= 64 && image.Height >= 48 && image.Width < 5000 && image.Height < 5000)
				{
					return new Bitmap(image);
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string SteamAppId(Entry x)
	{
		if (x.args != null && x.args.Length == 2 && x.args[0] == "-applaunch" && x.args[1].All(char.IsDigit))
			return x.args[1];
		if (!String.IsNullOrEmpty(x.id))
		{
			if (x.id.StartsWith("steam-", StringComparison.OrdinalIgnoreCase))
			{
				string suffix = x.id.Substring("steam-".Length);
				if (suffix.Length > 0 && suffix.All(char.IsDigit)) return suffix;
			}
			if (x.id.StartsWith("galaxy-steam_", StringComparison.OrdinalIgnoreCase))
			{
				string suffix = x.id.Substring("galaxy-steam_".Length);
				if (suffix.Length > 0 && suffix.All(char.IsDigit)) return suffix;
			}
		}
		return null;
	}

	private static IEnumerable<string> ArtworkCandidates(Entry x)
	{
		List<string> list = new List<string>();
		list.Add(Path.Combine(Home, "Portadas", x.id + ".jpg"));
		list.Add(Path.Combine(Home, "Portadas", x.id + ".png"));
		List<string> list2 = list;
		if (x.id == "oot")
		{
			list2.AddRange(from a in x.args ?? new string[0]
				where a.EndsWith(".nup", StringComparison.OrdinalIgnoreCase)
				select Path.ChangeExtension(a, ".png"));
		}
		string steamAppId = SteamAppId(x);
		if (steamAppId != null)
		{
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam\\appcache\\librarycache");
			string text = steamAppId;
			string text2 = Path.Combine(path, text);
			list2.AddRange(new string[3]
			{
				Path.Combine(text2, "library_600x900.jpg"),
				Path.Combine(path, text + "_library_600x900.jpg"),
				Path.Combine(text2, "header.jpg")
			});
			try
			{
				if (Directory.Exists(text2))
				{
					list2.AddRange(from z in Directory.GetFiles(text2, "*.jpg", SearchOption.TopDirectoryOnly)
						where Path.GetFileNameWithoutExtension(z).Length == 40
						select z);
				}
			}
			catch
			{
			}
		}
		return list2;
	}

	private static Image LocalArt(Entry x, System.Threading.CancellationToken cancellation = default)
	{
		cancellation.ThrowIfCancellationRequested();
		foreach (string item in ArtworkCandidates(x))
		{
			cancellation.ThrowIfCancellationRequested();
			Image image = SafeLoad(item);
			if (image != null)
			{
				return image;
			}
		}
		return null;
	}

	private static Color CoverTone(Color c, double k)
	{
		return Color.FromArgb((int)((double)(int)c.R * k + 22.0 * (1.0 - k)), (int)((double)(int)c.G * k + 18.0 * (1.0 - k)), (int)((double)(int)c.B * k + 29.0 * (1.0 - k)));
	}

	private static Color CoverEdge(Bitmap b, bool end, bool side)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		for (int i = 1; i <= 9; i++)
		{
			Color pixel = b.GetPixel(side ? ((!end) ? 1 : (b.Width - 2)) : (i * b.Width / 10), side ? (i * b.Height / 10) : ((!end) ? 1 : (b.Height - 2)));
			num += pixel.R;
			num2 += pixel.G;
			num3 += pixel.B;
		}
		return Color.FromArgb(num / 9, num2 / 9, num3 / 9);
	}

	private static Image PortraitArt(Entry x, System.Threading.CancellationToken cancellation = default)
	{
		cancellation.ThrowIfCancellationRequested();
		Bitmap bitmap = (SafeLoad(ManualCoverPath(x)) as Bitmap) ??
			(SafeLoad(Path.Combine(Home, "Portadas-Verticales", x.id + ".jpg")) as Bitmap) ?? (LocalArt(x, cancellation) as Bitmap);
		if (bitmap == null)
		{
			return null;
		}
		if (bitmap.Width * 3 == bitmap.Height * 2)
		{
			return bitmap;
		}
		int num = 600;
		int num2 = 900;
		bool flag = bitmap.Width * 3 > bitmap.Height * 2;
		Bitmap bitmap2 = new Bitmap(num, num2, PixelFormat.Format24bppRgb);
		using (bitmap)
		{
			using Graphics graphics = Graphics.FromImage(bitmap2);
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			float num3 = Math.Min((float)num / (float)bitmap.Width, (float)num2 / (float)bitmap.Height);
			int num4 = Math.Min(num, (int)Math.Round((float)bitmap.Width * num3));
			int num5 = Math.Min(num2, (int)Math.Round((float)bitmap.Height * num3));
			int num6 = (num - num4) / 2;
			int num7 = (num2 - num5) / 2;
			Color color = CoverEdge(bitmap, end: false, !flag);
			Color color2 = CoverEdge(bitmap, end: true, !flag);
			Rectangle rect = new Rectangle(0, 0, num, num2);
			using (LinearGradientBrush linearGradientBrush = new LinearGradientBrush(rect, CoverTone(color, 0.62), CoverTone(color2, 0.4), flag ? 90f : 0f))
			{
				float num8 = (float)(flag ? num7 : num6) / (float)(flag ? num2 : num);
				if (num8 > 0.005f)
				{
					ColorBlend colorBlend = new ColorBlend(4);
					colorBlend.Positions = new float[4]
					{
						0f,
						num8,
						1f - num8,
						1f
					};
					colorBlend.Colors = new Color[4]
					{
						CoverTone(color, 0.4),
						color,
						color2,
						CoverTone(color2, 0.28)
					};
					linearGradientBrush.InterpolationColors = colorBlend;
				}
				graphics.FillRectangle(linearGradientBrush, rect);
			}
			if (flag && num7 >= 70)
			{
				int num9 = num7 / 2;
				using Pen pen = new Pen(Color.FromArgb(92, Color.White), 2f);
				graphics.DrawLine(pen, 48, num9, 226, num9);
				graphics.DrawLine(pen, 374, num9, 552, num9);
				graphics.DrawPolygon(pen, new Point[4]
				{
					new Point(300, num9 - 8),
					new Point(308, num9),
					new Point(300, num9 + 8),
					new Point(292, num9)
				});
				graphics.DrawLine(pen, 214, num2 - num9, 386, num2 - num9);
			}
			graphics.DrawImage(bitmap, new Rectangle(num6, num7, num4, num5));
		}
		return bitmap2;
	}

	private static Image LocalIcon(Entry x)
	{
		if (Reason(x) != "" || x.exe.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase) || x.exe.EndsWith("steam.exe", StringComparison.OrdinalIgnoreCase) || Emulator(x))
		{
			return null;
		}
		try
		{
			using Icon icon = Icon.ExtractAssociatedIcon(x.exe);
			return icon?.ToBitmap();
		}
		catch
		{
			return null;
		}
	}

	private static Label GLabel(string s, float sz, Color c, bool bold = false)
	{
		Label label = new Label();
		label.Text = s;
		label.AutoEllipsis = true;
		label.TextAlign = ContentAlignment.MiddleLeft;
		label.Font = Typeface(sz, bold ? FontStyle.Bold : FontStyle.Regular);
		label.ForeColor = c;
		label.UseMnemonic = false;
		label.BackColor = Color.Transparent;
		return label;
	}

	private static InterfaceButton GButton(string s, bool primary = false, string icon = null, bool iconOnly = false)
	{
		var button = new InterfaceButton { IconKey = icon, IconOnly = iconOnly };
		button.Text = s;
		button.UseMnemonic = false;
		button.FlatStyle = FlatStyle.Flat;
		button.BackColor = (primary ? GAccent : GPanel);
		button.ForeColor = primary ? (ArcadeHighContrast && SystemInformation.HighContrast ? SystemColors.HighlightText : GBack) : GInk;
		button.Font = Typeface(10f, FontStyle.Bold);
		button.Cursor = Cursors.Hand;
		var button2 = button;
		button2.FlatAppearance.BorderColor = (primary ? GAccent : GEdge);
		button2.FlatAppearance.MouseOverBackColor = ArcadeHighContrast ? button.BackColor :
			(primary ? Color.FromArgb(226, 204, 254) : Color.FromArgb(51, 46, 65));
		return button2;
	}

	private static GraphicsPath RoundRect(Rectangle r, int n)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		int num = n * 2;
		graphicsPath.AddArc(r.Left, r.Top, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Top, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.Left, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	[DllImport("user32.dll")]
	private static extern uint GetDpiForWindow(IntPtr hwnd);

	[DllImport("user32.dll")]
	private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);

	[DllImport("user32.dll")]
	private static extern int GetAwarenessFromDpiAwarenessContext(IntPtr context);

	private static int Dpi(Control c)
	{
		try
		{
			return (int)(c.IsHandleCreated ? Math.Max(96u, GetDpiForWindow(c.Handle)) : 96);
		}
		catch (EntryPointNotFoundException)
		{
			return 96;
		}
	}

	private static int Px(int units, int dpi)
	{
		return (int)Math.Round((double)(units * dpi) / 96.0);
	}

	private static void LoadGalaxyLibrary(List<Entry> games)
	{
		galaxyRelations = null;
		string path = Path.Combine(Home, "Galaxy-bibliotecas-locales.json");
		if (!File.Exists(path))
		{
			return;
		}
		JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
		javaScriptSerializer.MaxJsonLength = 4000000;
		JavaScriptSerializer javaScriptSerializer2 = javaScriptSerializer;
		GalaxySnapshot galaxySnapshot = javaScriptSerializer2.Deserialize<GalaxySnapshot>(File.ReadAllText(path, Encoding.UTF8));
		if (galaxySnapshot == null || galaxySnapshot.games == null)
		{
			return;
		}
		galaxyRelations = galaxySnapshot.relations;
		if (DateTime.TryParse(galaxySnapshot.cacheUtc, out var result))
		{
			GalaxyDate = result.ToLocalTime().ToString("dd/MM/yyyy");
		}
		var ids = new HashSet<string>(games.Select(entry => entry.id), StringComparer.OrdinalIgnoreCase);
		foreach (GalaxyRecord game in galaxySnapshot.games)
		{
			if (game != null && !string.IsNullOrWhiteSpace(game.title) && game.group != null && GalaxyNames.TryGetValue(game.group, out var value) && Regex.IsMatch(game.key ?? "", "^[a-z0-9]+_[A-Za-z0-9._:-]{1,120}$") && ids.Add("galaxy-" + game.key))
			{
				string system = ((game.group == "psn") ? "PlayStation" : ((game.group == "xboxone") ? "Xbox / PC por confirmar" : "PC"));
				games.Add(new Entry
				{
					id = "galaxy-" + game.key,
					title = game.title.Trim(),
					contentKind = game.contentKind,
					system = system,
					engine = value,
					ownedOnly = true,
					exe = "",
					args = new string[0],
					required = new string[0],
					note = "Ficha de cuenta registrada por GOG Galaxy. No es una instalación ni confirma acceso actual o compatibilidad con PC."
				});
			}
		}
	}

	private static string OwnedPath()
	{
		return Path.Combine(Home, "Steam-biblioteca-local.json");
	}

	private static JavaScriptSerializer SteamJson()
	{
		JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
		javaScriptSerializer.MaxJsonLength = 8000000;
		javaScriptSerializer.RecursionLimit = 30;
		return javaScriptSerializer;
	}

	private static List<OwnedGame> ParseOwned(string body)
	{
		OwnedEnvelope ownedEnvelope = SteamJson().Deserialize<OwnedEnvelope>(body);
		if (ownedEnvelope != null && ownedEnvelope.response != null && ownedEnvelope.response.game_count.HasValue && !(ownedEnvelope.response.game_count < 0))
		{
			int? game_count = ownedEnvelope.response.game_count;
			if (game_count.GetValueOrDefault() <= 0 || !game_count.HasValue || (ownedEnvelope.response.games != null && ownedEnvelope.response.games.Count != 0))
			{
				return ownedEnvelope.response.games ?? new List<OwnedGame>();
			}
		}
		throw new InvalidDataException("Steam no devolvió la biblioteca. Comprueba el SteamID, la clave y la visibilidad de los detalles de juegos.");
	}

	private static List<OwnedGame> RequestOwned(string id, string apiKey)
	{
		if (!Regex.IsMatch(id, "^\\d{17}$") || !Regex.IsMatch(apiKey, "\\A[0-9a-fA-F]{32}\\z"))
		{
			throw new InvalidDataException("Indica un SteamID de 17 cifras y una clave API válida.");
		}
		ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
		string stringToEscape = SteamJson().Serialize(new
		{
			steamid = id,
			include_appinfo = true,
			include_played_free_games = false
		});
		Uri requestUri = new Uri("https://api.steampowered.com/IPlayerService/GetOwnedGames/v0001/?input_json=" + Uri.EscapeDataString(stringToEscape));
		HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(requestUri);
		httpWebRequest.Method = "GET";
		httpWebRequest.AllowAutoRedirect = false;
		httpWebRequest.Timeout = 15000;
		httpWebRequest.ReadWriteTimeout = 15000;
		httpWebRequest.Headers.Add("x-webapi-key", apiKey);
		try
		{
			using HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse();
			if (httpWebResponse.StatusCode != HttpStatusCode.OK)
			{
				throw new IOException("Steam no autorizó la consulta.");
			}
			using StreamReader streamReader = new StreamReader(httpWebResponse.GetResponseStream(), Encoding.UTF8);
			StringBuilder stringBuilder = new StringBuilder();
			char[] array = new char[8192];
			int num;
			while ((num = streamReader.Read(array, 0, array.Length)) > 0)
			{
				if (stringBuilder.Length + num > 8000000)
				{
					throw new IOException("La respuesta de Steam supera el límite.");
				}
				stringBuilder.Append(array, 0, num);
			}
			return ParseOwned(stringBuilder.ToString());
		}
		catch (WebException ex)
		{
			HttpWebResponse httpWebResponse2 = ex.Response as HttpWebResponse;
			string text = ((httpWebResponse2 == null) ? "sin respuesta" : ((int)httpWebResponse2.StatusCode).ToString());
			httpWebResponse2?.Dispose();
			throw new IOException("No se pudo consultar la biblioteca de Steam (" + text + "). Revisa el acceso y vuelve a intentar.");
		}
	}

	private static void MergeSteam(List<Entry> games, List<OwnedGame> incoming)
	{
		if (incoming == null)
		{
			return;
		}
		uint result;
		HashSet<uint> hashSet = new HashSet<uint>(from e in games
			where !string.IsNullOrEmpty(e.exe) && e.exe.EndsWith("steam.exe", StringComparison.OrdinalIgnoreCase) && e.args != null && e.args.Length == 2 && e.args[0] == "-applaunch"
			select uint.TryParse(e.args[1], out result) ? result : 0u);
		foreach (OwnedGame item in incoming.Take(15000))
		{
			if (item == null || item.appid == 0 || string.IsNullOrWhiteSpace(item.name) || !hashSet.Add(item.appid))
			{
				continue;
			}
			string text = Regex.Replace(item.name, "[\\p{C}\\r\\n\\t]+", " ").Trim();
			if (text.Length != 0)
			{
				if (text.Length > 140)
				{
					text = text.Substring(0, 140);
				}
				games.Add(new Entry
				{
					id = "owned-steam-" + item.appid,
					title = text,
					system = "PC",
					engine = "Steam",
					ownedOnly = true,
					exe = "",
					args = Array.Empty<string>(),
					required = Array.Empty<string>(),
					note = "Figura en tu biblioteca de Steam, pero Arcade no encontró una instalación local. Se instala desde el cliente de Steam."
				});
			}
		}
	}

	private static void LoadSteamCache(List<Entry> games)
	{
		try
		{
			string text = OwnedPath();
			if (File.Exists(text) && new FileInfo(text).Length < 8000000)
			{
				MergeSteam(games, SteamJson().Deserialize<List<OwnedGame>>(File.ReadAllText(text, Encoding.UTF8)));
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
		catch (ArgumentException)
		{
		}
		catch (InvalidOperationException)
		{
		}
	}

	private static void VerifySteamImport()
	{
		List<Entry> list = new List<Entry>();
		list.Add(new Entry
		{
			id = "installed-x",
			exe = "C:\\Program Files (x86)\\Steam\\steam.exe",
			args = new string[2] { "-applaunch", "11" }
		});
		List<Entry> list2 = list;
		List<OwnedGame> incoming = ParseOwned("{\"response\":{\"game_count\":3,\"games\":[{\"appid\":11,\"name\":\"Local\"},{\"appid\":22,\"name\":\"Test\"},{\"appid\":22,\"name\":\"Other\"}]}}");
		MergeSteam(list2, incoming);
		if (list2.Count != 2 || list2[0].ownedOnly || !list2[1].ownedOnly || list2[1].id != "owned-steam-22" || string.IsNullOrEmpty(Reason(list2[1])))
		{
			throw new Exception("Fallo al importar y separar Steam.");
		}
		bool flag = false;
		try
		{
			ParseOwned("{\"response\":{}}");
		}
		catch (InvalidDataException)
		{
			flag = true;
		}
		if (!flag)
		{
			throw new Exception("Una biblioteca privada parecía vacía.");
		}
	}

	private static void SteamDialog(Form parent)
	{
		Form dlg = new Form
		{
			Text = "Biblioteca de Steam",
			ClientSize = new Size(525, 316),
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			StartPosition = FormStartPosition.CenterParent,
			BackColor = GSide,
			ForeColor = GInk,
			Font = Typeface(10f, FontStyle.Regular)
		};
		try
		{
			Label label = GLabel("Importar biblioteca de Steam", 16f, GInk, bold: true);
			label.SetBounds(18, 15, 486, 36);
			Label label2 = GLabel("Consulta de solo lectura. Steam debe permitir ver los detalles de juegos. No introduzcas tu contraseña: la clave API solo se usa para consultar a Steam y no se guarda.", 9f, GFog);
			label2.SetBounds(18, 53, 488, 61);
			Label label3 = GLabel("SteamID64", 9f, GFog, bold: true);
			label3.SetBounds(20, 119, 124, 29);
			Label label4 = GLabel("Clave API", 9f, GFog, bold: true);
			label4.SetBounds(20, 156, 124, 29);
			TextBox id = new TextBox
			{
				MaxLength = 17,
				AccessibleName = "SteamID64",
				BackColor = GPanel,
				ForeColor = GInk,
				BorderStyle = BorderStyle.FixedSingle
			};
			id.SetBounds(151, 121, 347, 27);
			TextBox key = new TextBox
			{
				UseSystemPasswordChar = true,
				MaxLength = 32,
				AccessibleName = "Clave API",
				BackColor = GPanel,
				ForeColor = GInk,
				BorderStyle = BorderStyle.FixedSingle
			};
			key.SetBounds(151, 159, 347, 27);
			Button apply = GButton("Consultar Steam", primary: true);
			apply.SetBounds(18, 218, 162, 36);
			Label result = GLabel("", 9f, GFog);
			result.SetBounds(194, 204, 304, 66);
			Button clear = GButton("Quitar copia local");
			clear.SetBounds(18, 267, 162, 31);
			clear.Enabled = File.Exists(OwnedPath());
			clear.Click += delegate
			{
				if (MessageBox.Show(dlg, "Solo se quita la lista importada, no tus juegos ni partidas. ¿Continuar?", "Quitar biblioteca importada", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
				{
					return;
				}
				try
				{
					File.Delete(OwnedPath());
					clear.Enabled = false;
					result.Text = "Copia local retirada. Reabre Arcade para actualizar la vista.";
				}
				catch
				{
					result.Text = "Windows no pudo quitar la copia local.";
				}
			};
			apply.Click += delegate
			{
				string account = id.Text.Trim();
				string secret = key.Text.Trim();
				key.Clear();
				apply.Enabled = false;
				clear.Enabled = false;
				result.Text = "Consultando a Steam…";
				BackgroundWorker work = new BackgroundWorker();
				work.DoWork += delegate(object a, DoWorkEventArgs w)
				{
					List<OwnedGame> list = RequestOwned(account, secret);
					string contents = SteamJson().Serialize(list.Select((OwnedGame x) => new OwnedGame
					{
						appid = x.appid,
						name = x.name
					}).ToList());
					string text = OwnedPath();
					string text2 = text + ".tmp." + Guid.NewGuid().ToString("N");
					WriteAtomic(text2, contents);
					try
					{
						if (File.Exists(text))
						{
							File.Replace(text2, text, null);
						}
						else
						{
							File.Move(text2, text);
						}
					}
					finally
					{
						if (File.Exists(text2))
						{
							File.Delete(text2);
						}
					}
					w.Result = list.Count;
				};
				work.RunWorkerCompleted += delegate(object a, RunWorkerCompletedEventArgs w)
				{
					secret = null;
					if (!dlg.IsDisposed)
					{
						apply.Enabled = true;
						clear.Enabled = File.Exists(OwnedPath());
						result.Text = ((w.Error == null) ? string.Concat(w.Result, " registros recibidos. Reabre Arcade para separar los instalados de los que figuran solo en tu cuenta.") : ((w.Error is IOException) ? w.Error.Message : "No se pudo importar la biblioteca."));
					}
					work.Dispose();
				};
				work.RunWorkerAsync();
			};
			dlg.Controls.AddRange(new Control[9] { label, label2, label3, label4, id, key, apply, result, clear });
			dlg.AcceptButton = apply;
			dlg.ShowDialog(parent);
		}
		finally
		{
			if (dlg != null)
			{
				((IDisposable)dlg).Dispose();
			}
		}
	}
}
