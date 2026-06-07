using System.Text.Json;
using ChatClient.Controls;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using ChatProtocol.Protocol;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 添加好友对话框（搜索用户 / 选择好友发消息）
/// </summary>
public class AddFriendForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private readonly bool _isSelectMode;
    private readonly int _inviteGroupId;
    private Guna2TextBox _txtSearch = null!;
    private FlowLayoutPanel _resultPanel = null!;
    private Guna2Elipse _elipse = null!;
    private ToolTip _toolTip = null!;

    public int SelectedUserId { get; private set; }
    public string SelectedUserName { get; private set; } = "";

    public AddFriendForm(ChatClientService client, MessageDispatcher dispatcher, bool isSelectMode = false, int inviteGroupId = 0)
    {
        _client = client;
        _dispatcher = dispatcher;
        _isSelectMode = isSelectMode;
        _inviteGroupId = inviteGroupId;
        InitializeUI();
        ThemeManager.ApplyToForm(this);
        _dispatcher.ResponseReceived += OnResponse;
    }

    private void InitializeUI()
    {
        Text = _inviteGroupId > 0 ? "邀请成员入群" : _isSelectMode ? "选择好友私聊" : "添加好友";
        Size = new Size(420, 400);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        DialogResult = DialogResult.Cancel;
        _elipse = new Guna2Elipse { BorderRadius = 10, TargetControl = this };
        _toolTip = new ToolTip();

        // 标题栏
        var headerPanel = new Panel { Height = 38, Dock = DockStyle.Top, BackColor = Color.Transparent };
        var lblTitle = new Label { Text = Text, Font = new Font("微软雅黑", 13f, FontStyle.Bold), Location = new Point(20, 8), AutoSize = true, ForeColor = ThemeManager.Current.ForeColor };

        var btnX = new Button
        {
            Text = "✕", Width = 28, Height = 28, Location = new Point(382, 6),
            FlatStyle = FlatStyle.Flat, ForeColor = ThemeManager.Current.ForeColor,
            Font = new Font("微软雅黑", 10f), Cursor = Cursors.Hand
        };
        btnX.FlatAppearance.BorderSize = 0;
        _toolTip.SetToolTip(btnX, "关闭");
        btnX.Click += (s, e) => Close();
        headerPanel.Resize += (s, e) => { btnX.Left = headerPanel.Width - 34; };
        headerPanel.Controls.AddRange(new Control[] { lblTitle, btnX });

        var searchPanel = new Panel { Height = 50, Dock = DockStyle.Top, BackColor = Color.Transparent, Padding = new Padding(20, 5, 20, 5) };
        _txtSearch = new Guna2TextBox { PlaceholderText = "输入用户名搜索...", Width = 280, Height = 36, BorderRadius = 8, Font = new Font("微软雅黑", 10f) };
        var btnSearch = new Guna2Button { Text = "搜索", Width = 80, Height = 36, BorderRadius = 8, FillColor = ThemeManager.Current.Accent, ForeColor = Color.White, Cursor = Cursors.Hand };
        btnSearch.Click += async (s, e) =>
        {
            var kw = _txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(kw)) return;
            await _client.SendAsync(nameof(MessageType.FriendRequest), new UserSearchRequest { Keyword = kw });
        };

        searchPanel.Controls.AddRange(new Control[] { _txtSearch, btnSearch });
        LayoutHelper.LayoutHorizontalPair(searchPanel, _txtSearch, btnSearch);

        _resultPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true,
            BackColor = ThemeManager.Current.PanelBack,
            FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        _resultPanel.Tag = "content";
        LayoutHelper.BindFlowItemWidth(_resultPanel, w =>
        {
            foreach (Control c in _resultPanel.Controls)
                c.Width = w;
        });

        var bottomPanel = new Panel { Height = 45, Dock = DockStyle.Bottom, BackColor = Color.Transparent };
        var btnClose = new Guna2Button { Text = "关闭", Width = 100, Height = 35, BorderRadius = 8, FillColor = Color.Gray, ForeColor = Color.White, Cursor = Cursors.Hand };
        btnClose.Click += (s, e) => Close();
        btnClose.Left = (420 - 100) / 2; btnClose.Top = 5;
        bottomPanel.Resize += (s, e) => { btnClose.Left = (bottomPanel.Width - 100) / 2; };
        bottomPanel.Controls.Add(btnClose);

        LayoutHelper.AddDocked(this, _resultPanel, bottomPanel, searchPanel, headerPanel);
        LayoutHelper.EnableFormDrag(this, headerPanel, lblTitle);
    }

    private void OnResponse(string type, JsonElement? payload)
    {
        if (type == nameof(MessageType.FriendRequest))
        {
            var searchResult = MessageSerializer.ExtractPayload<UserSearchResponse>(payload);
            this.BeginInvoke(() =>
            {
                _resultPanel.Controls.Clear();
                if (searchResult?.Users == null) return;
                foreach (var user in searchResult.Users)
                {
                    if (user.Id == _client.UserId) continue;
                    var rowWidth = Math.Max(200, _resultPanel.ClientSize.Width - _resultPanel.Padding.Horizontal - 8);
                    var panel = new Panel { Width = rowWidth, Height = 50, BackColor = Color.Transparent };
                    var lbl = new Label { Text = $"{user.Nickname} (@{user.Username})", Font = new Font("微软雅黑", 10f), ForeColor = ThemeManager.Current.ForeColor };
                    var status = new StatusIndicator { IsOnline = user.IsOnline };

                    var btnAction = new Guna2Button
                    {
                        Text = _inviteGroupId > 0 ? "邀请" : _isSelectMode ? "选择" : "添加",
                        Height = 30,
                        BorderRadius = 6, FillColor = ThemeManager.Current.Accent,
                        ForeColor = Color.White, Font = new Font("微软雅黑", 9f), Cursor = Cursors.Hand,
                        Tag = user.Id
                    };
                    LayoutHelper.LayoutResultRow(panel, lbl, null, btnAction);
                    status.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                    status.Location = new Point(5, 28);
                    btnAction.Click += async (s, e) =>
                    {
                        if (_inviteGroupId > 0)
                        {
                            btnAction.Enabled = false;
                            await _client.SendAsync(nameof(MessageType.InviteToGroup), new GroupActionRequest
                            {
                                GroupId = _inviteGroupId,
                                TargetUserId = user.Id
                            });
                        }
                        else if (_isSelectMode)
                        {
                            SelectedUserId = user.Id;
                            SelectedUserName = user.Nickname;
                            DialogResult = DialogResult.OK;
                            Close();
                        }
                        else
                        {
                            btnAction.Enabled = false;
                            await _client.SendAsync(nameof(MessageType.AddFriend), new FriendRequest { TargetUserId = user.Id });
                        }
                    };
                    panel.Controls.AddRange(new Control[] { lbl, status, btnAction });
                    _resultPanel.Controls.Add(panel);
                }
            });
        }
        else if (type == nameof(MessageType.AddFriendResponse))
        {
            var resp = MessageSerializer.ExtractPayload<FriendRequestResponse>(payload);
            this.BeginInvoke(() => LayoutHelper.ShowPrompt(this, resp?.Message));
        }
        else if (type == nameof(MessageType.InviteToGroupResponse))
        {
            var resp = MessageSerializer.ExtractPayload<GroupActionResponse>(payload);
            this.BeginInvoke(() =>
            {
                LayoutHelper.ShowPrompt(this, resp?.Message);
                if (resp?.Success == true)
                    Close();
            });
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _dispatcher.ResponseReceived -= OnResponse;
        base.OnFormClosed(e);
    }
}
