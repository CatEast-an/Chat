using System.Drawing.Drawing2D;

namespace ChatClient.Theme;

/// <summary>
/// 自绘小图标（WinForms 下 Emoji 常显示为方框）
/// </summary>
public static class ChatIcons
{
    public static void DrawPaperclip(Graphics g, Rectangle bounds, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };

        var x = bounds.X + bounds.Width * 0.22f;
        var y = bounds.Y + bounds.Height * 0.12f;
        var w = bounds.Width * 0.45f;
        var h = bounds.Height * 0.76f;

        using var path = new GraphicsPath();
        path.AddArc(x, y, w, h * 0.55f, 180, 180);
        path.AddArc(x + w * 0.35f, y + h * 0.2f, w * 0.55f, h * 0.55f, 0, 180);
        g.DrawPath(pen, path);
    }

    public static void DrawCrown(Graphics g, Rectangle bounds, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var x = bounds.X;
        var y = bounds.Y;
        var w = bounds.Width;
        var h = bounds.Height;

        var baseY = y + h * 0.72f;
        var baseH = h * 0.22f;

        using var brush = new SolidBrush(color);
        g.FillRectangle(brush, x + w * 0.08f, baseY, w * 0.84f, baseH);

        var points = new[]
        {
            new PointF(x + w * 0.08f, baseY),
            new PointF(x + w * 0.22f, y + h * 0.35f),
            new PointF(x + w * 0.38f, baseY),
            new PointF(x + w * 0.50f, y + h * 0.12f),
            new PointF(x + w * 0.62f, baseY),
            new PointF(x + w * 0.78f, y + h * 0.35f),
            new PointF(x + w * 0.92f, baseY),
        };
        g.FillPolygon(brush, points);
    }

    public static void DrawCheckMark(Graphics g, Rectangle bounds, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var x = bounds.X;
        var y = bounds.Y;
        var w = bounds.Width;
        var h = bounds.Height;
        g.DrawLine(pen, x + w * 0.15f, y + h * 0.55f, x + w * 0.42f, y + h * 0.78f);
        g.DrawLine(pen, x + w * 0.42f, y + h * 0.78f, x + w * 0.88f, y + h * 0.22f);
    }
}
