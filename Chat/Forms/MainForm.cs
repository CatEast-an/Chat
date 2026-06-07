using System.Text.Json;
using ChatClient.Controls;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 主窗体：好友列表、群列表、功能入口、系统托盘
/// </summary>
public class MainForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private FlowLayoutPanel _friendListPanel = null!;
    private FlowLayoutPanel _groupListPanel = null!;
    private Label _lblWelcome = null!;
    private StatusIndicator _statusIndicator = null!;
    private Label _lblFriendCount = null!;
    private Label _lblGroupCount = null!;
    private Panel _titleBar = null!;
    private Panel _btnPanel = null!;
    private Panel _sidebar = null!;
    private Panel _mainPanel = null!;
    private NotifyIcon? _notifyIcon;
    private ToolTip _toolTip = null!;
    private Dictionary<int, UserListItem> _friendControls = new();
    private Dictionary<int, GroupListItem> _groupControls = new();
    private Dictionary<int, GroupModel> _groupData = new();
    private bool _isClosing;
    private readonly HashSet<int> _shownPendingRequestIds = new();
    private Guna2Elipse _elipse = null!;

    public MainForm(ChatClientService client, MessageDispatcher dispatcher)
    {
        _client = client;
        _dispatcher = dispatcher;

        InitializeUI();
        ThemeManager.ApplyToForm(this);
        _dispatcher.SetMainForm(this);
        SetupEvents();
        SetupNotifyIcon();
        _dispatcher.FlushPendingOfflineMessages();

        _ = LoadInitialDataAsync();
    }

    private async Task LoadInitialDataAsync()
    {
        // 优先拉取离线消息，避免好友列表加载后用户打开聊天窗口时历史尚未写入
        await _client.SendAsync(nameof(MessageType.OfflineMessages), new { });
        await _client.SendAsync(nameof(MessageType.FriendList), new { });
        await _client.SendAsync(nameof(MessageType.GroupList), new { });
    }

    private void InitializeUI()
    {
        Text = $"Chat - {_client.Nickname}";
        Size = new Size(880, 640);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(560, 400);
        FormBorderStyle = FormBorderStyle.None;

        _elipse = new Guna2Elipse { BorderRadius = 12, TargetControl = this };
        _toolTip = new ToolTip();

        // === 顶部标题栏 ===
        _titleBar = new Panel { Height = 76, Dock = DockStyle.Top, BackColor = ThemeManager.Current.SidebarBack };
        _titleBar.Tag = "titlebar";

        var titleLeft = new TableLayoutPanel
        {
            ColumnCount = 1, RowCount = 2,
            Location = new Point(20, 12),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Left | AnchorStyles.Top
        };
        titleLeft.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titleLeft.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblTitle = new Label
        {
            Text = $"💬 Chat - {_client.Nickname}", Font = new Font("微软雅黑", 14f, FontStyle.Bold),
            ForeColor = Color.White, AutoSize = true, Margin = new Padding(0),
            AutoEllipsis = true, Dock = DockStyle.Fill
        };
        var welcomeRow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 4, 0, 0),
            WrapContents = false
        };
        _statusIndicator = new StatusIndicator { IsOnline = true, UseLightText = true, Margin = new Padding(0, 2, 4, 0) };
        _lblWelcome = new Label
        {
            Text = "",
            Font = new Font("微软雅黑", 9f),
            ForeColor = Color.FromArgb(180, 255, 255, 255),
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 0)
        };
        welcomeRow.Controls.Add(_statusIndicator);
        welcomeRow.Controls.Add(_lblWelcome);
        titleLeft.Controls.Add(lblTitle, 0, 0);
        titleLeft.Controls.Add(welcomeRow, 0, 1);

        // 窗口右侧按钮面板（锚定到右上角，跟随窗口大小变化）
        _btnPanel = new Panel
        {
            Width = 160, Height = 36,
            BackColor = Color.Transparent
        };

        var btnTheme = TitleBarButtons.Create(TitleBarButtons.Kind.Theme);
        _toolTip.SetToolTip(btnTheme, "切换亮色/暗色主题");
        btnTheme.Click += (s, e) => ThemeManager.ToggleTheme();

        var btnMin = TitleBarButtons.Create(TitleBarButtons.Kind.Minimize);
        _toolTip.SetToolTip(btnMin, "最小化");
        btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;

        var btnMax = TitleBarButtons.Create(TitleBarButtons.Kind.Maximize);
        _toolTip.SetToolTip(btnMax, "最大化/还原");
        TitleBarButtons.WireMaximizeToggle(this, btnMax);

        var btnClose = TitleBarButtons.Create(TitleBarButtons.Kind.Close);
        _toolTip.SetToolTip(btnClose, "关闭");
        btnClose.Click += (s, e) => { _isClosing = true; Application.Exit(); };

        _btnPanel.Controls.AddRange(new Control[] { btnTheme, btnMin, btnMax, btnClose });
        var panelWidth = TitleBarButtons.LayoutLeftToRight(_btnPanel, 0, btnTheme, btnMin, btnMax, btnClose);
        _btnPanel.Width = panelWidth;

        // 按钮面板位置：初始右对齐，Resize时跟随
        _btnPanel.Left = _titleBar.Width - _btnPanel.Width - 10;
        _btnPanel.Top = 12;
        _titleBar.Resize += (s, e) =>
        {
            _btnPanel.Left = _titleBar.Width - _btnPanel.Width - 10;
            var maxW = _titleBar.Width - _btnPanel.Width - 40;
            if (maxW < 80) maxW = 80;
            titleLeft.MaximumSize = new Size(maxW, 0);
            titleLeft.Width = maxW;
        };
        _titleBar.Controls.AddRange(new Control[] { titleLeft, _btnPanel });
        LayoutHelper.EnableFormDrag(this, _titleBar, titleLeft);

        // === 左侧边栏 ===
        _sidebar = new Panel { Width = 60, Dock = DockStyle.Left, BackColor = ThemeManager.Current.SidebarBack };
        _sidebar.Tag = "sidebar";

        var sidebarFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(10, 16, 10, 10),
            BackColor = Color.Transparent
        };

        var btnPrivate = CreateSidebarBtn("💬", "私聊（双击好友打开）");
        btnPrivate.Click += (s, e) => OpenPrivateChat();
        var btnGroup = CreateSidebarBtn("👥", "创建群组");
        btnGroup.Click += (s, e) => OpenCreateGroup();
        var btnPublic = CreateSidebarBtn("🌐", "公共聊天室");
        btnPublic.Click += (s, e) => OpenPublicChat();
        var btnAddFriend = CreateSidebarBtn("➕", "添加好友");
        btnAddFriend.Click += (s, e) => OpenAddFriend();
        var btnJoinGroup = CreateSidebarBtn("🔍", "搜索加入群组");
        btnJoinGroup.Click += (s, e) => OpenJoinGroup();

        sidebarFlow.Controls.AddRange(new Control[] { btnPrivate, btnGroup, btnPublic, btnAddFriend, btnJoinGroup });
        _sidebar.Controls.Add(sidebarFlow);

        // === 右侧主区域 ===
        _mainPanel = new Panel { Dock = DockStyle.Fill, BackColor = ThemeManager.Current.PanelBack, Padding = new Padding(10) };
        _mainPanel.Tag = "content";

        var friendHeader = LayoutHelper.CreateSectionHeader("👤 好友列表", out _lblFriendCount);

        // 好友列表（上半部分，固定高度）
        _friendListPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 240,
            AutoScroll = true, BackColor = ThemeManager.Current.PanelBack,
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = Padding.Empty
        };
        _friendListPanel.Tag = "content";

        // 分隔线
        var separator = new Panel { Height = 2, Dock = DockStyle.Top, BackColor = Color.FromArgb(180, 180, 180) };

        var groupHeader = LayoutHelper.CreateSectionHeader("👥 我的群组", out _lblGroupCount);

        // 群列表（填充剩余空间）
        _groupListPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true, BackColor = ThemeManager.Current.PanelBack,
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = Padding.Empty
        };
        _groupListPanel.Tag = "content";

        // Dock 添加顺序：Fill 最先加入，Top 最后加入（自上而下：好友头 → 好友列表 → 分隔线 → 群组头）
        LayoutHelper.AddDocked(_mainPanel, _groupListPanel, groupHeader, separator, _friendListPanel, friendHeader);

        LayoutHelper.BindFlowItemWidth(_friendListPanel, w =>
        {
            foreach (Control c in _friendListPanel.Controls)
                c.Width = w;
        });
        LayoutHelper.BindFlowItemWidth(_groupListPanel, w =>
        {
            foreach (Control c in _groupListPanel.Controls)
                c.Width = w;
        });

        LayoutHelper.AddDocked(this, _mainPanel, _sidebar, _titleBar);
    }

    private Guna2Button CreateSidebarBtn(string text, string tooltip)
    {
        var btn = new Guna2Button
        {
            Text = text, Width = 40, Height = 40, Margin = new Padding(0, 0, 0, 12),
            BorderRadius = 10, FillColor = Color.FromArgb(60, 255, 255, 255),
            Font = new Font("微软雅黑", 14f), Cursor = Cursors.Hand,
            HoverState = { FillColor = ThemeManager.Current.Accent }
        };
        _toolTip.SetToolTip(btn, tooltip);
        return btn;
    }

    private void SetupEvents()
    {
        _dispatcher.FriendListReceived += OnFriendListReceived;
        _dispatcher.UserStatusChanged += OnUserStatusChanged;
        _dispatcher.FriendRequestReceived += OnFriendRequestReceived;
        _dispatcher.GroupListUpdated += OnGroupListUpdated;
        _dispatcher.PrivateMessageReceived += OnPrivateMessageReceived;
        _dispatcher.GroupMessageReceived += OnGroupMessage;
        _dispatcher.OfflineMessagesReceived += OnOfflineMessages;
        _dispatcher.FileTransferRequestReceived += OnFileTransferRequest;
        _dispatcher.ForceLogoutReceived += OnForceLogout;
        _dispatcher.GroupRemoved += OnGroupRemoved;
        _client.Disconnected += OnServerDisconnected;
    }

    private void OnForceLogout(string message)
    {
        if (_isClosing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => OnForceLogout(message));
            return;
        }
        ShutdownClient(message);
    }

    private void OnServerDisconnected(object? sender, string message)
    {
        if (_isClosing) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => OnServerDisconnected(sender, message));
            return;
        }
        _statusIndicator.IsOnline = false;
        ShutdownClient("服务器已断开连接");
    }

    private void ShutdownClient(string message)
    {
        if (_isClosing) return;
        _isClosing = true;
        _client.Disconnected -= OnServerDisconnected;
        _statusIndicator.IsOnline = false;
        _client.Disconnect();
        MessageBox.Show(message, "连接已断开", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Application.Exit();
    }

    private void OnGroupRemoved(int groupId, string reason)
    {
        BeginInvoke(() =>
        {
            CloseGroupChatWindow(groupId);
            if (!string.IsNullOrWhiteSpace(reason))
                _notifyIcon?.ShowBalloonTip(3000, "群组通知", reason, ToolTipIcon.Info);
        });
    }

    // ==================== 事件处理 ====================

    private void OnFriendListReceived(FriendListModel list)
    {
        this.BeginInvoke(() =>
        {
            var newFriendIds = list.Friends.Select(f => f.Id).ToHashSet();
            foreach (var oldId in _friendControls.Keys.Where(id => !newFriendIds.Contains(id)).ToList())
            {
                if (Application.OpenForms[$"chat_user_{oldId}"] is Form chat)
                    chat.Close();
            }

            _friendListPanel.Controls.Clear();
            _friendControls.Clear();
            foreach (var friend in list.Friends)
            {
                AddFriendToList(friend);
            }
            _lblFriendCount.Text = $"({list.Friends.Count} 位好友)";
            ProcessPendingFriendRequests(list.PendingRequests);
        });
    }

    private void ProcessPendingFriendRequests(List<FriendRequestInfo> pending)
    {
        foreach (var req in pending)
        {
            if (req.RequestId <= 0 || !_shownPendingRequestIds.Add(req.RequestId)) continue;
            ShowFriendRequestDialog(req);
        }
    }

    private void AddFriendToList(UserModel user)
    {
        var item = new UserListItem
        {
            UserId = user.Id,
            UserName = user.Nickname,
            Remark = user.Remark,
            IsOnline = user.IsOnline,
            Width = LayoutHelper.GetFlowItemWidth(_friendListPanel)
        };
        item.DoubleClicked += (id, name) => OpenPrivateChat(id, name);
        item.RightClicked += ShowFriendContextMenu;
        _friendControls[user.Id] = item;
        _friendListPanel.Controls.Add(item);
    }

    private void ShowFriendContextMenu(UserListItem item)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("备注好友", null, async (s, e) => await RemarkFriendAsync(item));
        menu.Items.Add("删除聊天", null, (s, e) => ClearChatHistory(item));
        menu.Items.Add("删除好友", null, async (s, e) => await DeleteFriendAsync(item));
        menu.Show(item, item.PointToClient(Cursor.Position));
    }

    private void ClearChatHistory(UserListItem item)
    {
        var result = MessageBox.Show(
            $"确定要清空与「{item.DisplayName}」的聊天记录吗？\n\n此操作仅清除本机记录，不影响对方好友关系。",
            "删除聊天", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (result != DialogResult.Yes) return;

        _dispatcher.DeleteConversation($"user_{item.UserId}");

        var chatKey = $"chat_user_{item.UserId}";
        if (Application.OpenForms[chatKey] is PrivateChatForm chatForm)
            chatForm.ReloadHistory();
    }

    private async Task RemarkFriendAsync(UserListItem item)
    {
        var input = PromptInput("备注好友", "请输入备注名称：", item.Remark);
        if (input == null) return;

        await _client.SendAsync(nameof(MessageType.RemarkFriend), new FriendRequest
        {
            TargetUserId = item.UserId,
            Remark = input
        });
    }

    private async Task DeleteFriendAsync(UserListItem item)
    {
        var result = MessageBox.Show(
            $"确定要删除好友「{item.DisplayName}」吗？",
            "删除好友", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (result != DialogResult.Yes) return;

        await _client.SendAsync(nameof(MessageType.DeleteFriend), new FriendRequest
        {
            TargetUserId = item.UserId
        });

        var chatKey = $"chat_user_{item.UserId}";
        if (Application.OpenForms[chatKey] is Form chatForm)
            chatForm.Close();
    }

    private void OnUserStatusChanged(int userId, string nickname, bool isOnline)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => OnUserStatusChanged(userId, nickname, isOnline));
            return;
        }

        if (_friendControls.TryGetValue(userId, out var item))
        {
            item.IsOnline = isOnline;
            item.Invalidate();
        }
    }

    private void OnFriendRequestReceived(FriendRequestInfo info)
    {
        this.BeginInvoke(async () =>
        {
            var displayName = !string.IsNullOrWhiteSpace(info.FromNickname)
                ? info.FromNickname
                : info.FromUsername;
            var detail = !string.IsNullOrWhiteSpace(info.FromNickname) && info.FromNickname != info.FromUsername
                ? $"{info.FromNickname} (@{info.FromUsername})"
                : displayName;

            var result = MessageBox.Show(
                $"{detail} 请求添加你为好友\n\n是否接受？",
                "好友请求", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            await RespondFriendRequestAsync(info, result == DialogResult.Yes);
        });
    }

    private async Task RespondFriendRequestAsync(FriendRequestInfo info, bool accept)
    {
        if (info.RequestId > 0)
            _shownPendingRequestIds.Add(info.RequestId);

        await _client.SendAsync(new MessageEnvelope
        {
            Type = nameof(MessageType.FriendRequestResponse),
            Payload = JsonSerializer.SerializeToElement(new
            {
                requestId = info.RequestId,
                fromUserId = info.FromUserId,
                accept
            })
        });

        if (!accept)
            LayoutHelper.ShowPrompt(this, "已拒绝好友请求");
    }

    private void ShowFriendRequestDialog(FriendRequestInfo info)
    {
        var displayName = !string.IsNullOrWhiteSpace(info.FromNickname)
            ? info.FromNickname
            : info.FromUsername;
        var detail = !string.IsNullOrWhiteSpace(info.FromNickname) && info.FromNickname != info.FromUsername
            ? $"{info.FromNickname} (@{info.FromUsername})"
            : displayName;

        var result = MessageBox.Show(
            $"{detail} 请求添加你为好友\n\n是否接受？",
            "待处理的好友请求", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (result == DialogResult.Cancel) return;
        _ = RespondFriendRequestAsync(info, result == DialogResult.Yes);
    }

    private void OnGroupListUpdated(List<GroupModel> groups)
    {
        this.BeginInvoke(() =>
        {
            var newIds = groups.Select(g => g.Id).ToHashSet();
            foreach (var oldId in _groupData.Keys.Where(id => !newIds.Contains(id)).ToList())
                CloseGroupChatWindow(oldId);

            _groupListPanel.Controls.Clear();
            _groupControls.Clear();
            _groupData.Clear();
            foreach (var group in groups)
            {
                _groupData[group.Id] = group;
                var item = new GroupListItem
                {
                    GroupId = group.Id,
                    GroupName = group.Name,
                    OwnerId = group.OwnerId,
                    Remark = group.Remark,
                    MemberCount = group.MemberCount,
                    Width = LayoutHelper.GetFlowItemWidth(_groupListPanel)
                };
                item.DoubleClicked += (gid, gname) => OpenGroupChat(gid, gname);
                item.RightClicked += ShowGroupContextMenu;
                _groupControls[group.Id] = item;
                _groupListPanel.Controls.Add(item);
            }
            _lblGroupCount.Text = $"({groups.Count} 个群组)";
        });
    }

    private void ShowGroupContextMenu(GroupListItem item)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("备注群组", null, async (s, e) => await RemarkGroupAsync(item));
        menu.Items.Add("邀请成员", null, (s, e) => OpenInviteMember(item.GroupId));
        menu.Items.Add("退出群组", null, async (s, e) => await LeaveGroupAsync(item));
        if (item.OwnerId == _client.UserId)
            menu.Items.Add("解散群组", null, async (s, e) => await DissolveGroupAsync(item));
        menu.Show(item, item.PointToClient(Cursor.Position));
    }

    private async Task RemarkGroupAsync(GroupListItem item)
    {
        var input = PromptInput("备注群组", "请输入群备注：", item.Remark);
        if (input == null) return;

        await _client.SendAsync(nameof(MessageType.RemarkGroup), new GroupActionRequest
        {
            GroupId = item.GroupId,
            Remark = input
        });
    }

    private async Task LeaveGroupAsync(GroupListItem item)
    {
        if (item.OwnerId == _client.UserId)
        {
            MessageBox.Show("群主不能退出群组，请使用「解散群组」。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var result = MessageBox.Show(
            $"确定要退出群组「{item.DisplayName}」吗？",
            "退出群组", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes) return;

        await _client.SendAsync(nameof(MessageType.LeaveGroup), new GroupActionRequest { GroupId = item.GroupId });
        CloseGroupChatWindow(item.GroupId);
    }

    private async Task DissolveGroupAsync(GroupListItem item)
    {
        var result = MessageBox.Show(
            $"确定要解散群组「{item.DisplayName}」吗？此操作不可恢复。",
            "解散群组", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (result != DialogResult.Yes) return;

        await _client.SendAsync(nameof(MessageType.DissolveGroup), new GroupActionRequest { GroupId = item.GroupId });
        CloseGroupChatWindow(item.GroupId);
    }

    private static void CloseGroupChatWindow(int groupId)
    {
        if (Application.OpenForms[$"group_chat_{groupId}"] is Form form)
            form.Close();
    }

    private static string? PromptInput(string title, string prompt, string defaultValue)
    {
        using var form = new Form
        {
            Text = title,
            Size = new Size(360, 160),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };
        var label = new Label { Text = prompt, Left = 12, Top = 12, Width = 320, AutoSize = true };
        var textBox = new TextBox { Left = 12, Top = 40, Width = 320, Text = defaultValue };
        var btnOk = new Button { Text = "确定", Left = 180, Top = 80, Width = 70, DialogResult = DialogResult.OK };
        var btnCancel = new Button { Text = "取消", Left = 260, Top = 80, Width = 70, DialogResult = DialogResult.Cancel };
        form.Controls.AddRange(new Control[] { label, textBox, btnOk, btnCancel });
        form.AcceptButton = btnOk;
        form.CancelButton = btnCancel;
        return form.ShowDialog() == DialogResult.OK ? textBox.Text.Trim() : null;
    }

    private void OnPrivateMessageReceived(int fromUserId, string fromName, string content, string timestamp)
    {
        if (fromUserId == _client.UserId) return;
        this.BeginInvoke(() => OpenPrivateChat(fromUserId, fromName));
    }

    private void OnFileTransferRequest(FileTransferResponse req)
    {
        if (req.FromUserId == _client.UserId) return;
        this.BeginInvoke(() =>
        {
            var name = !string.IsNullOrWhiteSpace(req.FromUserName) ? req.FromUserName : $"用户{req.FromUserId}";
            OpenPrivateChat(req.FromUserId, name);
        });
    }

    private void OnGroupMessage(int groupId, int fromUserId, string fromName, string content, string timestamp) { }

    private void OnOfflineMessages(List<OfflineMessageDto> messages)
    {
        this.BeginInvoke(() =>
        {
            foreach (var msg in messages)
            {
                if (msg.ToGroupId is > 0 &&
                    msg.MessageType.Equals("Group", StringComparison.OrdinalIgnoreCase))
                {
                    if (Application.OpenForms[$"group_chat_{msg.ToGroupId}"] is GroupChatForm groupChat)
                        groupChat.ReloadHistory();
                }
                else if (msg.FromUserId > 0)
                {
                    if (Application.OpenForms[$"chat_user_{msg.FromUserId}"] is PrivateChatForm privateChat)
                        privateChat.ReloadHistory();
                }
            }

            if (messages.Count > 0)
                _lblWelcome.Text = $"- 收到 {messages.Count} 条离线消息";
        });
    }

    // ==================== 功能入口 ====================

    private void OpenPrivateChat(int userId = 0, string userName = "")
    {
        if (userId > 0 && !_friendControls.ContainsKey(userId))
        {
            MessageBox.Show("对方不是你的好友，无法发起私聊。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (userId == 0)
        {
            using var dlg = new AddFriendForm(_client, _dispatcher, isSelectMode: true);
            if (dlg.ShowDialog() == DialogResult.OK && dlg.SelectedUserId > 0)
            {
                userId = dlg.SelectedUserId;
                userName = dlg.SelectedUserName;
            }
            else return;
        }

        var key = $"chat_user_{userId}";
        var existing = Application.OpenForms[key];
        if (existing != null) { existing.BringToFront(); return; }

        var form = new PrivateChatForm(_client, _dispatcher, userId, userName);
        form.Name = key;
        form.Show();
    }

    private void OpenCreateGroup()
    {
        using var dlg = new CreateGroupForm(_client, _dispatcher);
        dlg.ShowDialog();
    }

    private void OpenPublicChat()
    {
        var existing = Application.OpenForms["public_chat"];
        if (existing != null) { existing.BringToFront(); return; }
        var form = new PublicChatForm(_client, _dispatcher);
        form.Name = "public_chat";
        form.Show();
    }

    private void OpenAddFriend()
    {
        using var dlg = new AddFriendForm(_client, _dispatcher);
        dlg.ShowDialog();
    }

    private void OpenJoinGroup()
    {
        using var dlg = new JoinGroupForm(_client, _dispatcher);
        dlg.ShowDialog();
    }

    private void OpenGroupChat(int groupId, string groupName)
    {
        if (!_groupData.ContainsKey(groupId))
        {
            MessageBox.Show("你已不在该群组中。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var key = $"group_chat_{groupId}";
        var existing = Application.OpenForms[key];
        if (existing != null) { existing.BringToFront(); return; }

        var form = new GroupChatForm(_client, _dispatcher, groupId, groupName);
        form.Name = key;
        form.Show();
    }

    private void OpenInviteMember(int groupId)
    {
        using var dlg = new AddFriendForm(_client, _dispatcher, inviteGroupId: groupId);
        dlg.ShowDialog();
    }

    // ==================== 系统托盘 ====================

    private void SetupNotifyIcon()
    {
        _notifyIcon = new NotifyIcon
        {
            Text = $"Chat - {_client.Nickname}",
            Visible = true,
            Icon = SystemIcons.Application
        };
        _notifyIcon.DoubleClick += (s, e) => { Show(); WindowState = FormWindowState.Normal; Activate(); };
        _notifyIcon.BalloonTipClicked += (s, e) => { Show(); WindowState = FormWindowState.Normal; Activate(); };

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("显示主窗口", null, (s, e) => { Show(); WindowState = FormWindowState.Normal; Activate(); });
        contextMenu.Items.Add("退出", null, (s, e) => { _isClosing = true; Application.Exit(); });
        _notifyIcon.ContextMenuStrip = contextMenu;

        _dispatcher.NotificationReceived += (title, msg) =>
        {
            this.BeginInvoke(() =>
            {
                _notifyIcon?.ShowBalloonTip(3000, title, msg, ToolTipIcon.Info);
                if (Form.ActiveForm != this)
                    FlashWindow();
            });
        };
    }

    private void FlashWindow()
    {
        if (IsDisposed) return;
        try { FlashWindowEx(this.Handle, 0x00000003, 3, 0); } catch { }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool FlashWindowEx(IntPtr hwnd, uint dwFlags, uint uCount, uint dwTimeout);

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_isClosing && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _notifyIcon?.ShowBalloonTip(2000, "Chat", "程序已最小化到系统托盘", ToolTipIcon.Info);
            return;
        }
        _notifyIcon?.Dispose();
        _client.Disconnect();
        base.OnFormClosing(e);
    }
}
