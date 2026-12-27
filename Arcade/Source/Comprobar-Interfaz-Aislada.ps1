[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('RuFFy-Interfaz-' + [Guid]::NewGuid().ToString('N'))
$source = Join-Path $root 'Source'
$fixture = Join-Path $root 'Biblioteca'
$null = New-Item -ItemType Directory -Path $source,$fixture
Get-ChildItem -LiteralPath $PSScriptRoot -File | Where-Object Extension -in '.cs','.csproj','.ico','.manifest','.resx' |
 ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $source }

@"
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

internal static class VisualFixture
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--escenario-retorno")
        {
            var wait = System.Diagnostics.Stopwatch.StartNew();
            while (!File.Exists(args[1]) && wait.Elapsed.TotalSeconds < 15)
                System.Threading.Thread.Sleep(35);
            return File.Exists(args[1]) ? 0 : 1;
        }
        if (args.Contains("--escenario-acciones"))
        {
            System.Threading.Thread.Sleep(4300);
            return 0;
        }
        try
        {
            Program.VerifyIsolatedVisualFlow(args[0]);
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(args[0], "Error-interfaz.txt"), error.ToString());
            return 1;
        }
    }
}

internal partial class Program
{
    internal static void VerifyIsolatedVisualFlow(string fixture)
    {
        Home = fixture;
        File.WriteAllText(Path.Combine(Home, "Demo-Arcade.json"), "{}");
        Application.EnableVisualStyles();
        var library = new List<Entry>
        {
            new Entry { id = "prueba-zeta", title = "Órbita Zeta", system = "PC", series = "Órbita", engine = "", exe = "" },
            new Entry { id = "prueba-alfa", title = "Órbita Alfa", system = "PC", series = "Órbita", engine = "", exe = "" },
            new Entry { id = "prueba-niebla", title = "Niebla", system = "Portátil", series = "Bruma", engine = "", exe = "" }
        };
        var first = new GameCollection { Id = "alfa", Name = "Viajes", Members = library.Select(entry => entry.id).ToList() };
        var second = new GameCollection { Id = "beta", Name = "Explorar", Members = library.Select(entry => entry.id).ToList() };
        File.WriteAllText(CollectionsPath, SteamJson().Serialize(new[] { first, second }));
        SaveCollectionView(first.Id, new CollectionViewPreference { Search = "órbita", System = "PC", Order = 2, Group = 2, Compact = true });
        SaveCollectionView(second.Id, new CollectionViewPreference { Search = "niebla", System = "Portátil", Order = 1, Group = 0, Compact = false });
        var reports = new List<string>();
        void Require(bool expected, string message)
        {
            if (!expected) throw new InvalidOperationException(message);
            reports.Add(message);
        }
        IEnumerable<Control> ControlsUnder(Control control)
        {
            yield return control;
            foreach (Control child in control.Controls)
                foreach (Control inside in ControlsUnder(child))
                    yield return inside;
        }
        var nonPublic = BindingFlags.Instance | BindingFlags.NonPublic;
        void Click(Button button) => typeof(Button).GetMethod("OnClick", nonPublic).Invoke(button, new object[] { EventArgs.Empty });
        TextBox Input(Form form) => ControlsUnder(form).OfType<TextBox>().Single(x => x.AccessibleName == "Buscar juego");
        ComboBox Filter(Form form) => ControlsUnder(form).OfType<ComboBox>().Single(x => x.AccessibleName == "Filtrar por plataforma");
        ComboBox Order(Form form) => ControlsUnder(form).OfType<ComboBox>().Single(x => x.AccessibleName == "Orden de juegos");
        ContextMenuStrip SearchMenu(Form form) => ControlsUnder(form).OfType<LibraryShelf>().Single().ContextMenuStrip;

        using (Form form = Galaxy(library, openingCollection: first.Id))
        {
            if (form.Visible) throw new InvalidOperationException("La prueba no puede mostrar una ventana.");
            var toolbar = ControlsUnder(form).OfType<FlowLayoutPanel>().Single(x => x.Name == "ArcadeAppToolbar");
            var expectedActions = new[] { "Biblioteca", "Vista", "Configuraci\u00f3n", "Herramientas", "Ayuda", "Actualizaciones" };
            foreach (int viewport in new[] { 750, 1330 })
            {
                form.ClientSize = new Size(Px(viewport, Dpi(form)), Px(620, Dpi(form)));
                form.PerformLayout();
                toolbar.PerformLayout();
                var frame = (Panel)toolbar.Parent;
                var root = (TableLayoutPanel)frame.Parent;
                var badge = frame.Controls.OfType<Label>().Single(x => x.Name == "ArcadeRunningVersion");
                var toolbarActions = toolbar.Controls.OfType<Button>().ToArray();
                Require(root.GetRow(frame) == 0 && root.GetColumnSpan(frame) == 2 &&
                    badge.Text == "v" + typeof(Program).Assembly.GetName().Version.ToString(3) &&
                    frame.ClientRectangle.Contains(badge.Bounds) && toolbar.Right <= badge.Left &&
                    toolbarActions.Select(x => x.AccessibleName).SequenceEqual(expectedActions) &&
                    toolbarActions.Select(x => x.TabIndex).SequenceEqual(Enumerable.Range(0, expectedActions.Length)) &&
                    toolbarActions.All(x => toolbar.ClientRectangle.Contains(x.Bounds) &&
                        TextRenderer.MeasureText(x.Text, x.Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width +
                        Px(x is InterfaceButton ib && !String.IsNullOrEmpty(ib.IconKey) ? 46 : 22, Dpi(form)) <= x.Width) &&
                    toolbarActions.Where(x => x.AccessibleName != "Configuraci\u00f3n")
                        .All(x => x.ContextMenuStrip != null && x.ContextMenuStrip.Items.Count >= 2) &&
                    toolbarActions.Zip(toolbarActions.Skip(1), (left, right) => left.Right < right.Left).All(x => x),
                    "Los seis r\u00f3tulos caben completos, sin elipsis y con orden de teclado a " + viewport + " px.");
            }
            LibraryShelf shelf = ControlsUnder(form).OfType<LibraryShelf>().Single();
            Require(Input(form).Text == "órbita" && Filter(form).SelectedItem?.ToString() == "PC" &&
                Order(form).SelectedIndex == 2 && shelf.Compact,
                "La primera colección recupera consulta, plataforma, orden y densidad.");
            GroupedLibraryView tree = ControlsUnder(form).OfType<GroupedLibraryView>().Single();
            _ = tree.Handle;
            Require(tree.Nodes.Count == 1 && tree.Nodes[0].Name == "Órbita", "La vista agrupa los resultados por saga.");
            tree.Nodes[0].Expand();
            Require(tree.Nodes[0].Nodes.Cast<TreeNode>().Select(n => n.Name)
                .SequenceEqual(new[] { "prueba-zeta", "prueba-alfa" }), "El grupo se abre con sus fichas en el orden de la colección.");
            tree.Nodes[0].Collapse();
            Require(!tree.Nodes[0].IsExpanded, "El grupo se puede plegar sin alterar las fichas.");
            ContextMenuStrip actions = SearchMenu(form);
            bool opened = false;
            actions.Opening += (_, eventArgs) => { opened = true; eventArgs.Cancel = true; };
            var key = new KeyEventArgs(Keys.F3);
            typeof(Control).GetMethod("OnKeyDown", nonPublic).Invoke(form, new object[] { key });
            Require(opened && key.Handled && !form.Visible && !actions.Visible,
                "F3 invoca el menú de búsqueda y la prueba cancela su apertura antes de mostrarlo.");
            actions.Items.Cast<ToolStripItem>().Single(item => item.Text == "Seleccionar ficha").PerformClick();
            actions.Items.Cast<ToolStripItem>().Single(item => item.Text == "Alternar favorito").PerformClick();
            Require(Input(form).Text == "órbita" && File.ReadAllText(Path.Combine(Home, "Favoritos.txt")).Contains("prueba-zeta"),
                "Las acciones rápidas seleccionan y marcan favorito conservando la consulta.");
            var grouping = ControlsUnder(form).OfType<Button>().Single(x => x.Text == "Filtros").ContextMenuStrip;
            grouping.Items.Cast<ToolStripItem>().Single(x => x.Text == "Agrupar por plataforma").PerformClick();
            Require(tree.Nodes.Count == 1 && tree.Nodes[0].Name == "Local y ports",
                "La vista cambia a agrupación por plataforma.");
            grouping.Items.Cast<ToolStripItem>().Single(x => x.Text == "Agrupar por estado").PerformClick();
            Require(tree.Nodes.Count == 1 && tree.Nodes[0].Name == "Arranque pendiente",
                "La vista cambia a agrupación por estado.");
        }

        using (Form form = Galaxy(library, openingCollection: second.Id))
        {
            LibraryShelf shelf = ControlsUnder(form).OfType<LibraryShelf>().Single();
            Require(Input(form).Text == "niebla" && Filter(form).SelectedItem?.ToString() == "Portátil" &&
                Order(form).SelectedIndex == 1 && !shelf.Compact && shelf.Entries.Single().id == "prueba-niebla",
                "La segunda colección recupera su propia vista y filtra la ficha correcta.");
        }

        using (Form form = Galaxy(library))
        {
            var controls = ControlsUnder(form).ToArray();
            var input = Input(form);
            var shelf = controls.OfType<LibraryShelf>().Single();
            var clear = controls.OfType<Button>().Single(button => button.Name == "ClearLibrarySearch");
            var actions = controls.OfType<Button>().Single(button => button.AccessibleName == "Acciones de biblioteca");
            var group = controls.OfType<Button>().Single(button => button.AccessibleName == "Agrupar biblioteca");
            var viewMenu = SearchMenu(form);
            Require(controls.OfType<Label>().Any(label => label.Text == "3 juegos") &&
                controls.OfType<ComboBox>().Any(combo => combo.AccessibleName == "Edición seleccionada") &&
                actions.Enabled && group.Enabled, "La cabecera expone resultados, agrupación, acciones y edición.");
            shelf.Reveal(library[2]);
            var toggle = viewMenu.Items.Cast<ToolStripItem>().Single(item => item.Text == "Alternar favorito");
            toggle.PerformClick();
            Require(shelf.Cards.Single(card => card.Game == library[2]).Fav,
                "La estrella aparece en la tarjeta al marcar favorito.");
            Require(controls.OfType<RailItem>().Single(item => item.Text == "Favoritos").Total == 2,
                "El contador de Favoritos se actualiza al marcar.");
            toggle.PerformClick();
            Require(!shelf.Cards.Single(card => card.Game == library[2]).Fav,
                "La estrella desaparece de la tarjeta al desmarcar favorito.");
            input.Text = "Niebla";
            var enter = new KeyEventArgs(Keys.Enter);
            typeof(Control).GetMethod("OnKeyDown", nonPublic).Invoke(input, new object[] { enter });
            Require(enter.SuppressKeyPress && shelf.Entries.Single().id == "prueba-niebla" &&
                controls.OfType<Label>().Any(label => label.Text == "1 juego"),
                "Intro aplica la consulta antes de pasar a los resultados y el contador usa singular.");
            Click(clear);
            Require(input.TextLength == 0 && shelf.Entries.Count == 3,
                "Borrar búsqueda restaura las fichas sin esperar al temporizador.");
            Filter(form).SelectedItem = "Portátil";
            input.Text = "sin-resultados";
            typeof(Control).GetMethod("OnKeyDown", nonPublic).Invoke(input, new object[] { new KeyEventArgs(Keys.Enter) });
            Require(shelf.Entries.Count == 0 && actions.Enabled &&
                ControlsUnder(form).OfType<Label>().Any(label => label.Text.StartsWith("No se encontró", StringComparison.Ordinal)),
                "La búsqueda vacía explica el problema y conserva disponible el menú de acciones.");
            viewMenu.Items.Cast<ToolStripItem>().Single(item => item.Text == "Borrar búsqueda y filtros").PerformClick();
            Require(input.TextLength == 0 && Filter(form).SelectedIndex == 0 && shelf.Entries.Count == 3,
                "Restablecer la búsqueda y los filtros recompone la vista sin cambiar de sección.");
        }

        using (var shelf = new LibraryShelf { Size = new Size(960, 550), Visible = false })
        {
            var many = Enumerable.Range(1, 41).Select(i =>
                new Entry { id = "prueba-pagina-" + i, title = "Ficha de prueba " + i, system = "PC" }).ToArray();
            _ = shelf.Handle;
            shelf.SetLayoutDpi(96);
            Entry shelfSelection = null;
            shelf.Selected += entry => { shelfSelection = entry; shelf.SetSelected(entry); };
            shelf.ShowEntries(many, "", _ => "Ruta comprobada", _ => false, false);
            var initial = shelf.Cards.ToArray();
            Require(initial.Length > 0 && initial.All(card => !card.TabStop) && shelf.TabStop,
                "La galería virtualizada representa un solo paso en el orden de tabulación.");
            shelf.ShowEntries(many, "", _ => "Arranque pendiente", _ => false, false);
            Require(shelf.Cards.SequenceEqual(initial) &&
                shelf.Cards.All(card => card.AccessibleName.Contains("Arranque pendiente")),
                "Actualizar disponibilidad conserva controles, posición y textos accesibles.");
            shelf.Reveal(many[0]);
            shelf.MoveSelection(-1, 0);
            Require(shelfSelection == many[0], "La flecha izquierda se detiene en el borde de la fila.");
            shelf.MoveSelection(0, 1, page: true);
            Require(shelfSelection != null && shelfSelection != many[0] && shelf.ScrollOffset > 0,
                "Avance de página selecciona una ficha y la revela en la galería.");
            int beforeScroll = shelf.ScrollOffset;
            shelf.ShowEntries(many, "", _ => "Ruta comprobada", _ => false, false);
            Require(shelf.ScrollOffset == beforeScroll, "Actualizar la misma biblioteca conserva la posición de desplazamiento.");
        }

        var sofaViewport = new Rectangle(0, 0, 1920, 1080);
        using (Form form = Galaxy(library, sofaDisplayBounds: _ => sofaViewport))
        {
            _ = form.Handle;
            LibraryShelf shelf = ControlsUnder(form).OfType<LibraryShelf>().Single();
            var play = ControlsUnder(form).OfType<Button>().Single(x => x.Text == "Configurar ruta");
            Button sofa = ControlsUnder(form).OfType<Button>().Single(x => x.Text == "Modo sofá");
            Button narrowExit = ControlsUnder(form).OfType<Button>().Single(x => x.AccessibleName == "Salir del modo sofá");
            const int visibleState = 2; // The declared WinForms flag is independent of the hidden root.
            var getState = typeof(Control).GetMethod("GetState", nonPublic);
            bool DeclaredVisible(Control control) => (bool)getState.Invoke(control, new object[] { visibleState });
            Rectangle before = form.Bounds;
            FormBorderStyle border = form.FormBorderStyle;
            Size minimum = form.MinimumSize;
            float regularPlayFont = play.Font.Size;
            Click(sofa);
            Require(!form.Visible && form.FormBorderStyle == FormBorderStyle.None &&
                form.Bounds == sofaViewport && play.Font.Size > regularPlayFont &&
                sofa.Text == "Salir del modo sofá", $"El modo sofá entra en pantalla completa a 1920 × 1080 con acción principal ampliada. DPI={Dpi(form)}, límites={form.Bounds}, marco={form.FormBorderStyle}, fuente={play.Font.Size}.");
            bool narrow = form.ClientSize.Width < Px(760, Dpi(form));
            Button exit = narrow ? narrowExit : sofa;
            bool exitDeclaredVisible = true;
            for (Control ancestor = exit; ancestor != form; ancestor = ancestor.Parent)
                exitDeclaredVisible &= DeclaredVisible(ancestor);
            Rectangle exitOnForm = form.RectangleToClient(exit.RectangleToScreen(exit.ClientRectangle));
            Require(exitDeclaredVisible && exitOnForm.Width > 0 && exitOnForm.Height > 0 && form.ClientRectangle.Contains(exitOnForm),
                "La salida queda dentro del área de 1080p.");
            Poster poster = shelf.Cards.Single(x => x.Game.id == "prueba-niebla");
            Click(poster);
            var sofaVersion = ControlsUnder(form).OfType<Label>().Single(x => x.Name == "ArcadeRunningVersion");
            Require(sofaVersion.Text == "v" + typeof(Program).Assembly.GetName().Version.ToString(3) &&
                sofaVersion.Parent.ClientRectangle.Contains(sofaVersion.Bounds),
                "La versi\u00f3n no se desplaza fuera de la barra en modo sof\u00e1.");
            Require(poster.Chosen && play.Enabled && ControlsUnder(form).OfType<Label>().Any(label => label.Text == "Niebla"),
                "Al seleccionar la ficha desde la galería del modo sofá, se muestran sus detalles y su acción.");
            Click(exit);
            Require(!form.Visible && form.FormBorderStyle == border && form.Bounds == before && form.MinimumSize == minimum &&
                sofa.Text == "Modo sofá" && !DeclaredVisible(narrowExit) && play.Font.Size == regularPlayFont &&
                shelf.Cards.Any(x => x.Game.id == "prueba-niebla" && x.Chosen),
                "Salir restaura el escritorio, la geometría y la tipografía, y conserva la selección.");
            Click(sofa);
            var escape = new KeyEventArgs(Keys.Escape);
            typeof(Control).GetMethod("OnKeyDown", nonPublic).Invoke(form, new object[] { escape });
            Require(escape.Handled && !form.Visible && form.Bounds == before && form.MinimumSize == minimum &&
                sofa.Text == "Modo sofá", "Escape también restaura la ventana normal.");
        }

        File.WriteAllText(WindowPlacementPath, SteamJson().Serialize(new
        {
            X = 23000, Y = 24000, Width = 1100, Height = 720, Monitor = "DISPLAY-RETIRADA", Maximized = false
        }));
        using (var window = new Form())
        {
            Require(RestoreWindowPlacement(window) && Screen.PrimaryScreen.WorkingArea.Contains(window.Bounds),
                "Una ventana cuyo monitor ya no existe reaparece dentro del monitor principal.");
        }
        File.Delete(WindowPlacementPath);

        var link = Path.Combine(Home, "Enlace.lnk");
        WriteArcadeShortcut(link, Application.ExecutablePath, "Niebla", "prueba-niebla", false);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        dynamic shortcut = shell.CreateShortcut(link);
        Require(File.Exists(link) && shortcut.TargetPath == Application.ExecutablePath &&
            shortcut.Arguments == "--entry \"" + "prueba-niebla" + "\"" && shortcut.WorkingDirectory == Home,
            "El acceso de Windows guarda el destino y el identificador estable.");
        library[2].title = "Niebla Renombrada";
        string titleId = RequestedOption(ManualArguments((string)shortcut.Arguments), "--entry");
        using (Form fromLink = Galaxy(library, openingEntry: titleId))
        {
            Require(ControlsUnder(fromLink).OfType<Label>().Any(label => label.Text == "Niebla Renombrada"),
                "Abrir el identificador del enlace selecciona la ficha renombrada.");
        }
        var collectionLink = Path.Combine(Home, "Coleccion.lnk");
        WriteArcadeShortcut(collectionLink, Application.ExecutablePath, second.Name, second.Id, true);
        dynamic collectionShortcut = shell.CreateShortcut(collectionLink);
        string collectionId = RequestedOption(ManualArguments((string)collectionShortcut.Arguments), "--collection");
        using (Form fromCollection = Galaxy(library, openingCollection: collectionId))
        {
            Require(collectionId == second.Id && Input(fromCollection).Text == "niebla" &&
                ControlsUnder(fromCollection).OfType<LibraryShelf>().Single().Entries.Single().id == "prueba-niebla",
                "El acceso de colección recupera su ID, vista guardada y ficha filtrada.");
        }

        Action chosen = () => { };
        using (Form welcome = BuildArcadeWelcome(Array.Empty<Entry>(), () => { }, _ => { }, action => chosen = action))
        {
            var buttons = ControlsUnder(welcome).OfType<Button>().ToArray();
            Require(buttons.Any(x => x.Text == "Elegir bibliotecas y comprobar rutas" && x.Enabled) &&
                buttons.Any(x => x.Text == "Abrir la primera ficha" && !x.Enabled),
                "El asistente de biblioteca vacía mantiene bibliotecas disponible y bloquea la ficha inicial.");
            Click(buttons.Single(x => x.Text == "Terminar ahora"));
            Require(chosen == null, "El asistente permite terminar sin elegir bibliotecas ni abrir juegos.");
        }
        Entry selected = null;
        using (Form welcome = BuildArcadeWelcome(library, () => { }, entry => selected = entry, action => chosen = action))
        {
            Click(ControlsUnder(welcome).OfType<Button>().Single(x => x.Text == "Abrir la primera ficha"));
            chosen();
            Require(selected?.id == "prueba-zeta", "Repetir el asistente permite abrir la primera ficha disponible.");
        }

        string working = Directory.CreateDirectory(Path.Combine(Home, "Directorio de trabajo")).FullName;
        string[] command = { "--nivel", "ruta con espacios", @"C:\Datos de prueba\" };
        string CreateGameLink(string name, string target)
        {
            string path = Path.Combine(Home, name + ".lnk");
            dynamic localLink = shell.CreateShortcut(path);
            localLink.TargetPath = target;
            localLink.Arguments = String.Join(" ", command.Select(Quote));
            localLink.WorkingDirectory = working;
            localLink.Save();
            return path;
        }
        Button ActionButton(Form form, string name) =>
            ControlsUnder(form).OfType<Button>().Single(button => button.Text == name);
        TextBox Field(Form form, string name) =>
            ControlsUnder(form).OfType<TextBox>().Single(box => box.AccessibleName == name);

        string goodLink = CreateGameLink("Escenario de prueba", Application.ExecutablePath);
        using (Form editor = BuildManualGameEditor(_ => goodLink))
        {
            Click(ActionButton(editor, "Elegir archivo…"));
            Require(Field(editor, "Ejecutable").Text == Application.ExecutablePath &&
                Field(editor, "Carpeta de trabajo").Text == working &&
                ManualArguments(Field(editor, "Argumentos").Text).SequenceEqual(command),
                "Un LNK real carga destino, carpeta de trabajo y argumentos con espacios.");
            Click(ActionButton(editor, "Guardar ficha"));
            Require(editor.DialogResult == DialogResult.OK, "El editor guarda una ficha instalable desde el LNK.");
        }
        var merged = new List<Entry>();
        MergeManualGames(merged);
        var ready = merged.Single();
        var launch = Plan(ready);
        Require(ready.title == "Escenario de prueba" && ready.id.StartsWith("manual-") &&
            launch.FileName == Application.ExecutablePath && launch.WorkingDirectory == working &&
            ManualArguments(launch.Arguments).SequenceEqual(command),
            "La ficha persistida genera el plan con la misma carpeta y argumentos sin ejecutar el juego.");

        string missingPath = Path.Combine(Home, "No existe.exe");
        string missingLink = CreateGameLink("Escenario pendiente", missingPath);
        using (Form editor = BuildManualGameEditor(_ => missingLink))
        {
            Click(ActionButton(editor, "Elegir archivo…"));
            Click(ActionButton(editor, "Guardar ficha"));
            Require(editor.DialogResult != DialogResult.OK && ReadManualGames(LibraryUserState.Read(ManualGamesPath)).Count == 1,
                "Un LNK cuyo destino no existe no se guarda como ficha lista.");
            Click(ActionButton(editor, "Guardar borrador"));
            Require(editor.DialogResult == DialogResult.OK, "El mismo LNK se puede conservar como borrador.");
        }
        merged.Clear();
        MergeManualGames(merged);
        Entry draft = merged.Single(game => game.title == "Escenario pendiente");
        Require(String.IsNullOrEmpty(draft.exe) && Reason(draft).Contains("Borrador") &&
            draft.workingDirectory == working && draft.args.SequenceEqual(command),
            "El borrador conserva argumentos y carpeta, y no produce un plan de arranque.");
        using (Form editor = BuildManualGameEditor(_ => goodLink))
        {
            var selection = ControlsUnder(editor).OfType<ComboBox>().Single();
            selection.SelectedItem = draft.title;
            Click(ActionButton(editor, "Elegir archivo…"));
            Click(ActionButton(editor, "Guardar ficha"));
        }
        merged.Clear();
        MergeManualGames(merged);
        Require(merged.Count == 2 && String.IsNullOrEmpty(Reason(merged.Single(game => game.id == draft.id))),
            "Completar el borrador activa su ficha sin cambiar el identificador ni duplicarla.");

        var batchGames = new[]
        {
            new Entry { id = "lote-alfa", title = "Alfa", system = "PC", exe = "", tags = new[] { "Histórico" } },
            new Entry { id = "lote-beta", title = "Beta", system = "PC", exe = "" },
            new Entry { id = "lote-gamma", title = "Gamma", system = "PC", exe = "" }
        };
        string initialMetadata = SteamJson().Serialize(new Dictionary<string, ManualMetadata>
        {
            { "lote-alfa", new ManualMetadata { Title = "Alfa manual", Tags = new[] { "Histórico" } } },
            { "lote-gamma", new ManualMetadata { Platform = "Portátil" } }
        });
        File.WriteAllText(ManualMetadataPath, initialMetadata);
        void ReadyBatch(Form batch, string target, string tags = "", bool hide = false)
        {
            var list = ControlsUnder(batch).OfType<CheckedListBox>().Single();
            list.SetItemChecked(0, true);
            list.SetItemChecked(1, true);
            Field(batch, "Plataforma nueva").Text = target;
            Field(batch, "Etiquetas separadas por coma").Text = tags;
            if (hide) ControlsUnder(batch).OfType<ComboBox>().Single().SelectedIndex = 2;
        }
        void UndoBatch()
        {
            using (Form undo = BuildMetadataBatch(batchGames))
                Click(ActionButton(undo, "Deshacer último lote"));
        }
        string firstBatch;
        using (Form batch = BuildMetadataBatch(batchGames))
        {
            ReadyBatch(batch, "Consola", "nuevo, histórico", true);
            Field(batch, "Buscar fichas para editar").Text = "alfa";
            Field(batch, "Buscar fichas para editar").Text = "";
            Click(ActionButton(batch, "Previsualizar"));
            string preview = Field(batch, "Vista previa del lote").Text;
            Require(File.ReadAllText(ManualMetadataPath) == initialMetadata &&
                preview.Contains("2 fichas") && preview.Contains("Alfa") && preview.Contains("Beta") && !preview.Contains("Gamma"),
                "La previsualización no escribe y conserva la selección al filtrar.");
            Click(ActionButton(batch, "Aplicar lote"));
            Require(batch.DialogResult == DialogResult.OK, "El lote se aplica desde la acción revisada.");
            firstBatch = File.ReadAllText(ManualMetadataPath);
            var saved = ReadManualMetadata(firstBatch);
            Require(saved["lote-alfa"].Title == "Alfa manual" &&
                saved["lote-alfa"].Tags.SequenceEqual(new[] { "Histórico", "nuevo" }) &&
                saved["lote-beta"].Hidden == true && saved["lote-alfa"].Platform == "Consola" &&
                saved["lote-gamma"].Platform == "Portátil" && saved["lote-gamma"].Tags == null,
                "El lote aplica plataforma, etiquetas y visibilidad sin tocar campos ajenos.");
        }
        using (Form next = BuildMetadataBatch(batchGames))
        {
            ReadyBatch(next, "Arcade");
            Click(ActionButton(next, "Previsualizar"));
            using (File.Open(ManualMetadataPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                Click(ActionButton(next, "Aplicar lote"));
            Require(next.DialogResult != DialogResult.OK && File.ReadAllText(ManualMetadataPath) == firstBatch,
                "Si falla el reemplazo del archivo, los metadatos aplicados se mantienen.");
        }
        UndoBatch();
        Require(File.ReadAllText(ManualMetadataPath) == initialMetadata,
            "Deshacer conserva el lote anterior y recupera su estado previo exacto incluso tras un reemplazo fallido.");
        using (Form stale = BuildMetadataBatch(batchGames))
        {
            ReadyBatch(stale, "Ejemplo");
            Click(ActionButton(stale, "Previsualizar"));
            string edited = initialMetadata + Environment.NewLine;
            File.WriteAllText(ManualMetadataPath, edited);
            Click(ActionButton(stale, "Aplicar lote"));
            Require(stale.DialogResult != DialogResult.OK && File.ReadAllText(ManualMetadataPath) == edited,
                "Si otra operación modifica el archivo después de previsualizar, Aplicar rechaza el plan.");
            UndoBatch();
            Require(File.ReadAllText(ManualMetadataPath) == edited,
                "Deshacer no revierte cambios ajenos posteriores.");
        }

        string syntheticPath = Path.Combine(Home, "Games", "Escenario-acciones.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(syntheticPath));
        File.Copy(Assembly.GetExecutingAssembly().Location, syntheticPath);
        File.WriteAllText(Path.Combine(Home, "Arcade-portatil.json"),
            SteamJson().Serialize(new { Version = 1, PreviousRoot = Home }));
        File.WriteAllText(GroupAliasesPath, SteamJson().Serialize(new Dictionary<string, string>
        {
            ["acciones-alternativa"] = "acciones-preferida"
        }));
        File.WriteAllText(EditionsPath, SteamJson().Serialize(new Dictionary<string, string>
        {
            ["acciones-preferida"] = "acciones-preferida"
        }));
        groupAliases = null;
        preferredEditions = null;
        List<Entry> actionGames = new[] { "alternativa", "preferida" }.Select(name => new Entry
        {
            id = "acciones-" + name, title = "Acciones " + name, system = "PC",
            engine = "Escenario sintético", exe = syntheticPath, args = new[] { "--escenario-acciones" }
        }).ToList();
        using (Form form = Galaxy(actionGames, openingEntry: "acciones-alternativa"))
        {
            Input(form).Text = "acciones";
            SearchMenu(form).Items.Cast<ToolStripItem>().Single(item => item.Text == "Jugar edición preferida").PerformClick();
            string history = Path.Combine(Home, "Historial-arranques.tsv");
            string[] records = Array.Empty<string>();
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (elapsed.Elapsed.TotalSeconds < 12)
            {
                Application.DoEvents();
                if (File.Exists(history))
                {
                    try { records = File.ReadAllLines(history); }
                    catch (IOException) { }
                }
                if (records.Any(line => line.Contains("\tDuration\t"))) break;
                System.Threading.Thread.Sleep(75);
            }
            Require(records.Any(line => line.Contains("\tRequested\t") && line.Contains("\tacciones-preferida\t")) &&
                records.Any(line => line.Contains("\tClosed\t") && line.Contains("\tacciones-preferida\t")) &&
                !records.Any(line => line.Contains("\tacciones-alternativa\t")) &&
                Input(form).Text == "acciones" && !form.Visible,
                "La acción rápida abre la edición preferida, registra el cierre y conserva la consulta.");
        }

        string preferences = Path.Combine(Home, "Preferencias.txt");
        SaveLibraryPreferences(preferences, null, null, true);
        string firstExit = Path.Combine(Home, "Cerrar primera sesión.txt");
        string secondExit = Path.Combine(Home, "Cerrar segunda sesión.txt");
        Entry Session(string name, string exitFile)
        {
            string process = Path.Combine(Home, "Games", "Escenario-" + name + ".exe");
            File.Copy(syntheticPath, process);
            return new Entry
            {
                id = "retorno-" + name, title = "Sesión " + name, system = "PC",
                exe = process, args = new[] { "--escenario-retorno", exitFile }
            };
        }
        var firstSession = Session("primera", firstExit);
        var secondSession = Session("segunda", secondExit);
        string returnHistory = Path.Combine(Home, "Historial-arranques.tsv");
        int returns = 0;
        bool WaitFor(Func<bool> ready)
        {
            var wait = System.Diagnostics.Stopwatch.StartNew();
            while (wait.Elapsed.TotalSeconds < 9)
            {
                Application.DoEvents();
                if (ready()) return true;
                System.Threading.Thread.Sleep(30);
            }
            return false;
        }
        bool Recorded(string id, string outcome)
        {
            using var stream = new FileStream(returnHistory, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            char tab = (char)9;
            return reader.ReadToEnd().Split((char)10).Any(line =>
                line.Contains(tab + id + tab) && line.Contains(tab + outcome + tab));
        }
        using (Form form = Galaxy(new List<Entry> { firstSession, secondSession }, openingEntry: firstSession.id,
            returnWindow: _ => { returns++; return true; }))
        {
            var shelf = ControlsUnder(form).OfType<LibraryShelf>().Single();
            Button playButton = ControlsUnder(form).OfType<Button>().Single(button => button.Text == "Jugar");
            try
            {
                Click(playButton);
                Require(WaitFor(() => Recorded(firstSession.id, "Confirmed")), "La primera sesión se detectó en ejecución.");
                shelf.Reveal(secondSession);
                Click(playButton);
                Require(WaitFor(() => Recorded(secondSession.id, "Confirmed")), "La segunda sesión se detectó mientras seguía la primera.");
                File.WriteAllText(firstExit, "");
                Require(WaitFor(() => Recorded(firstSession.id, "Duration")), "La primera sesión terminó normalmente antes que la segunda.");
                Application.DoEvents();
                Require(returns == 0, "El cierre anterior no solicita foco mientras la sesión más reciente sigue activa.");
                Label selectedTitle = ControlsUnder(form).OfType<Label>()
                    .Single(label => label.Text == secondSession.title);
                shelf.Reveal(firstSession);
                Require(selectedTitle.Text == firstSession.title, "Se pudo cambiar de ficha mientras el juego seguía abierto.");
                File.WriteAllText(secondExit, "");
                Require(WaitFor(() => Recorded(secondSession.id, "Closed") && returns == 1),
                    "Sólo el cierre de la última sesión solicita recuperar Arcade.");
                Require(selectedTitle.Text == firstSession.title, "El retorno conserva la ficha elegida mientras el juego estaba abierto.");
            }
            finally
            {
                File.WriteAllText(firstExit, "");
                File.WriteAllText(secondExit, "");
                SaveLibraryPreferences(preferences, null, null, false);
            }
        }

        string disabledExit = Path.Combine(Home, "Cerrar sin regreso.txt");
        var disabledSession = Session("sin-regreso", disabledExit);
        using (Form form = Galaxy(new List<Entry> { disabledSession }, openingEntry: disabledSession.id,
            returnWindow: _ => { returns++; return true; }))
        {
            Button playButton = ControlsUnder(form).OfType<Button>().Single(button => button.Text == "Jugar");
            try
            {
                Click(playButton);
                Require(WaitFor(() => Recorded(disabledSession.id, "Confirmed")),
                    "La sesión con el retorno desactivado se detectó en ejecución.");
                File.WriteAllText(disabledExit, "");
                Require(WaitFor(() => ControlsUnder(form).OfType<Label>().Any(label =>
                    label.Text.StartsWith("Sesión cerrada. Código ", StringComparison.Ordinal))),
                    "La biblioteca recibió el cierre con el retorno desactivado.");
                Require(returns == 1, "La preferencia desactivada impide que el cierre solicite foco.");
            }
            finally
            {
                File.WriteAllText(disabledExit, "");
            }
        }

        string missingRequirement = Path.Combine(Home, "Escenario-ausente.dat");
        string locatedRequirement = Path.Combine(Home, "Games", "Escenario localizado.dat");
        File.WriteAllText(locatedRequirement, "Recurso sintético.");
        File.WriteAllText(GroupAliasesPath, SteamJson().Serialize(new Dictionary<string, string>
        {
            ["reintento-alternativa"] = "reintento-preferida"
        }));
        File.WriteAllText(EditionsPath, SteamJson().Serialize(new Dictionary<string, string>
        {
            ["reintento-preferida"] = "reintento-preferida"
        }));
        groupAliases = null;
        preferredEditions = null;
        var retryGames = new List<Entry>
        {
            new Entry
            {
                id = "reintento-alternativa", title = "Reintento alternativo", system = "PC",
                engine = "Escenario sintético", exe = "", required = new[] { missingRequirement },
                args = new[] { "--escenario-acciones", missingRequirement }
            },
            new Entry
            {
                id = "reintento-preferida", title = "Reintento preferido", system = "PC",
                engine = "Escenario sintético", exe = syntheticPath, args = new[] { "--escenario-acciones" }
            }
        };
        ComboBox EditionPicker(Form form) => ControlsUnder(form).OfType<ComboBox>()
            .Single(combo => combo.Items.Count == 2 && combo.Items.Cast<object>().Any(value =>
                value.ToString().Contains("Escenario sintético")));
        bool Diagnose(Form owner, Entry captured, IEnumerable<Entry> options)
        {
            Require(captured.id == "reintento-alternativa" && !owner.Visible,
                "Diagnóstico recibe la edición alternativa seleccionada.");
            int calls = 0;
            bool cancelRequirement = true;
            bool Pick(IWin32Window _, string title, string filter, out string filename)
            {
                calls++;
                filename = calls % 2 == 1 ? syntheticPath : locatedRequirement;
                return calls % 2 == 1 || !cancelRequirement;
            }
            using Form dialog = CreateLaunchDiagnosis(captured, options, Pick);
            Button repair = ControlsUnder(dialog).OfType<Button>().Single(button => button.Name == "DiagnosticRepair");
            Button retry = ControlsUnder(dialog).OfType<Button>().Single(button => button.Name == "DiagnosticRetry");
            TextBox details = ControlsUnder(dialog).OfType<TextBox>().Single();
            string routesBefore = LibraryUserState.Read(RoutesPath);
            Click(repair);
            Require(calls == 2 && !Reason(captured).Equals("") && LibraryUserState.Read(RoutesPath) == routesBefore,
                "Cancelar el segundo selector no modifica la ruta ni habilita el juego.");
            cancelRequirement = false;
            Click(repair);
            Require(calls == 4 && details.Text.Contains("Ruta validada.") &&
                captured.args.Contains(locatedRequirement) && retry.Text == "Jugar" && !dialog.Visible,
                "Reparar desde Diagnóstico actualiza ejecutable, requisito y argumento sin mostrar una ventana.");
            EditionPicker(owner).SelectedIndex = 1;
            Click(retry);
            return dialog.DialogResult == DialogResult.OK;
        }
        using (Form form = Galaxy(retryGames, openingEntry: "reintento-alternativa", showDiagnosis: Diagnose))
        {
            Click(ControlsUnder(form).OfType<Button>().Single(button => button.Text == "Diagnóstico"));
            string history = Path.Combine(Home, "Historial-arranques.tsv");
            string[] records = Array.Empty<string>();
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (elapsed.Elapsed.TotalSeconds < 12)
            {
                Application.DoEvents();
                if (File.Exists(history))
                {
                    try { records = File.ReadAllLines(history); }
                    catch (IOException) { }
                }
                if (records.Any(line => line.Contains("\tDuration\t") && line.Contains("\treintento-alternativa\t"))) break;
                System.Threading.Thread.Sleep(75);
            }
            Require(records.Count(line => line.Contains("\tRequested\t") && line.Contains("\treintento-alternativa\t")) == 1 &&
                records.Any(line => line.Contains("\tClosed\t") && line.Contains("\treintento-alternativa\t")) &&
                !records.Any(line => line.Contains("\treintento-preferida\t")) &&
                EditionPicker(form).SelectedIndex == 0 && !form.Visible,
                "Un clic de reintento abre la edición reparada y mantiene su selección aunque otra sea la preferida.");
        }
        File.WriteAllLines(Path.Combine(Home, "Interfaz-aislada.txt"), reports);
    }
}
"@ | Set-Content -LiteralPath (Join-Path $source 'VisualFixture.cs') -Encoding UTF8
$path = Join-Path $source 'RuFFy Arcade.csproj'
dotnet build $path -c Release -v:q -p:StartupObject=VisualFixture
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$executable = Join-Path $source 'bin\Release\net481\RuFFy Arcade.exe'
$process = Start-Process -FilePath $executable -ArgumentList ('"' + $fixture + '"') -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode) {
 Get-Content -LiteralPath (Join-Path $fixture 'Error-interfaz.txt') -Encoding UTF8
 throw "La interfaz aislada falló en $root."
}
Get-Content -LiteralPath (Join-Path $fixture 'Interfaz-aislada.txt') -Encoding UTF8
"Prueba aislada: $root"
