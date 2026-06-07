using ChatClient.Theme;

namespace ChatClient.Controls;

/// <summary>
/// 群成员列表项：彩色在线圆点 + 昵称（与主窗口好友列表样式一致）
/// </summary>
public class MemberListItem : UserControl
{
    public int UserId { get; set; }
    public string Nickname { get; set; } = "";
    public string Role { get; set; } = "Member";

    public event Action<MemberListItem>? RightClicked;

    private bool _isOnline;
    public bool IsOnline
    {
        get => _isOnline;
        set { _isOnline = value; Invalidate(); }
    }

    private bool _isOwner;
    public bool IsOwner
    {
        get => _isOwner;
        set { _isOwner = value; Invalidate(); }
    }

    public MemberListItem()
    {
        Height = 25;
        DoubleBuffered = true;
        Cursor = Cursors.Default;

        MouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right)
                RightClicked?.Invoke(this);
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var theme = ThemeManager.Current;
        var dotColor = IsOnline ? theme.OnlineDot : theme.OfflineDot;
        var textColor = IsOnline ? theme.ForeColor : theme.OfflineDot;

        using var dotBrush = new SolidBrush(dotColor);
        g.FillEllipse(dotBrush, 2, 8, 8, 8);

        using var font = new Font("微软雅黑", 9f);
        using var brush = new SolidBrush(textColor);
        const int crownSize = 12;
        var crownReserve = IsOwner ? crownSize + 4 : 0;
        var textRect = new RectangleF(16, 4, Math.Max(20, Width - 16 - crownReserve), Height - 8);
        using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center };
        g.DrawString(Nickname, font, brush, textRect, format);

        if (IsOwner)
        {
            var crownColor = Color.FromArgb(218, 165, 32);
            ChatIcons.DrawCrown(g, new Rectangle(Width - crownSize - 4, (Height - crownSize) / 2, crownSize, crownSize), crownColor);
        }
    }
}
