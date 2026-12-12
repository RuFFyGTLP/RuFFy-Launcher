using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal static class ArcadeIcons
{
    internal static bool Draw(Graphics graphics, string key, Rectangle bounds, Color ink)
    {
        switch (key)
        {
            case "play": case "star": case "star-filled": case "settings": case "filter":
            case "platforms": case "diagnostic": case "sofa": case "library": case "installed":
            case "emulator": case "pc": case "review": case "owned": case "demo": case "recent":
            case "collections": case "queue": case "group": case "actions": case "list": case "grid":
            case "search-clear": case "search": case "chevron": case "chevron-up": case "menu": case "back":
                break;
            default:
                return false;
        }

        int side = Math.Min(bounds.Width, bounds.Height);
        if (side <= 0) return true;
        float scale = side / 24f;
        GraphicsState drawingState = graphics.Save();
        try
        {
            graphics.TranslateTransform(bounds.Left + (bounds.Width - side) / 2f, bounds.Top + (bounds.Height - side) / 2f);
            graphics.ScaleTransform(scale, scale);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(ink, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var fill = new SolidBrush(ink);

            void Line(float x1, float y1, float x2, float y2) => graphics.DrawLine(pen, x1, y1, x2, y2);
            void Path(params float[] coordinates)
            {
                var points = new PointF[coordinates.Length / 2];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new PointF(coordinates[2 * i], coordinates[2 * i + 1]);
                graphics.DrawLines(pen, points);
            }
            void Box(float x, float y, float width, float height, float radius = 1.6f)
            {
                using var outline = new GraphicsPath();
                float d = radius * 2;
                outline.AddArc(x, y, d, d, 180, 90);
                outline.AddArc(x + width - d, y, d, d, 270, 90);
                outline.AddArc(x + width - d, y + height - d, d, d, 0, 90);
                outline.AddArc(x, y + height - d, d, d, 90, 90);
                outline.CloseFigure();
                graphics.DrawPath(pen, outline);
            }
            void Circle(float x, float y, float radius) =>
                graphics.DrawEllipse(pen, x - radius, y - radius, radius * 2, radius * 2);
            void Dot(float x, float y) => graphics.FillEllipse(fill, x - 1, y - 1, 2, 2);
            void Play(float x, float y, float width, float height) =>
                graphics.FillPolygon(fill, new[] { new PointF(x, y), new PointF(x + width, y + height / 2), new PointF(x, y + height) });
            void Check(float x, float y) => Path(x, y, x + 2.7f, y + 2.7f, x + 7.3f, y - 2f);

            switch (key)
            {
                case "play":
                    Play(7, 4, 13, 16);
                    break;
                case "star":
                case "star-filled":
                    PointF[] star = RadialOutline(10, i => i % 2 == 0 ? 9.3f : 4.4f);
                    if (key == "star-filled") graphics.FillPolygon(fill, star);
                    else graphics.DrawPolygon(pen, star);
                    break;
                case "settings":
                    graphics.DrawPolygon(pen, RadialOutline(32, i => i % 4 == 0 || i % 4 == 3 ? 7.2f : 9.4f));
                    Circle(12, 12, 3.2f);
                    break;
                case "filter":
                    Path(3, 5, 21, 5, 15, 11.8f, 15, 18, 9.5f, 20, 9.5f, 11.8f, 3, 5);
                    break;
                case "platforms":
                    Box(3, 4.5f, 15, 10.5f);
                    Path(7, 18, 13, 18, 13, 15);
                    Box(16, 11, 5, 9);
                    Line(18, 17.5f, 19, 17.5f);
                    break;
                case "diagnostic":
                    Circle(12, 12, 9);
                    Path(5, 12, 8.5f, 12, 10.6f, 8, 13.1f, 16, 15.1f, 12, 19, 12);
                    break;
                case "sofa":
                    Box(3, 11, 18, 6);
                    Path(5.5f, 11, 5.5f, 7.5f, 8, 5.5f, 16, 5.5f, 18.5f, 7.5f, 18.5f, 11);
                    Line(6, 17, 6, 20);
                    Line(18, 17, 18, 20);
                    break;
                case "library":
                    Path(4, 20, 4, 4, 9, 4, 9, 20, 4, 20);
                    Path(9, 20, 9, 4, 13, 4, 13, 20, 9, 20);
                    Path(14, 5.5f, 18, 4.7f, 21.2f, 18.9f, 17, 19.8f, 14, 5.5f);
                    break;
                case "installed":
                    Path(4, 13, 4, 19, 20, 19, 20, 13);
                    Line(12, 4, 12, 14);
                    Path(8.5f, 10.5f, 12, 14, 15.5f, 10.5f);
                    break;
                case "emulator":
                    using (var outline = new GraphicsPath())
                    {
                        outline.StartFigure();
                        outline.AddBezier(6, 7, 2, 7, 2, 15, 3, 17);
                        outline.AddBezier(3, 17, 4.5f, 21, 8, 15, 9, 15);
                        outline.AddLine(9, 15, 15, 15);
                        outline.AddBezier(15, 15, 16, 15, 19.5f, 21, 21, 17);
                        outline.AddBezier(21, 17, 22, 15, 22, 7, 18, 7);
                        outline.CloseFigure();
                        graphics.DrawPath(pen, outline);
                    }
                    Line(6, 11, 10, 11);
                    Line(8, 9, 8, 13);
                    Dot(16, 11);
                    Dot(18.5f, 12.5f);
                    break;
                case "pc":
                    Box(3.5f, 4.5f, 17, 12);
                    Line(12, 16.5f, 12, 20);
                    Line(8, 20, 16, 20);
                    break;
                case "review":
                    Path(12, 3, 21, 19.5f, 3, 19.5f, 12, 3);
                    Line(12, 9, 12, 13);
                    Dot(12, 16.3f);
                    break;
                case "owned":
                    Box(4, 8, 16, 12);
                    graphics.DrawArc(pen, 8.5f, 4, 7, 8, 180, 180);
                    Check(8.5f, 13.5f);
                    break;
                case "demo":
                    Box(4, 5, 16, 14);
                    Play(10, 8.5f, 5, 7);
                    break;
                case "recent":
                    graphics.DrawArc(pen, 4, 4, 16, 16, 220, 320);
                    Path(3.5f, 4.5f, 3.5f, 9, 8, 9);
                    Path(12, 7.5f, 12, 12, 15, 14);
                    break;
                case "collections":
                    Path(4, 16, 4, 5, 16, 5);
                    Box(7, 8, 13, 11);
                    Line(10, 12, 17, 12);
                    Line(10, 15, 15, 15);
                    break;
                case "queue":
                    Line(4, 6.5f, 20, 6.5f);
                    Line(4, 11.5f, 20, 11.5f);
                    Line(4, 16.5f, 12, 16.5f);
                    Play(16, 14, 4.5f, 5);
                    break;
                case "group":
                    Box(9, 3, 6, 5, 1);
                    Path(12, 8, 12, 12, 6, 12, 6, 15);
                    Path(12, 12, 18, 12, 18, 15);
                    Box(3, 15, 6, 5, 1);
                    Box(15, 15, 6, 5, 1);
                    break;
                case "actions":
                    Dot(5, 12);
                    Dot(12, 12);
                    Dot(19, 12);
                    break;
                case "list":
                    for (int y = 6; y <= 18; y += 6)
                    {
                        Dot(5, y);
                        Line(9, y, 20, y);
                    }
                    break;
                case "grid":
                    for (int y = 4; y <= 14; y += 10)
                        for (int x = 4; x <= 14; x += 10)
                            Box(x, y, 6, 6, 1.1f);
                    break;
                case "search":
                    graphics.DrawEllipse(pen, 4, 4, 11, 11);
                    graphics.DrawLine(pen, 13, 13, 20, 20);
                    break;
                case "chevron":
                case "chevron-up":
                    int tip = key == "chevron" ? 15 : 9;
                    int ends = 24 - tip;
                    graphics.DrawLines(pen, new[] { new Point(6, ends), new Point(12, tip), new Point(18, ends) });
                    break;
                case "search-clear":
                    Line(6.5f, 6.5f, 17.5f, 17.5f);
                    Line(17.5f, 6.5f, 6.5f, 17.5f);
                    break;
                case "menu":
                    Line(4.5f, 6, 19.5f, 6);
                    Line(4.5f, 12, 19.5f, 12);
                    Line(4.5f, 18, 19.5f, 18);
                    break;
                case "back":
                    Path(11, 5.5f, 4.5f, 12, 11, 18.5f);
                    Line(4.5f, 12, 20, 12);
                    break;
            }
        }
        finally
        {
            graphics.Restore(drawingState);
        }
        return true;
    }

    private static PointF[] RadialOutline(int count, Func<int, float> radius)
    {
        var points = new PointF[count];
        for (int i = 0; i < points.Length; i++)
        {
            double angle = 2 * Math.PI * i / points.Length - Math.PI / 2;
            points[i] = new PointF(12 + (float)Math.Cos(angle) * radius(i), 12 + (float)Math.Sin(angle) * radius(i));
        }
        return points;
    }
}
