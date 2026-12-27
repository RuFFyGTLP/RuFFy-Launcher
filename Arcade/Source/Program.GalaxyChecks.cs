using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class GalaxyCheckContext
    {
        public Form Form { get; set; }
        public LibraryShelf Shelf { get; set; }
        public TextBox Input { get; set; }
        public Button Play { get; set; }
        public ComboBox Filter { get; set; }
        public ComboBox Order { get; set; }
        public TableLayoutPanel MainPanel { get; set; }
        public TableLayoutPanel ContentPanel { get; set; }
        public TableLayoutPanel FooterPanel { get; set; }
        public Func<List<Entry>> GetGames { get; set; }
        public Dictionary<string, string> States { get; set; }
        public string[] SourceNames { get; set; }
        public Action<int> SetMode { get; set; }
        public Action<string> SetSourceFilter { get; set; }
        public Func<Entry> GetSelected { get; set; }
        public Action Render { get; set; }
        public Action<Entry> SelectEntry { get; set; }
        public Action ChangeFavorite { get; set; }
        public Func<Entry, bool> IsDemo { get; set; }
        public Func<Entry, bool> IsPairedDemo { get; set; }
        public Action<List<Entry>> ReplaceLibrary { get; set; }
    }

    private static void VerifySecurityAndPortabilityInvariants()
    {
        string redacted = DiagnosticCredentialText.Redact("https://user:s3cr3t@example.com/api?token=abc123&cookie=xyz");
        if (redacted.Contains("s3cr3t") || redacted.Contains("abc123") || redacted.Contains("xyz"))
            throw new InvalidOperationException("DiagnosticCredentialText no redactó credenciales sensibles.");

        string tempRoot = Path.Combine(Path.GetTempPath(), "RuFFyArcade-PortabilityCheck-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            string fakeExe = Path.Combine(tempRoot, "emu.exe");
            File.WriteAllText(fakeExe, "stub");
            string zipPath = Path.Combine(tempRoot, "incomplete.zip");
            string fakeHash = new string('a', 64);
            string manifestJson = "{\"Version\":1,\"Directories\":[],\"Files\":{\"save.bin\":\"" + fakeHash + "\"}}";
            byte[] manifestBytes = Encoding.UTF8.GetBytes(manifestJson);
            string digestHex;
            using (SHA256 sha = SHA256.Create())
                digestHex = BitConverter.ToString(sha.ComputeHash(manifestBytes)).Replace("-", "").ToLowerInvariant();

            using (var stream = new FileStream(zipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                using (Stream m = archive.CreateEntry("Manifiesto.json").Open())
                    m.Write(manifestBytes, 0, manifestBytes.Length);
                byte[] dBytes = Encoding.ASCII.GetBytes(digestHex);
                using (Stream d = archive.CreateEntry("Manifiesto.sha256").Open())
                    d.Write(dBytes, 0, dBytes.Length);
            }

            var store = new SaveProfileStore(Path.Combine(tempRoot, "Partidas"));
            bool rejectedMissingEntry = false;
            try
            {
                store.ImportSnapshot(fakeExe, zipPath);
            }
            catch (InvalidDataException)
            {
                rejectedMissingEntry = true;
            }
            if (!rejectedMissingEntry)
                throw new InvalidOperationException("ImportSnapshot no rechazó con InvalidDataException un paquete incompleto.");
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch (IOException) { }
        }
    }

    private static bool RunGalaxyShellCheck(GalaxyCheckContext context)
    {
        VerifySteamImport();
        ArcadeSearch.Verify();
        VerifyCoverCrop();
        VerifyWindowPlacement();
        VerifySessionWindowIdentity();
        VerifyArcadeAccessibility();
        VerifyLibraryChanges();
        VerifyMotorReplacement(Path.GetTempPath());
        LibraryUserState.VerifyRecovery(Path.GetTempPath());
        ArcadePrivateText.Verify();
        VerifySecurityAndPortabilityInvariants();
        VerifyPlayStats();
        VerifyResilience();
        VerifyGameFamilies();
        VerifySagas();
        VerifySoftwareDetection();

        List<Entry> games = context.GetGames();
        Entry[] playableGames = games.Where(x => !IsAuxiliaryContent(x) && !x.hidden).ToArray();
        if (playableGames.Length == 0)
        {
            if (context.Shelf.Entries.Count != 0 || context.Play.Enabled)
                throw new InvalidOperationException("La biblioteca vacía tiene una acción de juego activa.");
            File.WriteAllText(Path.Combine(Home, "COMPROBACION-INTERFAZ.txt"), "Biblioteca vacía comprobada.", Encoding.UTF8);
            return false;
        }
        if (context.Shelf.Entries.Count != playableGames.Where(x => !context.IsPairedDemo(x)).Select(GameGroupId).Distinct().Count())
        {
            throw new Exception("Biblioteca o portadas de prueba incompletas.");
        }
        context.Input.Text = "__sin_coincidencias__";
        if (context.Shelf.Entries.Count != 0 || context.Play.Enabled)
        {
            throw new Exception("Búsqueda vacía incorrecta.");
        }
        context.Input.Clear();
        context.SetMode(2);
        context.Render();
        if (context.Shelf.Entries.Count != 0)
        {
            throw new Exception("Favoritos no empieza vacío en la prueba.");
        }
        context.SetMode(0);
        context.Render();
        Entry firstPlayable = playableGames[0];
        context.SelectEntry(firstPlayable);
        context.ChangeFavorite();
        if (!context.Shelf.Cards.Where(card => GameGroupId(card.Game) == GameGroupId(firstPlayable)).All(card => card.Fav))
            throw new Exception("La tarjeta no muestra la estrella al marcar favorito.");
        context.SetMode(2);
        context.Render();
        if (context.Shelf.Entries.Count != 1 || GameGroupId(context.Shelf.Entries[0]) != GameGroupId(firstPlayable))
        {
            throw new Exception("Favoritos no filtra.");
        }
        context.ChangeFavorite();
        if (context.Shelf.Entries.Count != 0)
        {
            throw new Exception("Favorito no eliminado.");
        }
        context.SetMode(0);
        context.SetSourceFilter("Steam");
        context.Render();
        if (context.Shelf.Entries.Count != playableGames.Where(x => !context.IsPairedDemo(x) && Source(x) == "Steam").Select(GameGroupId).Distinct().Count())
        {
            throw new Exception("Plataformas laterales no filtran.");
        }
        context.SetSourceFilter(null);
        context.SetMode(5);
        context.Render();
        if (context.Shelf.Entries.Count != playableGames.Where(x => !x.ownedOnly && !context.IsPairedDemo(x) && context.States[x.id] != "Ruta comprobada").Select(GameGroupId).Distinct().Count())
        {
            throw new Exception("Por revisar no filtra.");
        }
        context.SetMode(0);
        context.Filter.SelectedIndex = 1;
        context.Render();
        if (context.Shelf.Entries.Count != playableGames.Where(x => !context.IsPairedDemo(x) && x.system == (string)context.Filter.SelectedItem).Select(GameGroupId).Distinct().Count())
        {
            throw new Exception("Filtro incorrecto.");
        }
        context.Filter.SelectedIndex = 0;
        context.Order.SelectedIndex = 1;
        context.Render();
        if (!context.Shelf.Entries.Select(x => x.id).SequenceEqual(playableGames.Where(x => !context.IsPairedDemo(x))
            .GroupBy(GameGroupId).Select(PreferEdition).OrderBy(SortTitle).Select(x => x.id)))
        {
            throw new Exception("Orden incorrecto.");
        }
        context.Order.SelectedIndex = 0;
        context.Render();
        context.SelectEntry(context.Shelf.Entries.First());
        string retainedId = context.GetSelected().id;
        string retainedSystem = context.GetSelected().system;
        string retainedWord = Searchable(context.GetSelected().title).Split(' ')[0];
        context.Filter.SelectedItem = retainedSystem;
        context.Input.Text = retainedWord;
        string fixtureId = Guid.NewGuid().ToString("N");
        var added = new Entry
        {
            id = fixtureId, title = retainedWord + " recarga verificada",
            system = retainedSystem, engine = "Prueba", ownedOnly = true
        };
        context.ReplaceLibrary(games.Concat(new[] { added }).ToList());
        if (context.GetSelected()?.id != retainedId || context.Input.Text != retainedWord ||
            (string)context.Filter.SelectedItem != retainedSystem || !context.Shelf.Entries.Any(x => x.id == fixtureId))
            throw new InvalidOperationException("La recarga perdió la ficha, los filtros o los datos nuevos.");
        context.ReplaceLibrary(games.Where(x => x.id != fixtureId).ToList());
        context.Input.Clear();
        context.Filter.SelectedIndex = 0;
        string text3 = "Fichas indexadas=" + context.Shelf.Entries.Count + "; tarjetas activas=" + context.Shelf.Cards.Count()
            + "; " + LibraryShelf.VerifyVirtualLayout();
        File.WriteAllText(Path.Combine(Home, "COMPROBACION-INTERFAZ.txt"), text3 + "; filtros, búsqueda, favoritos, orden y lanzamientos desactivados durante la prueba.", Encoding.UTF8);
        return true;
    }

    private static void RunGalaxyRenderPreview(GalaxyCheckContext context)
    {
        Form f = context.Form;
        f.ShowInTaskbar = false;
        f.Opacity = 0.0;
        f.Show();
        Application.DoEvents();
        f.PerformLayout();
        context.MainPanel.PerformLayout();
        context.ContentPanel.PerformLayout();
        context.Render();
        Application.DoEvents();
        if (context.Shelf.Cards.Select((Poster c) => c.Size).Distinct().Count() != 1 ||
            context.Shelf.Cards.Any((Poster c) => c.Width > Px(170, Dpi(f))) ||
            context.Shelf.Cards.Any((Poster c) => context.IsPairedDemo(c.Game)))
        {
            throw new Exception("Cuadrícula compacta o demos incorrectas.");
        }
        if (GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(f.Handle)) < 1)
        {
            throw new Exception("Windows esta ampliando la ventana como bitmap.");
        }
        List<Entry> games = context.GetGames();
        if (GalaxyNames.Values.Any((string text4) => !games.Any((Entry x) => Source(x) == text4 && x.id.StartsWith("galaxy-"))))
        {
            throw new Exception("Falta alguna biblioteca de Galaxy.");
        }
        if (games.Any((Entry x) => x.id.StartsWith("galaxy-") && x.ownedOnly && Reason(x) == ""))
        {
            throw new Exception("Ficha de cuenta con lanzamiento indebido.");
        }
        if (context.Shelf.Cards.Any(card => card.Art != null && card.Art.Width * 3 != card.Art.Height * 2))
        {
            throw new Exception("Falta portada vertical.");
        }
        using (Bitmap bitmap = new Bitmap(context.MainPanel.Width, context.MainPanel.Height))
        {
            context.MainPanel.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            bitmap.Save(Path.Combine(Home, "Vista-bibliotecas-conectadas.png"));
        }
        context.SetMode(7);
        context.Render();
        if (context.Shelf.Entries.Count == 0 || context.Shelf.Cards.Any((Poster c) => !context.IsDemo(c.Game)))
        {
            throw new Exception("No se conservaron las demos en su sección.");
        }
        File.WriteAllText(
            Path.Combine(Home, "COMPROBACION-PLATAFORMAS.txt"),
            string.Concat(
                "DPI=", Dpi(f),
                "; awareness=", GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(f.Handle)),
                "; ventana=", f.ClientSize,
                "; panel=", context.MainPanel.Size,
                "; main=", context.ContentPanel.Bounds,
                "; pie=", context.FooterPanel.Bounds,
                "; tarjeta=", context.Shelf.Cards.First().Size,
                "; fuentes=", string.Join(", ", context.SourceNames.Select((string s) => s + "=" + games.Count((Entry g) => Source(g) == s))),
                "; demos que no duplican su juego base en la galería: ", games.Count(context.IsPairedDemo),
                "; todas las demos disponibles en su sección."),
            Encoding.UTF8);
        f.Hide();
    }
}
