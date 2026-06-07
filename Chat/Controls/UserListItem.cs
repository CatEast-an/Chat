using ChatClient.Theme;

namespace ChatClient.Controls;

/// <summary>
/// 用户列表项：显示在线状态圆点和用户名
/// </summary>
public class UserListItem : UserControl
{
    public int UserId { get; set; }
    public string UserName { get; set; } = "";
    public string Remark { get; set; } = "";
    public string DisplayName => !string.IsNullOrWhiteSpace(Remark) ? Remark : UserName;

    private bool _isOnline;
    public bool IsOnline
    {
        get => _isOnline;
        set { _isOnline = value; Invalidate(); }
    }

    public event Action<int, string>? DoubleClicked;  // userId, displayName
    public event Action<UserListItem>? RightClicked;

    public UserListItem()
    {
        Height = 48;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        DoubleClick += (s, e) => DoubleClicked?.Invoke(UserId, DisplayName);

        MouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right)
                RightClicked?.Invoke(this);
        };

        MouseEnter += (s, e) => BackColor = ThemeManager.Current.InputBack;
        MouseLeave += (s, e) => BackColor = Color.Transparent;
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
        g.FillEllipse(dotBrush, 12, 17, 10, 10);

        using var font = new Font("微软雅黑", 10f);
        using var brush = new SolidBrush(textColor);
        var textRect = new RectangleF(34, 12, Math.Max(20, Width - 44), Height - 16);
        using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center };
        g.DrawString(DisplayName, font, brush, textRect, format);
    }
}
