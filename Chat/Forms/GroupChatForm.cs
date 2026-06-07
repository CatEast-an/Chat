using System.Text.Json;
using ChatClient.Controls;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 群聊窗体：群消息 + 成员侧边栏
/// </summary>
public class GroupChatForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private readonly int _groupId;
    private readonly string _groupName;
    private FlowLayoutPanel _msgPanel = null!;
    private FlowLayoutPanel _memberPanel = null!;
    private Guna2TextBox _txtInput = null!;
    private Panel _titleBar = null!;
    private Guna2Elipse _elipse = null!;
    private ToolTip _toolTip = null!;
    private bool _isLoadingHistory;
    private bool _isOwner;
    private readonly HashSet<string> _displayedKeys = new();

    public GroupChatForm(ChatClientService client, MessageDispatcher dispatcher, int groupId, string groupName)
    {
        _client = client;
        _dispatcher = dispatcher;
        _groupId = groupId;
        _groupName = groupName;

        InitializeUI();
        ThemeManager.ApplyToForm(this);
        LayoutHelper.BindScrollToBottomOnShown(this, _msgPanel);

        _dispatcher.GroupMemberListReceived += OnMemberList;
        _dispatcher.UserStatusChanged += OnUserStatusChanged;
        _dispatcher.GroupRemoved += OnGroupRemoved;
        _dispatcher.GroupListUpdated += OnGroupListUpdated;

        LoadHistory();
        _dispatcher.GroupMessageReceived += OnMessage;
        _ = LoadDataAsync();
    }

    private void OnUserStatusChanged(int userId, string nickname, bool isOnline)
    {
        _ = LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        await _client.SendAsync(nameof(MessageType.GroupMemberList),
            new GroupActionRequest { GroupId = _groupId });
    }

    private void InitializeUI()
    {
        Text = $"👥 {_groupName}";
        Size = new Size(750, 520);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(500, 350);
        FormBorderStyle = FormBorderStyle.None;
        Name = $"group_chat_{_groupId}";

        _elipse = new Guna2Elipse { BorderRadius = 10, TargetControl = this };
        _toolTip = new ToolTip();

        // 标题栏
        _titleBar = new Panel { Height = 45, Dock = DockStyle.Top, BackColor = ThemeManager.Current.Accent };
        _titleBar.Tag = "titlebar";
        var lblTitle = new Label { Text = $"👥 {_groupName}", Font = new Font("微软雅黑", 11f, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(15, 12) };

        var btnMin = TitleBarButtons.Create(TitleBarButtons.Kind.Minimize);
        btnMin.Top = 8;
        btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
        _toolTip.SetToolTip(btnMin, "最小化");
        var btnMax = TitleBarButtons.Create(TitleBarButtons.Kind.Maximize);
        btnMax.Top = 8;
        TitleBarButtons.WireMaximizeToggle(this, btnMax);
        _toolTip.SetToolTip(btnMax, "最大化/还原");
        var btnClose = TitleBarButtons.Create(TitleBarButtons.Kind.Close);
        btnClose.Top = 8;
        btnClose.Click += (s, e) => Close();
        _toolTip.SetToolTip(btnClose, "关闭");

        _titleBar.Controls.AddRange(new Control[] { lblTitle, btnMin, btnMax, btnClose });
        TitleBarButtons.BindRightAligned(_titleBar, 8, btnMin, btnMax, btnClose);
        LayoutHelper.BindTitleLabel(lblTitle, _titleBar, 130);

        // 消息区域
        _msgPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true,
            BackColor = ThemeManager.Current.MessageAreaBack,
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(10, 10, 20, 10)
        };
        _msgPanel.Tag = "message";
        LayoutHelper.BindMessageBubblePanel(_msgPanel);

        // 右侧成员面板
        _memberPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, Width = 180, AutoScroll = true,
            BackColor = ThemeManager.Current.PanelBack,
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(8)
        };
        _memberPanel.Tag = "content";
        var memberTitle = new Label
        {
            Text = "群成员",
            Font = new Font("微软雅黑", 10f, FontStyle.Bold),
            ForeColor = ThemeManager.Current.ForeColor,
            Height = 30,
            Width = LayoutHelper.GetFlowItemWidth(_memberPanel)
        };
        _memberPanel.Controls.Add(memberTitle);
        LayoutHelper.BindFlowItemWidth(_memberPanel, w =>
        {
            memberTitle.Width = w;
            foreach (Control c in _memberPanel.Controls)
            {
                if (c is MemberListItem)
                    c.Width = w;
            }
        });

        // 底部输入栏
        var inputPanel = new Panel { Height = 60, Dock = DockStyle.Bottom, BackColor = ThemeManager.Current.PanelBack };
        _txtInput = new Guna2TextBox { PlaceholderText = "输入消息...", Location = new Point(10, 10), Width = 400, Height = 36, BorderRadius = 8, Font = new Font("微软雅黑", 10f) };
        _txtInput.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        _txtInput.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) SendMessage(); };
        var btnSend = new Guna2Button { Text = "发送", Width = 70, Height = 36, BorderRadius = 8, FillColor = ThemeManager.Current.Accent, ForeColor = Color.White, Font = new Font("微软雅黑", 10f), Cursor = Cursors.Hand };
        _toolTip.SetToolTip(btnSend, "发送消息");
        btnSend.Click += (s, e) => SendMessage();

        inputPanel.Controls.AddRange(new Control[] { _txtInput, btnSend });
        LayoutHelper.LayoutInputBar(inputPanel, _txtInput, btnSend);

        var splitPanel = new Panel { Dock = DockStyle.Fill };
        LayoutHelper.AddDocked(splitPanel, _msgPanel, _memberPanel);

        LayoutHelper.AddDocked(this, splitPanel, inputPanel, _titleBar);
        LayoutHelper.EnableFormDrag(this, _titleBar);
    }

    private void LoadHistory()
    {
        _isLoadingHistory = true;
        try
        {
            _displayedKeys.Clear();
            var history = _dispatcher.GetHistory($"group_{_groupId}");
            foreach (var item in history)
                AddBubble(item.SenderId == _client.UserId, item.SenderName, item.Content, item.Timestamp, item.SenderId);
            ScrollToBottom();
        }
        finally
        {
            _isLoadingHistory = false;
        }
    }

    /// <summary>离线消息写入本地库后刷新显示</summary>
    public void ReloadHistory()
    {
        if (InvokeRequired)
        {
            BeginInvoke(ReloadHistory);
            return;
        }
        _msgPanel.Controls.Clear();
        LoadHistory();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ReloadHistory();
    }

    private static string MessageKey(int senderId, string content, string timestamp) =>
        $"{senderId}|{timestamp}|{content}";

    private void OnMemberList(GroupMemberListModel list)
    {
        if (list.GroupId != _groupId) return;
        this.BeginInvoke(() =>
        {
            while (_memberPanel.Controls.Count > 1)
                _memberPanel.Controls.RemoveAt(1);

            _isOwner = list.Members.Any(m => m.UserId == _client.UserId && m.Role == "Owner");

            foreach (var member in list.Members)
            {
                var item = new MemberListItem
                {
                    UserId = member.UserId,
                    Nickname = member.Nickname,
                    Role = member.Role,
                    IsOnline = member.IsOnline,
                    IsOwner = member.Role == "Owner",
                    Width = LayoutHelper.GetFlowItemWidth(_memberPanel)
                };
                if (_isOwner && member.UserId != _client.UserId && member.Role != "Owner")
                    item.RightClicked += ShowMemberContextMenu;
                _memberPanel.Controls.Add(item);
            }
        });
    }

    private void ShowMemberContextMenu(MemberListItem item)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("踢出群组", null, async (s, e) => await KickMemberAsync(item));
        menu.Show(item, item.PointToClient(Cursor.Position));
    }

    private async Task KickMemberAsync(MemberListItem item)
    {
        var result = MessageBox.Show(
            $"确定要将「{item.Nickname}」移出群组吗？",
            "踢出成员", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (result != DialogResult.Yes) return;

        await _client.SendAsync(nameof(MessageType.KickMember), new GroupActionRequest
        {
            GroupId = _groupId,
            TargetUserId = item.UserId
        });
    }

    private void OnGroupRemoved(int groupId, string reason)
    {
        if (groupId != _groupId) return;
        BeginInvoke(() =>
        {
            if (!string.IsNullOrWhiteSpace(reason))
                MessageBox.Show(reason, "群组通知", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        });
    }

    private void OnGroupListUpdated(List<GroupModel> groups)
    {
        BeginInvoke(() =>
        {
            if (groups.All(g => g.Id != _groupId))
            {
                MessageBox.Show("你已不在该群组中。", "群组通知", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
        });
    }

    private void OnMessage(int groupId, int fromUserId, string fromName, string content, string timestamp)
    {
        if (groupId != _groupId || _isLoadingHistory) return;
        this.BeginInvoke(() =>
        {
            AddBubble(fromUserId == _client.UserId, fromName, content, timestamp, fromUserId);
            ScrollToBottom();
        });
    }

    private async void SendMessage()
    {
        var text = _txtInput.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        await _client.SendAsync(nameof(MessageType.SendGroupMessage), new ChatMessageModel
        {
            Content = text, ToGroupId = _groupId, ChatType = "Group"
        });
        _txtInput.Text = "";
    }

    private void AddBubble(bool isSelf, string sender, string text, string time, int senderId)
    {
        var key = MessageKey(senderId, text, time);
        if (!_displayedKeys.Add(key)) return;

        var timeStr = ChatTimeHelper.FormatDisplayTime(time);
        var bubbleWidth = LayoutHelper.GetFlowItemWidth(_msgPanel);
        var bubble = new ChatBubble
        {
            IsSelf = isSelf, SenderName = sender, MessageText = text, TimeStr = timeStr,
            Width = bubbleWidth
        };
        bubble.Height = bubble.GetPreferredSize(new Size(bubbleWidth, 0)).Height;
        _msgPanel.Controls.Add(bubble);
    }

    private void ScrollToBottom() => LayoutHelper.ScrollPanelToBottom(_msgPanel);

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _dispatcher.GroupMessageReceived -= OnMessage;
        _dispatcher.GroupMemberListReceived -= OnMemberList;
        _dispatcher.UserStatusChanged -= OnUserStatusChanged;
        _dispatcher.GroupRemoved -= OnGroupRemoved;
        _dispatcher.GroupListUpdated -= OnGroupListUpdated;
        base.OnFormClosed(e);
    }
}
