using ChatClient.Theme;

namespace ChatClient.Controls;

/// <summary>
/// 群组列表项：显示群图标、名称和成员数
/// </summary>
public class GroupListItem : UserControl
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = "";
    public int OwnerId { get; set; }
    public string Remark { get; set; } = "";
    public string DisplayName => !string.IsNullOrWhiteSpace(Remark) ? Remark : GroupName;

    private int _memberCount;
    public int MemberCount
    {
        get => _memberCount;
        set { _memberCount = value; Invalidate(); }
    }

    public event Action<int, string>? DoubleClicked;  // groupId, displayName
    public event Action<GroupListItem>? RightClicked;

    public GroupListItem()
    {
        Height = 56;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        DoubleClick += (s, e) => DoubleClicked?.Invoke(GroupId, DisplayName);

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
        var countText = $"{MemberCount} 人";

        using var nameFont = new Font("微软雅黑", 10f);
        using var countFont = new Font("微软雅黑", 8f);
        using var nameBrush = new SolidBrush(theme.ForeColor);
        using var countBrush = new SolidBrush(Color.Gray);
        using var nameFormat = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Near };
        using var countFormat = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near };

        g.DrawString(DisplayName, nameFont, nameBrush, new RectangleF(12, 8, Width - 24, 22), nameFormat);
        g.DrawString(countText, countFont, countBrush, new RectangleF(12, 34, Width - 24, 14), countFormat);
    }
}
