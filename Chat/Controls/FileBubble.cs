using ChatClient.Theme;
using System.Drawing.Drawing2D;

namespace ChatClient.Controls;

/// <summary>
/// 文件消息气泡：样式与 ChatBubble 一致，接收按钮自绘内嵌在气泡内
/// </summary>
public class FileBubble : UserControl
{
    public int TransferId { get; set; }
    public bool IsSelf { get; set; }
    public string SenderName { get; set; } = "";
    public string FileName { get; set; } = "";
    public long FileSize { get; set; }
    public string Status { get; set; } = "pending";
    public string TimeStr { get; set; } = "";

    public event Action<int>? ReceiveClicked;

    private static readonly Font NameFont = new("微软雅黑", 9f, FontStyle.Bold);
    private static readonly Font FileFont = new("微软雅黑", 10f);
    private static readonly Font TimeFont = new("微软雅黑", 7f);
    private static readonly Font StatusFont = new("微软雅黑", 8.5f);
    private static readonly Font BtnFont = new("微软雅黑", 9f);

    private const int PaddingH = 12;
    private const int PaddingV = 8;
    private const int CornerRadius = 12;
    private const int MaxBubbleWidth = 320;
    private const int ActionRowHeight = 30;
    private const int FileIconSize = 14;
    private const int FileIconGap = 4;
    private static readonly Size ReceiveBtnSize = new(72, 26);

    private Rectangle _bubbleRect;
    private Rectangle _receiveBtnRect;
    private string _fileLine = "";
    private string _statusLine = "";
    private bool _showReceiveButton;
    private bool _receiveEnabled = true;
    private string _receiveBtnText = "接收";
    private bool _receiveBtnHover;

    public FileBubble()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Margin = new Padding(0, 3, 0, 3);
        Cursor = Cursors.Default;
    }

    public void SetReceiving()
    {
        _receiveEnabled = false;
        _receiveBtnText = "接收中…";
        RefreshDisplay();
    }

    public void RefreshDisplay()
    {
        var sizeKb = FileSize > 0 ? Math.Max(1, FileSize / 1024) : 0;
        _fileLine = $"{FileName}  ({sizeKb} KB)";

        _showReceiveButton = false;
        _statusLine = "";

        if (IsSelf)
            _statusLine = Status == "peer_received" ? "对方已接收" : "已发送，等待对方接收";
        else if (Status == "received")
            _statusLine = "已接收";
        else if (Status == "pending")
            _showReceiveButton = true;

        Height = GetPreferredSize(new Size(Width, 0)).Height;
        LayoutBubble();
        Invalidate();
    }

    private void LayoutBubble()
    {
        using var g = CreateGraphics();
        var metrics = MeasureBubble(g);
        _bubbleRect = metrics.bubbleRect;
        _receiveBtnRect = metrics.receiveBtnRect;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_showReceiveButton) return;
        var hover = _receiveBtnRect.Contains(e.Location);
        if (hover != _receiveBtnHover)
        {
            _receiveBtnHover = hover;
            Cursor = hover && _receiveEnabled ? Cursors.Hand : Cursors.Default;
            Invalidate(_receiveBtnRect);
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_receiveBtnHover)
        {
            _receiveBtnHover = false;
            Cursor = Cursors.Default;
            Invalidate(_receiveBtnRect);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (_showReceiveButton && _receiveEnabled && _receiveBtnRect.Contains(e.Location))
            ReceiveClicked?.Invoke(TransferId);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var theme = ThemeManager.Current;
        BackColor = theme.MessageAreaBack;
        using (var areaBrush = new SolidBrush(theme.MessageAreaBack))
            g.FillRectangle(areaBrush, ClientRectangle);

        var bubbleColor = IsSelf ? theme.BubbleSelf : theme.BubbleOther;
        var textColor = IsSelf ? theme.BubbleSelfText : theme.BubbleOtherText;

        var metrics = MeasureBubble(g);
        _bubbleRect = metrics.bubbleRect;
        _receiveBtnRect = metrics.receiveBtnRect;

        using var bgBrush = new SolidBrush(bubbleColor);
        using var path = GetRoundedRect(_bubbleRect, CornerRadius);
        g.FillPath(bgBrush, path);

        using var nameBrush = new SolidBrush(textColor);
        using var fileBrush = new SolidBrush(textColor);
        using var timeBrush = new SolidBrush(Color.FromArgb(180, textColor));
        using var statusBrush = new SolidBrush(Color.FromArgb(IsSelf ? 220 : 160, textColor));

        var x = _bubbleRect.X + PaddingH;
        var y = _bubbleRect.Y + PaddingV;

        g.DrawString(SenderName, NameFont, nameBrush, x, y);
        g.DrawString(TimeStr, TimeFont, timeBrush,
            _bubbleRect.Right - PaddingH - g.MeasureString(TimeStr, TimeFont).Width,
            y + 2);

        y += NameFont.Height + 4;
        var fileIconY = y + (FileFont.Height - FileIconSize) / 2;
        ChatIcons.DrawPaperclip(g, new Rectangle(x, fileIconY, FileIconSize, FileIconSize), textColor);
        var fileTextX = x + FileIconSize + FileIconGap;
        g.DrawString(_fileLine, FileFont, fileBrush,
            new RectangleF(fileTextX, y, _bubbleRect.Right - PaddingH - fileTextX, FileFont.Height + 6));

        if (_showReceiveButton)
            PaintReceiveButton(g, bubbleColor, theme);

        if (!_showReceiveButton && !string.IsNullOrEmpty(_statusLine))
        {
            y = _bubbleRect.Bottom - PaddingV - StatusFont.Height;
            var statusX = x;
            if (_statusLine == "已接收")
            {
                ChatIcons.DrawCheckMark(g, new Rectangle(statusX, y, 12, StatusFont.Height), textColor);
                statusX += 14;
            }
            g.DrawString(_statusLine, StatusFont, statusBrush, statusX, y);
        }
    }

    private void PaintReceiveButton(Graphics g, Color bubbleColor, ThemeColors theme)
    {
        if (_receiveBtnRect.Width <= 0) return;

        using var btnPath = GetRoundedRect(_receiveBtnRect, 13);
        var fill = _receiveEnabled
            ? (_receiveBtnHover ? ControlPaint.Light(theme.Accent) : theme.Accent)
            : Color.FromArgb(140, theme.Accent);
        using var btnBrush = new SolidBrush(fill);
        g.FillPath(btnBrush, btnPath);

        using var textBrush = new SolidBrush(Color.White);
        var textSize = g.MeasureString(_receiveBtnText, BtnFont);
        g.DrawString(_receiveBtnText, BtnFont, textBrush,
            _receiveBtnRect.X + (_receiveBtnRect.Width - textSize.Width) / 2,
            _receiveBtnRect.Y + (_receiveBtnRect.Height - textSize.Height) / 2);
    }

    public new Size GetPreferredSize(Size proposedSize)
    {
        using var g = CreateGraphics();
        var h = MeasureBubble(g).bubbleRect.Height + 8;
        return new Size(proposedSize.Width, h);
    }

    private (Rectangle bubbleRect, Rectangle receiveBtnRect) MeasureBubble(Graphics g)
    {
        var nameSize = g.MeasureString(SenderName, NameFont);
        var timeSize = g.MeasureString(TimeStr, TimeFont);
        var fileTextMax = MaxBubbleWidth - PaddingH * 2 - FileIconSize - FileIconGap;
        var fileSize = g.MeasureString(_fileLine, FileFont, fileTextMax);

        var contentWidth = Math.Max(nameSize.Width + timeSize.Width + 16, fileSize.Width + FileIconSize + FileIconGap + 10);
        if (_showReceiveButton)
            contentWidth = Math.Max(contentWidth, ReceiveBtnSize.Width + PaddingH * 2);
        else if (!string.IsNullOrEmpty(_statusLine))
            contentWidth = Math.Max(contentWidth, g.MeasureString(_statusLine, StatusFont).Width + 10);

        var bubbleWidth = (int)Math.Min(MaxBubbleWidth, Math.Max(160, contentWidth + PaddingH * 2));
        var bubbleHeight = PaddingV * 2 + nameSize.Height + 4 + fileSize.Height + 6;

        Rectangle receiveBtnRect = default;
        if (_showReceiveButton)
        {
            bubbleHeight += ActionRowHeight;
            receiveBtnRect = new Rectangle(
                0, 0, ReceiveBtnSize.Width, ReceiveBtnSize.Height);
        }
        else if (!string.IsNullOrEmpty(_statusLine))
            bubbleHeight += StatusFont.Height + 6;

        var x = IsSelf ? Math.Max(10, Width - bubbleWidth - 10) : 10;
        var y = 4;
        var bubbleRect = new Rectangle(x, y, bubbleWidth, (int)bubbleHeight);

        if (_showReceiveButton)
        {
            receiveBtnRect = new Rectangle(
                bubbleRect.Right - PaddingH - ReceiveBtnSize.Width,
                bubbleRect.Bottom - PaddingV - ReceiveBtnSize.Height,
                ReceiveBtnSize.Width, ReceiveBtnSize.Height);
        }

        return (bubbleRect, receiveBtnRect);
    }

    private static GraphicsPath GetRoundedRect(Rectangle rect, float r)
    {
        var path = new GraphicsPath();
        var x = rect.X;
        var y = rect.Y;
        var w = rect.Width;
        var h = rect.Height;
        var d = r * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
