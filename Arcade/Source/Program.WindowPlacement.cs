using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class WindowPlacement
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string Monitor { get; set; }
        public bool Maximized { get; set; }
    }

    private static string WindowPlacementPath => Path.Combine(Home, "Ventana.json");

    private static Rectangle VisibleWindowBounds(Rectangle preferred, Rectangle area)
    {
        int width = Math.Max(1, Math.Min(area.Width, preferred.Width));
        int height = Math.Max(1, Math.Min(area.Height, preferred.Height));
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
            var saved = SteamJson().Deserialize<WindowPlacement>(json);
            if (saved == null || saved.Width <= 0 || saved.Height <= 0) return false;
            Screen target = Screen.AllScreens.FirstOrDefault(screen => screen.DeviceName == saved.Monitor);
            bool relocated = target == null;
            target ??= Screen.PrimaryScreen;
            Rectangle area = target.WorkingArea;
            var preferred = new Rectangle(saved.X, saved.Y, saved.Width, saved.Height);
            if (relocated)
                preferred.Location = new Point(area.Left + Math.Max(0, (area.Width - preferred.Width) / 2),
                    area.Top + Math.Max(0, (area.Height - preferred.Height) / 2));
            window.StartPosition = FormStartPosition.Manual;
            window.MinimumSize = new Size(Math.Min(window.MinimumSize.Width, area.Width), Math.Min(window.MinimumSize.Height, area.Height));
            window.Bounds = VisibleWindowBounds(preferred, area);
            if (saved.Maximized) window.WindowState = FormWindowState.Maximized;
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidOperationException || error is ArgumentException)
        {
            return false;
        }
    }

    private static void SaveWindowPlacement(Rectangle normalBounds, FormWindowState state)
    {
        var saved = new WindowPlacement
        {
            X = normalBounds.X, Y = normalBounds.Y,
            Width = normalBounds.Width, Height = normalBounds.Height,
            Monitor = Screen.FromRectangle(normalBounds).DeviceName,
            Maximized = state == FormWindowState.Maximized
        };
        LibraryUserState.Update(WindowPlacementPath, _ => SteamJson().Serialize(saved));
    }

    private static void VerifyWindowPlacement()
    {
        var area = new Rectangle(0, 0, 1280, 720);
        if (VisibleWindowBounds(new Rectangle(2000, -760, 1500, 750), area) != area ||
            VisibleWindowBounds(new Rectangle(-120, 450, 900, 500), area) != new Rectangle(0, 220, 900, 500))
            throw new InvalidOperationException("La ventana quedó fuera del monitor disponible.");
    }
}
