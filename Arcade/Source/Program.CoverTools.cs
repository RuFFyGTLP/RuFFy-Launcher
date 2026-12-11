using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

internal partial class Program
{
    private static string ManualCoverDirectory => Path.Combine(Home, "Portadas-Manuales");

    private static string ManualCoverKey(string id)
    {
        using (SHA256 hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(id.ToUpperInvariant()))).Replace("-", "");
    }

    private static string ManualCoverPath(Entry entry) => Path.Combine(ManualCoverDirectory, ManualCoverKey(entry.id) + ".jpg");

    private static string CoverOrigin(Entry entry)
    {
        if (File.Exists(ManualCoverPath(entry))) return "Imagen elegida por el usuario";
        if (File.Exists(Path.Combine(Home, "Portadas-Verticales", entry.id + ".jpg")) ||
            File.Exists(Path.Combine(Home, "Portadas", entry.id + ".jpg"))) return "Portadas de Arcade";
        return ArtworkCandidates(entry).Skip(1).Any(File.Exists) ? "Archivos locales del juego o Steam" : "Sin portada";
    }

    private static Bitmap CropCover(Image source, int xPercent, int yPercent)
    {
        const int width = 600;
        const int height = 900;
        float ratio = (float)width / height;
        float sourceWidth = Math.Min(source.Width, source.Height * ratio);
        float sourceHeight = Math.Min(source.Height, source.Width / ratio);
        var sourceArea = new RectangleF(
            (source.Width - sourceWidth) * Math.Max(0, Math.Min(100, xPercent)) / 100f,
            (source.Height - sourceHeight) * Math.Max(0, Math.Min(100, yPercent)) / 100f, sourceWidth, sourceHeight);
        var result = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(result))
        {
            graphics.Clear(Color.FromArgb(25, 20, 33));
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(source, new Rectangle(0, 0, width, height), sourceArea, GraphicsUnit.Pixel);
        }
        return result;
    }

    private static void RenderManualCover(string path, Image bitmap)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            bitmap.Save(temporary, ImageFormat.Jpeg);
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static bool ShowCoverEditor(Form parent, Entry entry)
    {
        string target = ManualCoverPath(entry);
        using (var dialog = new Form
        {
            Text = "Portada · " + entry.title, StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(460, 555), MinimumSize = new Size(410, 485),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        })
        {
            Image source = null;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var view = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "Previsualización del recorte" };
            layout.Controls.Add(view, 0, 0);
            TrackBar Track(string caption, int row)
            {
                var panel = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill, AutoSize = true };
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                panel.Controls.Add(GLabel(caption, 9f, GInk), 0, 0);
                var slider = new TrackBar
                {
                    Minimum = 0, Maximum = 100, Value = 50, TickFrequency = 25,
                    Dock = DockStyle.Fill, AccessibleName = caption
                };
                panel.Controls.Add(slider, 1, 0);
                layout.Controls.Add(panel, 0, row);
                return slider;
            }
            TrackBar horizontal = Track("Horizontal", 1);
            TrackBar vertical = Track("Vertical", 2);
            var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            layout.Controls.Add(controls, 0, 3);
            var status = GLabel("", 9f, GFog);
            status.Dock = DockStyle.Fill;
            status.AutoSize = true;
            layout.Controls.Add(status, 0, 4);
            var save = GButton("Guardar recorte", true);
            save.Enabled = false;
            void Update(Image image)
            {
                Image old = view.Image;
                view.Image = image;
                old?.Dispose();
            }
            void Preview()
            {
                if (source != null) Update(CropCover(source, horizontal.Value, vertical.Value));
            }
            void Add(Button button, EventHandler handler)
            {
                button.AutoSize = true;
                button.MinimumSize = new Size(110, 31);
                button.Click += handler;
                controls.Controls.Add(button);
            }
            Add(GButton("Elegir imagen…"), (_, _) =>
            {
                if (!SelectFile(dialog, "Imagen local", "Imágenes (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp", out string path))
                    return;
                try
                {
                    if (new FileInfo(path).Length > 40L * 1024 * 1024)
                        throw new InvalidDataException("La imagen pesa más de 40 MiB.");
                    Image image = SafeLoad(path);
                    if (image == null)
                        throw new InvalidDataException("Windows no pudo abrir la imagen.");
                    source?.Dispose();
                    source = image;
                    Preview();
                    save.Enabled = true;
                }
                catch (Exception error) { status.Text = error.Message; }
            });
            Add(save, (_, _) =>
            {
                try { RenderManualCover(target, view.Image); dialog.DialogResult = DialogResult.OK; }
                catch (Exception error) { status.Text = error.Message; }
            });
            var reset = GButton("Volver al origen");
            reset.Enabled = File.Exists(target);
            Add(reset, (_, _) =>
            {
                try
                {
                    File.Move(target, target + ".retirada-" + Guid.NewGuid().ToString("N"));
                    dialog.DialogResult = DialogResult.OK;
                }
                catch (Exception error) { status.Text = error.Message; }
            });
            horizontal.ValueChanged += (_, _) => Preview();
            vertical.ValueChanged += (_, _) => Preview();
            try
            {
                Update(PortraitArt(entry));
                return dialog.ShowDialog(parent) == DialogResult.OK;
            }
            finally
            {
                Update(null);
                source?.Dispose();
            }
        }
    }

    private static void VerifyCoverCrop()
    {
        using var source = new Bitmap(600, 300);
        using (Graphics graphics = Graphics.FromImage(source))
        {
            graphics.Clear(Color.Blue);
            graphics.FillRectangle(Brushes.Red, 0, 0, 200, 300);
        }
        using Bitmap left = CropCover(source, 0, 50);
        using Bitmap right = CropCover(source, 100, 50);
        if (left.Size != new Size(600, 900) || left.GetPixel(300, 450).R != 255 || right.GetPixel(300, 450).B != 255)
            throw new InvalidOperationException("El recorte de portada no respetó el encuadre.");
    }
}
