using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class GalaxySettingsHost
    {
        public Form Form { get; set; }
        public Panel Workspace { get; set; }
        public Panel LibraryWorkspace { get; set; }
        public Button SettingsButton { get; set; }
        public LibraryShelf Shelf { get; set; }
        public InterfaceButton DensityButton { get; set; }
        public string PrefPath { get; set; }
        public Action CloseSettingsWorkspace { get; set; }
        public Action<Panel> SetSettingsWorkspace { get; set; }
        public Action<ComboBox> StyleSelector { get; set; }
        public Func<string> GetInitialHome { get; set; }
        public Action<string> SetInitialHome { get; set; }
        public Func<bool> GetDefaultCompact { get; set; }
        public Action<bool> SetDefaultCompact { get; set; }
        public Func<bool> GetReturnFocus { get; set; }
        public Action<bool> SetReturnFocus { get; set; }
        public Func<bool> HasPersonalCollection { get; set; }
        public Action<bool> SetCompactHome { get; set; }
        public Func<bool> GetCompactByWindow { get; set; }
        public Action SavePersonalView { get; set; }
        public Action Render { get; set; }
        public Action<ArcadeSettingsPage> OpenAdvanced { get; set; }
    }

    private static void OpenGalaxySettingsWorkspace(GalaxySettingsHost host, bool advancedPage)
    {
        host.CloseSettingsWorkspace();
        host.LibraryWorkspace.Visible = false;
        var page = new Panel
        {
            Name = "ArcadeSettingsWorkspace", AccessibleName = "Configuraci\u00f3n",
            Dock = DockStyle.Fill, AutoScroll = true, BackColor = GBack
        };
        host.SetSettingsWorkspace(page);
        var content = new Panel { Name = "ArcadeSettingsContent", BackColor = GBack, Margin = Padding.Empty };
        page.Controls.Add(content);
        host.Workspace.Controls.Add(page);
        page.BringToFront();

        var back = GButton("Volver a la biblioteca", icon: "back");
        back.Name = "BackToLibrary";
        back.Click += (_, _) => { host.CloseSettingsWorkspace(); host.SettingsButton.Focus(); };
        var kicker = GLabel(advancedPage ? "RUFFY ARCADE   /   AJUSTES AVANZADOS" : "RUFFY ARCADE   /   PREFERENCIAS", 9f, GAccent, bold: true);
        var heading = GLabel(advancedPage ? "Configuraci\u00f3n avanzada" : "Configuraci\u00f3n", 23f, GInk, bold: true);
        var lead = GLabel(advancedPage
            ? "Entra en la secci\u00f3n que necesitas. Abrirla no aplica cambios."
            : "Decide c\u00f3mo se comporta Arcade en el d\u00eda a d\u00eda.", 10f, GFog);
        var switchLevel = GButton(advancedPage ? "Volver a lo esencial" : "Ver ajustes avanzados", icon: "settings");
        switchLevel.Name = "SwitchSettingsLevel";
        switchLevel.Click += (_, _) => OpenGalaxySettingsWorkspace(host, !advancedPage);
        content.Controls.AddRange(new Control[] { back, kicker, heading, lead, switchLevel });

        var blocks = new List<(Panel Card, Label Heading, Label Description, Control Input, int Height)>();
        void AddBlock(string caption, string description, Control control, int height = 112)
        {
            var card = new Panel { BackColor = GPanel, AccessibleName = caption };
            var section = GLabel(caption, 12f, GInk, bold: true);
            var explainer = GLabel(description, 9.5f, GFog);
            card.Controls.AddRange(new[] { section, explainer, control });
            content.Controls.Add(card);
            blocks.Add((card, section, explainer, control, height));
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
            host.StyleSelector(startup);
            startup.Items.AddRange(homes.Select(x => x.Value).ToArray());
            startup.SelectedIndex = Math.Max(0, homes.FindIndex(x => x.Key == host.GetInitialHome()));
            var listByDefault = new LibraryComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Aspecto de la biblioteca",
                ForeColor = GInk, BackColor = GPanel
            };
            host.StyleSelector(listByDefault);
            listByDefault.Items.AddRange(new[] { "Portadas", "Lista" });
            listByDefault.SelectedIndex = host.GetDefaultCompact() ? 1 : 0;
            var after = new CheckBox
            {
                Text = "Volver al cerrar el juego", AutoSize = false,
                ForeColor = GInk, BackColor = GPanel, Checked = host.GetReturnFocus()
            };
            AddBlock("Al abrir", "Elige la vista de inicio; tus colecciones tambi\u00e9n aparecen aqu\u00ed.", startup);
            AddBlock("C\u00f3mo ves la biblioteca", "Portadas para explorar; lista para ver m\u00e1s t\u00edtulos de un vistazo.", listByDefault);
            AddBlock("Al terminar de jugar", "Arcade puede recuperar el foco si ha detectado el cierre.", after);

            save = GButton("Guardar cambios", primary: true);
            save.Name = "SaveArcadeSettings";
            cancel = GButton("Cancelar");
            cancel.Click += (_, _) => { host.CloseSettingsWorkspace(); host.SettingsButton.Focus(); };
            status = GLabel("No hay cambios pendientes.", 9.5f, GFog);
            void MarkChanges()
            {
                bool dirty = homes[startup.SelectedIndex].Key != host.GetInitialHome() ||
                    (listByDefault.SelectedIndex == 1) != host.GetDefaultCompact() || after.Checked != host.GetReturnFocus();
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
                    SaveLibraryPreferences(host.PrefPath, home, compact, after.Checked);
                    host.SetInitialHome(home);
                    host.SetReturnFocus(after.Checked);
                    host.SetDefaultCompact(compact);
                    if (!host.HasPersonalCollection())
                    {
                        host.SetCompactHome(compact);
                        host.Shelf.Compact = compact || host.GetCompactByWindow();
                        host.DensityButton.Text = host.Shelf.Compact ? "Portadas" : "Lista";
                        host.DensityButton.IconKey = host.Shelf.Compact ? "grid" : "list";
                        host.SavePersonalView();
                        host.Render();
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
                "Abrir detecci\u00f3n", "search", () => host.OpenAdvanced(ArcadeSettingsPage.Detection));
            AddArea("Bibliotecas y cuentas", "Rutas locales, bibliotecas port\u00e1tiles, Steam y sincronizaci\u00f3n de Galaxy.",
                "Abrir bibliotecas", "library", () => host.OpenAdvanced(ArcadeSettingsPage.Libraries));
            AddArea("Cat\u00e1logo y ediciones", "Metadatos por lotes, duplicados, relaciones y miniaturas.",
                "Abrir cat\u00e1logo", "collections", () => host.OpenAdvanced(ArcadeSettingsPage.Catalog));
            AddArea("Mando y accesibilidad", "Atajos, alto contraste, movimiento reducido y controles.",
                "Abrir controles", "sofa", () => host.OpenAdvanced(ArcadeSettingsPage.Controls));
            AddArea("Sistema y mantenimiento", "Historial, versiones, copias, herramientas y actualizaciones locales.",
                "Abrir mantenimiento", "diagnostic", () => host.OpenAdvanced(ArcadeSettingsPage.System));
        }

        void FitWorkspaceSettings()
        {
            if (page.IsDisposed) return;
            int dpi = Dpi(host.Form);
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
            foreach (var (card, section, detail, control, height) in blocks)
            {
                int cardHeight = CardHeight(height);
                int textWidth = width - px(split ? 273 : 32);
                card.SetBounds(0, px(top), width, px(cardHeight));
                section.SetBounds(px(16), px(10), textWidth, px(25));
                detail.SetBounds(px(16), px(37), textWidth, px(split || tight ? 39 : 28));
                if (control is ComboBox combo && !SystemInformation.HighContrast) combo.ItemHeight = px(25);
                control.SetBounds(split ? width - px(241) : px(16),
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
        host.Form.DpiChanged += fitOnDpi;
        page.Disposed += (_, _) => host.Form.DpiChanged -= fitOnDpi;
        FitWorkspaceSettings();
        back.Focus();
    }
}
