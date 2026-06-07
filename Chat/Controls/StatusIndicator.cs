using ChatClient.Theme;
using System.Drawing.Drawing2D;

namespace ChatClient.Controls;

/// <summary>
/// 在线状态指示：彩色圆点 + 文字（替代 Emoji，避免 WinForms 下无颜色）
/// </summary>
public class StatusIndicator : UserControl
{
    private bool _isOnline = true;

    public bool IsOnline
    {
        get => _isOnline;
        set { _isOnline = value; Invalidate(); }
    }

    /// <summary>深色背景上使用浅色文字（如主界面标题栏）</summary>
    public bool UseLightText { get; set; }

    public StatusIndicator()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Default;
        Font = new Font("微软雅黑", 8f);
        Size = new Size(52, 16);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var theme = ThemeManager.Current;
        var dotColor = IsOnline ? theme.OnlineDot : theme.OfflineDot;
        var text = IsOnline ? "在线" : "离线";
        var textColor = UseLightText
            ? Color.FromArgb(200, 255, 255, 255)
            : IsOnline ? theme.ForeColor : theme.OfflineDot;

        using var dotBrush = new SolidBrush(dotColor);
        g.FillEllipse(dotBrush, 0, 4, 8, 8);

        using var textBrush = new SolidBrush(textColor);
        g.DrawString(text, Font, textBrush, 12, 0);
    }
}
