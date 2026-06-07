using ChatClient.Services;
using ChatClient.Theme;
using System.Drawing.Drawing2D;

namespace ChatClient.Controls;

/// <summary>
/// 聊天气泡控件：区分自己/对方，圆角绘制
/// </summary>
public class ChatBubble : UserControl
{
    public bool IsSelf { get; set; }
    public string SenderName { get; set; } = "";
    public string MessageText { get; set; } = "";
    public string TimeStr { get; set; } = "";
    public string RawTimestamp { get; set; } = "";
    public string OriginalContent { get; set; } = "";
    public bool IsRecalled { get; set; }

    public event Action<ChatBubble, Point>? RightClicked;

    private static readonly Font NameFont = new("微软雅黑", 9f, FontStyle.Bold);
    private static readonly Font TextFont = new("微软雅黑", 10f);
    private static readonly Font TimeFont = new("微软雅黑", 7f);
    private static readonly Font RecallFont = new("微软雅黑", 9f, FontStyle.Italic);

    private const int PaddingH = 12;
    private const int PaddingV = 8;
    private const int CornerRadius = 12;
    private const int MaxWidth = 400;

    public ChatBubble()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Margin = new Padding(0, 3, 0, 3);
        Cursor = Cursors.Default;
    }

    public string GetCopyText()
    {
        if (IsRecalled && !string.IsNullOrEmpty(OriginalContent))
            return OriginalContent;
        return MessageText;
    }

    public void ApplyRecalled(bool isSelf)
    {
        IsRecalled = true;
        OriginalContent = string.IsNullOrEmpty(OriginalContent) ? MessageText : OriginalContent;
        MessageText = RecallMessageHelper.DisplayText(isSelf, SenderName);
        Height = GetPreferredSize(new Size(Width, 0)).Height;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right)
            RightClicked?.Invoke(this, e.Location);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

        if (IsRecalled)
        {
            PaintRecalled(g);
            return;
        }

        var theme = ThemeManager.Current;
        var bubbleColor = IsSelf ? theme.BubbleSelf : theme.BubbleOther;
        var textColor = IsSelf ? theme.BubbleSelfText : theme.BubbleOtherText;

        using var nameBrush = new SolidBrush(textColor);
        using var textBrush = new SolidBrush(textColor);
        using var timeBrush = new SolidBrush(Color.FromArgb(180, textColor));
        using var bgBrush = new SolidBrush(bubbleColor);

        var nameSize = g.MeasureString(SenderName, NameFont);
        var timeSize = g.MeasureString(TimeStr, TimeFont);

        var textSz = g.MeasureString(MessageText, TextFont, MaxWidth - PaddingH * 2);
        var textWidth = Math.Min(MaxWidth - PaddingH * 2, textSz.Width + 5);
        var textHeight = textSz.Height;

        var bubbleWidth = Math.Max(textWidth + PaddingH * 2, nameSize.Width + timeSize.Width + PaddingH * 2 + 10);
        bubbleWidth = Math.Max(bubbleWidth, 60);
        var bubbleHeight = nameSize.Height + textHeight + timeSize.Height + PaddingV * 2 + 8;

        var x = IsSelf ? Width - bubbleWidth - 10 : 10;
        var y = 4;

        using var path = GetRoundedRect(x, y, bubbleWidth, bubbleHeight, CornerRadius);
        g.FillPath(bgBrush, path);

        g.DrawString(SenderName, NameFont, nameBrush, x + PaddingH, y + PaddingV);
        g.DrawString(MessageText, TextFont, textBrush,
            new RectangleF(x + PaddingH, y + PaddingV + nameSize.Height + 2, textWidth, textHeight));
        g.DrawString(TimeStr, TimeFont, timeBrush,
            x + bubbleWidth - timeSize.Width - PaddingH, y + bubbleHeight - timeSize.Height - PaddingV);
    }

    private void PaintRecalled(Graphics g)
    {
        var theme = ThemeManager.Current;
        var textColor = Color.FromArgb(140, theme.ForeColor);
        using var brush = new SolidBrush(textColor);
        var textSize = g.MeasureString(MessageText, RecallFont);
        var x = IsSelf ? Width - textSize.Width - 10 : 10;
        g.DrawString(MessageText, RecallFont, brush, x, 8);
    }

    public new Size GetPreferredSize(Size proposedSize)
    {
        if (IsRecalled)
        {
            using var g = CreateGraphics();
            var textSize = g.MeasureString(MessageText, RecallFont);
            return new Size(proposedSize.Width, (int)textSize.Height + 16);
        }

        using var gfx = CreateGraphics();
        var nameSize = gfx.MeasureString(SenderName, NameFont);
        var timeSize = gfx.MeasureString(TimeStr, TimeFont);
        var textSz = gfx.MeasureString(MessageText, TextFont, MaxWidth - PaddingH * 2);
        var textWidth = Math.Min(MaxWidth - PaddingH * 2, textSz.Width + 5);

        var bubbleWidth = Math.Max(textWidth + PaddingH * 2, nameSize.Width + timeSize.Width + PaddingH * 2 + 10);
        bubbleWidth = Math.Max(bubbleWidth, 60);
        var bubbleHeight = nameSize.Height + textSz.Height + timeSize.Height + PaddingV * 2 + 8;

        return new Size(proposedSize.Width, (int)bubbleHeight + 8);
    }

    private static GraphicsPath GetRoundedRect(float x, float y, float w, float h, float r)
    {
        var path = new GraphicsPath();
        var d = r * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
