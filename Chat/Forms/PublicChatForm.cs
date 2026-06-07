using ChatClient.Controls;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 公共聊天室窗体：全局广播消息
/// </summary>
public class PublicChatForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private FlowLayoutPanel _msgPanel = null!;
    private Guna2TextBox _txtInput = null!;
    private Panel _titleBar = null!;
    private Guna2Elipse _elipse = null!;
    private ToolTip _toolTip = null!;

    public PublicChatForm(ChatClientService client, MessageDispatcher dispatcher)
    {
        _client = client;
        _dispatcher = dispatcher;

        InitializeUI();
        ThemeManager.ApplyToForm(this);
        LayoutHelper.BindScrollToBottomOnShown(this, _msgPanel);

        _dispatcher.PublicMessageReceived += OnMessage;

        _ = _client.SendAsync(nameof(MessageType.JoinPublicRoom), new { });
        LoadHistory();
    }

    private void InitializeUI()
    {
        Text = "🌐 公共聊天室";
        Size = new Size(650, 500);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(400, 300);
        FormBorderStyle = FormBorderStyle.None;
        Name = "public_chat";

        _elipse = new Guna2Elipse { BorderRadius = 10, TargetControl = this };
        _toolTip = new ToolTip();

        // 标题栏
        _titleBar = new Panel { Height = 45, Dock = DockStyle.Top, BackColor = ThemeManager.Current.Accent };
        _titleBar.Tag = "titlebar";
        var lblTitle = new Label { Text = "🌐 公共聊天室 - 所有在线用户可见", Font = new Font("微软雅黑", 11f, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(15, 12) };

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

        // 底部输入栏
        var inputPanel = new Panel { Height = 60, Dock = DockStyle.Bottom, BackColor = ThemeManager.Current.PanelBack };
        _txtInput = new Guna2TextBox { PlaceholderText = "输入消息广播给所有人...", Location = new Point(10, 10), Width = 500, Height = 36, BorderRadius = 8, Font = new Font("微软雅黑", 10f) };
        _txtInput.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        _txtInput.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) SendMessage(); };
        var btnSend = new Guna2Button { Text = "发送", Width = 70, Height = 36, BorderRadius = 8, FillColor = ThemeManager.Current.Accent, ForeColor = Color.White, Font = new Font("微软雅黑", 10f), Cursor = Cursors.Hand };
        _toolTip.SetToolTip(btnSend, "发送消息");
        btnSend.Click += (s, e) => SendMessage();

        inputPanel.Controls.AddRange(new Control[] { _txtInput, btnSend });
        LayoutHelper.LayoutInputBar(inputPanel, _txtInput, btnSend);

        LayoutHelper.AddDocked(this, _msgPanel, inputPanel, _titleBar);
        LayoutHelper.EnableFormDrag(this, _titleBar);
    }

    private void LoadHistory()
    {
        var history = _dispatcher.GetHistory("public");
        foreach (var item in history)
        {
            AddBubble(item.SenderId == _client.UserId, item.SenderName, item.Content, item.Timestamp);
        }
        LayoutHelper.ScrollPanelToBottom(_msgPanel);
    }

    private void OnMessage(int fromUserId, string fromName, string content, string timestamp)
    {
        // 跳过自己发送的消息（已在 SendMessage 中本地添加）
        if (fromUserId == _client.UserId) return;
        this.BeginInvoke(() =>
        {
            AddBubble(false, fromName, content, timestamp);
            LayoutHelper.ScrollPanelToBottom(_msgPanel);
        });
    }

    private async void SendMessage()
    {
        var text = _txtInput.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var timestamp = DateTime.UtcNow.ToString("o");
        await _client.SendAsync(nameof(MessageType.SendPublicMessage), new ChatMessageModel { Content = text });
        // 本地立即显示自己的消息，服务器回显会被 OnMessage 过滤掉
        AddBubble(true, _client.Nickname, text, timestamp);
        _dispatcher.SaveToHistory("public", _client.UserId, _client.Nickname, text, timestamp);
        _txtInput.Text = "";
        LayoutHelper.ScrollPanelToBottom(_msgPanel);
    }

    private void AddBubble(bool isSelf, string sender, string text, string time)
    {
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

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _ = _client.SendAsync(nameof(MessageType.LeavePublicRoom), new { });
        _dispatcher.PublicMessageReceived -= OnMessage;
        base.OnFormClosed(e);
    }
}
