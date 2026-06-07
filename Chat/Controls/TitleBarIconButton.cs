using ChatClient.Theme;
using System.Drawing.Drawing2D;

namespace ChatClient.Controls;

/// <summary>
/// 标题栏圆形图标按钮（自绘居中，避免 Guna2Button 裁切图标）
/// </summary>
public class TitleBarIconButton : UserControl
{
    public Color FillColor { get; set; } = Color.FromArgb(80, 255, 255, 255);
    public Color IconColor { get; set; } = Color.White;
    public TitleBarButtons.Kind IconKind { get; set; }

    private static readonly Font MarlettFont = new("Marlett", 10f);
    private static readonly Font Mdl2Font = new("Segoe MDL2 Assets", 11f);

    private bool _hover;

    public TitleBarIconButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Cursor = Cursors.Hand;
        TabStop = false;
        MouseEnter += (_, _) => { _hover = true; Invalidate(); };
        MouseLeave += (_, _) => { _hover = false; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var fill = _hover
            ? Color.FromArgb(Math.Min(FillColor.A + 45, 200), FillColor.R, FillColor.G, FillColor.B)
            : FillColor;
        using var bgBrush = new SolidBrush(fill);
        g.FillEllipse(bgBrush, 0, 0, Width - 1, Height - 1);

        if (IconKind == TitleBarButtons.Kind.Minimize)
        {
            // Marlett 的 minimize 字形本身靠下，改用手动画居中横线
            using var pen = new Pen(IconColor, 1.6f);
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            var y = Height / 2f;
            g.DrawLine(pen, Width * 0.28f, y, Width * 0.72f, y);
            return;
        }

        var (glyph, font) = GetGlyphAndFont();
        using var iconBrush = new SolidBrush(IconColor);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(glyph, font, iconBrush, new RectangleF(0, 0, Width, Height), format);
    }

    // Marlett 字体中 minimize/maximize/restore 对应字符 '0'/'1'/'2'（非 ASCII 码值 0/1/2）
    private (string glyph, Font font) GetGlyphAndFont() => IconKind switch
    {
        TitleBarButtons.Kind.Minimize => ("0", MarlettFont),
        TitleBarButtons.Kind.Maximize => ("1", MarlettFont),
        TitleBarButtons.Kind.Restore => ("2", MarlettFont),
        TitleBarButtons.Kind.Close => ("r", MarlettFont),
        TitleBarButtons.Kind.Theme => ("\uE793", Mdl2Font),
        _ => ("0", MarlettFont)
    };

    /// <summary>最大化/还原切换</summary>
    public void SetMaximized(bool maximized)
    {
        IconKind = maximized ? TitleBarButtons.Kind.Restore : TitleBarButtons.Kind.Maximize;
        Invalidate();
    }
}
