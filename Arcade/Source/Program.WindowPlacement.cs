using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WindowDisplay = (System.Drawing.Rectangle Bounds, System.Drawing.Rectangle Work, bool Primary);

internal partial class Program
{
    private sealed class WindowPlacement
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string Monitor { get; set; }
        public int? WorkLeft { get; set; }
        public int? WorkTop { get; set; }
        public bool Maximized { get; set; }
    }

    private static string WindowPlacementPath => Path.Combine(Home, "Ventana.json");

    private static Rectangle VisibleWindowBounds(Rectangle preferred, Rectangle area, Size minimum = default, bool center = false)
    {
        int width = Math.Max(1, Math.Min(area.Width, Math.Max(preferred.Width, minimum.Width)));
        int height = Math.Max(1, Math.Min(area.Height, Math.Max(preferred.Height, minimum.Height)));
        if (center)
            return new Rectangle(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
        int x = Math.Max(area.Left, Math.Min(area.Right - width, preferred.X));
        int y = Math.Max(area.Top, Math.Min(area.Bottom - height, preferred.Y));
        return new Rectangle(x, y, width, height);
    }

    private static bool RestoreWindowPlacement(Form window)
    {
        try
        {
            string json = LibraryUserState.Read(WindowPlacementPath);
            if (String.IsNullOrWhiteSpace(json)) return false;
            return ApplyWindowPlacement(window, SteamJson().Deserialize<WindowPlacement>(json));
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidOperationException || error is ArgumentException)
        {
            return false;
        }
    }

    private static bool ApplyWindowPlacement(Form window, WindowPlacement saved)
    {
        if (saved == null || saved.Width <= 0 || saved.Height <= 0) return false;
        Screen target = Screen.AllScreens.FirstOrDefault(screen =>
            String.Equals(screen.DeviceName, saved.Monitor, StringComparison.OrdinalIgnoreCase));
        Rectangle area = (target ?? Screen.PrimaryScreen).WorkingArea;
        int x = saved.X;
        int y = saved.Y;
        if (target != null && saved.WorkLeft.HasValue && saved.WorkTop.HasValue)
        {
            // Keep the offset within the same monitor if Windows has moved it in the layout.
            x = (int)Math.Max(Int32.MinValue, Math.Min(Int32.MaxValue, (long)x + area.Left - saved.WorkLeft.Value));
            y = (int)Math.Max(Int32.MinValue, Math.Min(Int32.MaxValue, (long)y + area.Top - saved.WorkTop.Value));
        }
        var preferred = new Rectangle(x, y, saved.Width, saved.Height);
        window.StartPosition = FormStartPosition.Manual;
        window.MinimumSize = new Size(Math.Min(window.MinimumSize.Width, area.Width), Math.Min(window.MinimumSize.Height, area.Height));
        window.Bounds = VisibleWindowBounds(preferred, area, window.MinimumSize, center: target == null);
        if (saved.Maximized) window.WindowState = FormWindowState.Maximized;
        return true;
    }

    private static void SaveWindowPlacement(Rectangle normalBounds, FormWindowState state)
    {
        Screen screen = Screen.FromRectangle(normalBounds);
        Rectangle work = screen.WorkingArea;
        var saved = new WindowPlacement
        {
            X = normalBounds.X, Y = normalBounds.Y,
            Width = normalBounds.Width, Height = normalBounds.Height,
            Monitor = screen.DeviceName, WorkLeft = work.Left, WorkTop = work.Top,
            Maximized = state == FormWindowState.Maximized
        };
        LibraryUserState.Update(WindowPlacementPath, _ => SteamJson().Serialize(saved));
    }

    private static WindowDisplay[] ReadWindowDisplays() => Screen.AllScreens
        .Select(screen => (screen.Bounds, screen.WorkingArea, screen.Primary))
        .Where(display => display.WorkingArea.Width > 0 && display.WorkingArea.Height > 0).ToArray();

    private static WindowDisplay DisplayForWindow(Rectangle bounds, WindowDisplay[] displays)
    {
        return displays.OrderByDescending(display =>
        {
            Rectangle overlap = Rectangle.Intersect(bounds, display.Bounds);
            return (long)overlap.Width * overlap.Height;
        }).ThenByDescending(display => display.Primary).First();
    }

    private static Rectangle BoundsAfterDisplayChange(Rectangle bounds, WindowDisplay[] displays, Size minimum)
    {
        WindowDisplay target = DisplayForWindow(bounds, displays);
        return VisibleWindowBounds(bounds, target.Work, minimum, center: !target.Bounds.IntersectsWith(bounds));
    }

    private static Timer WatchWindowDisplays(Form window, Action<WindowDisplay[]> onChanged, Func<WindowDisplay[]> readDisplays = null)
    {
        readDisplays ??= ReadWindowDisplays;
        WindowDisplay[] previous = readDisplays();
        var timer = new Timer { Interval = 1000 };
        timer.Tick += (_, _) =>
        {
            // Windows owns maximized and minimized geometry. Recheck after the user restores the window.
            if (window.WindowState != FormWindowState.Normal) return;
            WindowDisplay[] current = readDisplays();
            if (current.Length == 0 || current.SequenceEqual(previous)) return;
            previous = current;
            onChanged(current);
        };
        timer.Start();
        return timer;
    }

    private static void VerifyWindowPlacement()
    {
        var area = new Rectangle(0, 0, 1280, 720);
        if (VisibleWindowBounds(new Rectangle(2000, -760, 1500, 750), area) != area ||
            VisibleWindowBounds(new Rectangle(-120, 450, 900, 500), area) != new Rectangle(0, 220, 900, 500) ||
            VisibleWindowBounds(new Rectangle(1270, 710, 200, 150), area, new Size(750, 470)) != new Rectangle(530, 250, 750, 470))
            throw new InvalidOperationException("La ventana quedÃ³ fuera del monitor disponible.");

        Screen primary = Screen.PrimaryScreen;
        Rectangle work = primary.WorkingArea;
        var minimum = new Size(Math.Min(750, work.Width), Math.Min(470, work.Height));
        using var form = new Form { MinimumSize = minimum };
        var saved = new WindowPlacement
        {
            X = work.Right - 1, Y = work.Bottom - 1, Width = 200, Height = 150,
            Monitor = primary.DeviceName
        };
        if (!ApplyWindowPlacement(form, saved) || form.Bounds.Right != work.Right || form.Bounds.Bottom != work.Bottom ||
            !work.Contains(form.Bounds))
            throw new InvalidOperationException("El tamaÃ±o mÃ­nimo empujÃ³ la ventana fuera del monitor guardado.");

        saved.Width = minimum.Width;
        saved.Height = minimum.Height;
        saved.WorkLeft = work.Left - work.Width;
        saved.WorkTop = work.Top + work.Height;
        saved.X = saved.WorkLeft.Value + Math.Min(25, work.Width - minimum.Width);
        saved.Y = saved.WorkTop.Value + Math.Min(30, work.Height - minimum.Height);
        if (!ApplyWindowPlacement(form, saved) ||
            form.Left != work.Left + Math.Min(25, work.Width - minimum.Width) ||
            form.Top != work.Top + Math.Min(30, work.Height - minimum.Height) || !work.Contains(form.Bounds))
            throw new InvalidOperationException("Al reordenar monitores, se perdió el desplazamiento del monitor guardado.");

        saved.Monitor = "RuFFy-Monitor-Ausente";
        if (!ApplyWindowPlacement(form, saved) || form.Left != work.Left + (work.Width - form.Width) / 2 ||
            form.Top != work.Top + (work.Height - form.Height) / 2 || !work.Contains(form.Bounds) || form.Visible)
            throw new InvalidOperationException("La ventana no se centrÃ³ en el monitor principal al faltar el guardado.");

        WindowDisplay primaryDisplay = (new Rectangle(0, 0, 1280, 760), area, true);
        WindowDisplay secondary = (new Rectangle(-1920, 0, 1920, 1080), new Rectangle(-1920, 0, 1920, 1040), false);
        Rectangle active = new Rectangle(-1800, 150, 1000, 800);
        if (BoundsAfterDisplayChange(active, new[] { primaryDisplay, secondary }, minimum) != active ||
            BoundsAfterDisplayChange(active, new[] { primaryDisplay }, minimum) != new Rectangle(140, 0, 1000, 720))
            throw new InvalidOperationException("Al retirar un monitor, la ventana abierta no se recolocÃ³ dentro del Ã¡rea utilizable.");
    }
}
