using ChatClient.Controls;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 私聊窗体：一对一聊天，消息气泡显示
/// </summary>
public class PrivateChatForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private readonly int _peerUserId;
    private readonly string _peerName;
    private FlowLayoutPanel _msgPanel = null!;
    private Guna2TextBox _txtInput = null!;
    private Guna2Button _btnSend = null!;
    private Guna2Button _btnFile = null!;
    private Panel _titleBar = null!;
    private Guna2Elipse _elipse = null!;
    private ToolTip _toolTip = null!;
    private readonly Dictionary<int, FileBubble> _fileBubbles = new();
    private readonly Dictionary<string, ChatBubble> _textBubbles = new();
    private bool _awaitingFileUpload;
    private static readonly TimeSpan RecallTimeLimit = TimeSpan.FromMinutes(3);

    public PrivateChatForm(ChatClientService client, MessageDispatcher dispatcher, int peerUserId, string peerName)
    {
        _client = client;
        _dispatcher = dispatcher;
        _peerUserId = peerUserId;
        _peerName = peerName;

        InitializeUI();
        ThemeManager.ApplyToForm(this);
        LayoutHelper.BindScrollToBottomOnShown(this, _msgPanel);

        _dispatcher.PrivateMessageReceived += OnMessage;
        _dispatcher.PrivateMessageRecalled += OnMessageRecalled;
        _dispatcher.FileTransferRequestReceived += OnFileTransferRequest;
        _dispatcher.FileTransferUploaded += OnFileTransferUploaded;
        _dispatcher.FileTransferReceivedByPeer += OnFileTransferReceivedByPeer;
        _dispatcher.FileDataReceived += OnFileDataReceived;

        LoadHistory();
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
        _fileBubbles.Clear();
        _textBubbles.Clear();
        LoadHistory();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ReloadHistory();
    }

    private void InitializeUI()
    {
        Text = $"💬 {_peerName}";
        Size = new Size(600, 520);
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(400, 300);
        FormBorderStyle = FormBorderStyle.None;
        Name = $"chat_user_{_peerUserId}";

        _elipse = new Guna2Elipse { BorderRadius = 10, TargetControl = this };
        _toolTip = new ToolTip();

        _titleBar = new Panel { Height = 45, Dock = DockStyle.Top, BackColor = ThemeManager.Current.Accent };
        _titleBar.Tag = "titlebar";
        var lblTitle = new Label
        {
            Text = $"💬 {_peerName}", Font = new Font("微软雅黑", 11f, FontStyle.Bold),
            ForeColor = Color.White, AutoSize = true, Location = new Point(15, 12)
        };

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

        _msgPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = ThemeManager.Current.MessageAreaBack,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(10, 10, 20, 10)
        };
        _msgPanel.Tag = "message";
        LayoutHelper.BindMessageBubblePanel(_msgPanel);

        var inputPanel = new Panel { Height = 60, Dock = DockStyle.Bottom, BackColor = ThemeManager.Current.PanelBack };
        _txtInput = new Guna2TextBox
        {
            PlaceholderText = "输入消息...", Location = new Point(10, 10),
            Width = 410, Height = 36, BorderRadius = 8,
            Font = new Font("微软雅黑", 10f)
        };
        _txtInput.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        _txtInput.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) SendMessage(); };

        _btnSend = new Guna2Button
        {
            Text = "发送", Width = 70, Height = 36,
            BorderRadius = 8, FillColor = ThemeManager.Current.Accent,
            ForeColor = Color.White, Font = new Font("微软雅黑", 10f), Cursor = Cursors.Hand
        };
        _toolTip.SetToolTip(_btnSend, "发送消息 (Enter)");
        _btnSend.Click += (s, e) => SendMessage();

        _btnFile = new Guna2Button
        {
            Text = "📎", Width = 36, Height = 36,
            BorderRadius = 8, FillColor = Color.FromArgb(100, 100, 100),
            Font = new Font("微软雅黑", 12f), Cursor = Cursors.Hand
        };
        _toolTip.SetToolTip(_btnFile, "发送文件");
        _btnFile.Click += async (s, e) => await SendFile();

        inputPanel.Controls.AddRange(new Control[] { _txtInput, _btnSend, _btnFile });
        LayoutHelper.LayoutInputBar(inputPanel, _txtInput, _btnSend, _btnFile);

        LayoutHelper.AddDocked(this, _msgPanel, inputPanel, _titleBar);
        LayoutHelper.EnableFormDrag(this, _titleBar);
    }

    private void LoadHistory()
    {
        var convKey = $"user_{_peerUserId}";
        var history = _dispatcher.GetHistory(convKey);
        foreach (var item in history)
        {
            if (FileMessageHelper.TryParse(item.Content, out var fileInfo))
                AddFileBubble(item.SenderId == _client.UserId, item.SenderName, fileInfo, item.Timestamp, addIfExists: false);
            else if (RecallMessageHelper.IsRecalled(item.Content))
                AddBubble(item.SenderId == _client.UserId, item.SenderName, "", item.Timestamp, isRecalled: true);
            else
                AddBubble(item.SenderId == _client.UserId, item.SenderName, item.Content, item.Timestamp);
        }
        ScrollToBottom();
    }

    private void OnMessage(int fromUserId, string fromName, string content, string timestamp)
    {
        if (fromUserId == _client.UserId) return;
        if (fromUserId != _peerUserId && _peerUserId != 0) return;
        if (RecallMessageHelper.IsRecalled(content)) return;
        this.BeginInvoke(() =>
        {
            AddBubble(false, fromName, content, timestamp);
            ScrollToBottom();
        });
    }

    private void OnMessageRecalled(MessageRecalledNotice notice)
    {
        var peerId = notice.FromUserId == _client.UserId ? notice.ToUserId : notice.FromUserId;
        if (peerId != _peerUserId) return;

        this.BeginInvoke(() =>
        {
            if (!notice.Success)
            {
                if (notice.FromUserId == _client.UserId)
                    MessageBox.Show(notice.ErrorMessage ?? "无法撤回", "撤回失败", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ApplyRecallToUi(notice.FromUserId, notice.OriginalContent, notice.OriginalTimestamp);
            var convKey = $"user_{_peerUserId}";
            _dispatcher.RecallLocalMessage(convKey, notice.FromUserId, notice.OriginalContent, notice.OriginalTimestamp);
            ScrollToBottom();
        });
    }

    private void OnFileTransferRequest(FileTransferResponse req)
    {
        if (req.FromUserId != _peerUserId) return;
        this.BeginInvoke(() =>
        {
            var info = new FileMessageInfo
            {
                TransferId = req.TransferId,
                FileName = req.FileName,
                FileSize = req.FileSize,
                Status = "pending"
            };
            AddFileBubble(false, req.FromUserName, info, DateTime.UtcNow.ToString("o"));
            ScrollToBottom();
        });
    }

    private void OnFileTransferUploaded(FileTransferResponse resp)
    {
        if (!_awaitingFileUpload) return;
        _awaitingFileUpload = false;

        this.BeginInvoke(() =>
        {
            var info = new FileMessageInfo
            {
                TransferId = resp.TransferId,
                FileName = resp.FileName,
                FileSize = resp.FileSize,
                Status = "sent"
            };
            var timestamp = DateTime.UtcNow.ToString("o");
            AddFileBubble(true, _client.Nickname, info, timestamp);
            _dispatcher.SaveToHistory($"user_{_peerUserId}", _client.UserId, _client.Nickname,
                FileMessageHelper.Format(resp.TransferId, resp.FileName, resp.FileSize, "sent"), timestamp);
            ScrollToBottom();
        });
    }

    private void OnFileDataReceived(int fromUserId, string fromName, string fileName, byte[] fileData, int transferId)
    {
        if (fromUserId != _peerUserId) return;
        this.BeginInvoke(() => SaveReceivedFile(fromUserId, fromName, fileName, fileData, transferId));
    }

    private async void SendMessage()
    {
        var text = _txtInput.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var timestamp = DateTime.UtcNow.ToString("o");
        await _client.SendAsync(nameof(MessageType.SendPrivateMessage), new ChatMessageModel
        {
            Content = text, ToUserId = _peerUserId, ChatType = "Private"
        });

        AddBubble(true, _client.Nickname, text, timestamp);
        _dispatcher.SaveToHistory($"user_{_peerUserId}", _client.UserId, _client.Nickname, text, timestamp);
        _txtInput.Text = "";
        ScrollToBottom();
    }

    private async Task SendFile()
    {
        using var dialog = new OpenFileDialog { Title = "选择要发送的文件", Filter = "所有文件|*.*" };
        if (dialog.ShowDialog() != DialogResult.OK) return;

        var fileBytes = await File.ReadAllBytesAsync(dialog.FileName);
        var fileName = Path.GetFileName(dialog.FileName);

        _btnFile.Enabled = false;
        _awaitingFileUpload = true;
        try
        {
            await _client.SendAsync(nameof(MessageType.FileTransferData), new FileTransferData
            {
                ToUserId = _peerUserId,
                FileName = fileName,
                FileSize = fileBytes.Length,
                DataBase64 = Convert.ToBase64String(fileBytes)
            });
        }
        catch
        {
            _awaitingFileUpload = false;
            throw;
        }
        finally
        {
            _btnFile.Enabled = true;
        }
    }

    private async Task AcceptFileAsync(int transferId)
    {
        if (_fileBubbles.TryGetValue(transferId, out var bubble))
            bubble.SetReceiving();

        await _client.SendAsync(nameof(MessageType.FileTransferResponse), new FileTransferResponse
        {
            Accepted = true,
            TransferId = transferId,
            FromUserId = _peerUserId
        });
    }

    private void SaveReceivedFile(int fromUserId, string fromName, string fileName, byte[] fileData, int transferId)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "保存接收的文件",
            FileName = fileName,
            Filter = "所有文件|*.*"
        };

        if (dialog.ShowDialog() != DialogResult.OK) return;

        File.WriteAllBytes(dialog.FileName, fileData);

        if (_fileBubbles.TryGetValue(transferId, out var bubble))
        {
            bubble.Status = "received";
            bubble.RefreshDisplay();
        }

        var convKey = $"user_{_peerUserId}";
        _dispatcher.UpdateHistoryMessage(convKey, $"[FILE|{transferId}|",
            FileMessageHelper.Format(transferId, fileName, fileData.Length, "received"));

        _ = _client.SendAsync(nameof(MessageType.FileTransferReceived), new FileTransferResponse
        {
            TransferId = transferId,
            FromUserId = fromUserId
        });

        MessageBox.Show($"文件已保存到:\n{dialog.FileName}", "接收成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnFileTransferReceivedByPeer(FileTransferResponse resp)
    {
        if (resp.ToUserId != _peerUserId && resp.FromUserId != _peerUserId) return;

        this.BeginInvoke(() =>
        {
            var convKey = $"user_{_peerUserId}";
            _dispatcher.UpdateHistoryMessage(convKey, $"[FILE|{resp.TransferId}|",
                FileMessageHelper.Format(resp.TransferId, resp.FileName, resp.FileSize, "peer_received"));

            if (_fileBubbles.TryGetValue(resp.TransferId, out var bubble) && bubble.IsSelf)
            {
                bubble.Status = "peer_received";
                bubble.RefreshDisplay();
            }
        });
    }

    private void AddFileBubble(bool isSelf, string sender, FileMessageInfo info, string time, bool addIfExists = true)
    {
        if (addIfExists && info.TransferId > 0 && _fileBubbles.ContainsKey(info.TransferId))
            return;

        var bubbleWidth = LayoutHelper.GetFlowItemWidth(_msgPanel);
        var bubble = new FileBubble
        {
            TransferId = info.TransferId,
            IsSelf = isSelf,
            SenderName = sender,
            FileName = info.FileName,
            FileSize = info.FileSize,
            Status = info.Status,
            TimeStr = ChatTimeHelper.FormatDisplayTime(time),
            Width = bubbleWidth
        };

        if (!isSelf && info.Status == "pending" && info.TransferId > 0)
            bubble.ReceiveClicked += async id => await AcceptFileAsync(id);

        bubble.RefreshDisplay();
        bubble.Height = bubble.GetPreferredSize(new Size(bubbleWidth, 0)).Height;
        _msgPanel.Controls.Add(bubble);
        if (info.TransferId > 0)
            _fileBubbles[info.TransferId] = bubble;
    }

    private void AddBubble(bool isSelf, string sender, string text, string time, bool isRecalled = false)
    {
        var timeStr = ChatTimeHelper.FormatDisplayTime(time);
        var bubbleWidth = LayoutHelper.GetFlowItemWidth(_msgPanel);
        var bubble = new ChatBubble
        {
            IsSelf = isSelf,
            SenderName = sender,
            MessageText = isRecalled ? RecallMessageHelper.DisplayText(isSelf, sender) : text,
            TimeStr = timeStr,
            RawTimestamp = time,
            OriginalContent = text,
            IsRecalled = isRecalled,
            Width = bubbleWidth,
            Margin = new Padding(0, 3, 0, 3)
        };
        bubble.Height = bubble.GetPreferredSize(new Size(bubbleWidth, 0)).Height;
        bubble.RightClicked += ShowTextBubbleContextMenu;
        if (!isRecalled)
            _textBubbles[BubbleKey(time, text)] = bubble;
        _msgPanel.Controls.Add(bubble);
        _msgPanel.Controls.SetChildIndex(bubble, _msgPanel.Controls.Count - 1);
    }

    private static string BubbleKey(string timestamp, string content) => $"{timestamp}|{content}";

    private void ShowTextBubbleContextMenu(ChatBubble bubble, Point location)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("复制", null, (_, _) =>
        {
            try { Clipboard.SetText(bubble.GetCopyText()); }
            catch (Exception ex) { MessageBox.Show($"复制失败：{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        });

        if (bubble.IsSelf && !bubble.IsRecalled)
        {
            menu.Items.Add("撤回", null, async (_, _) => await RecallMessageAsync(bubble));
        }

        menu.Show(bubble, location);
    }

    private bool CanRecall(string timestamp)
    {
        var sentAt = ChatTimeHelper.ParseForSort(timestamp);
        if (sentAt == DateTime.MinValue) return false;
        return DateTime.UtcNow - sentAt <= RecallTimeLimit;
    }

    private async Task RecallMessageAsync(ChatBubble bubble)
    {
        if (bubble.IsRecalled) return;

        if (!CanRecall(bubble.RawTimestamp))
        {
            MessageBox.Show("超过3分钟，无法撤回", "撤回", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var content = string.IsNullOrEmpty(bubble.OriginalContent) ? bubble.MessageText : bubble.OriginalContent;
        await _client.SendAsync(nameof(MessageType.RecallPrivateMessage), new RecallMessageModel
        {
            ToUserId = _peerUserId,
            OriginalTimestamp = bubble.RawTimestamp,
            OriginalContent = content
        });
    }

    private void ApplyRecallToUi(int senderId, string originalContent, string originalTimestamp)
    {
        var isSelf = senderId == _client.UserId;
        var key = BubbleKey(originalTimestamp, originalContent);

        if (_textBubbles.TryGetValue(key, out var bubble))
        {
            bubble.ApplyRecalled(isSelf);
            _textBubbles.Remove(key);
            return;
        }

        foreach (ChatBubble ctrl in _msgPanel.Controls.OfType<ChatBubble>())
        {
            if (ctrl.IsRecalled) continue;
            if (ctrl.IsSelf != isSelf) continue;
            var ctrlContent = string.IsNullOrEmpty(ctrl.OriginalContent) ? ctrl.MessageText : ctrl.OriginalContent;
            if (ctrlContent != originalContent) continue;
            ctrl.ApplyRecalled(isSelf);
            _textBubbles.Remove(BubbleKey(ctrl.RawTimestamp, ctrlContent));
            return;
        }
    }

    private void ScrollToBottom() => LayoutHelper.ScrollPanelToBottom(_msgPanel);

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _dispatcher.PrivateMessageReceived -= OnMessage;
        _dispatcher.PrivateMessageRecalled -= OnMessageRecalled;
        _dispatcher.FileTransferRequestReceived -= OnFileTransferRequest;
        _dispatcher.FileTransferUploaded -= OnFileTransferUploaded;
        _dispatcher.FileTransferReceivedByPeer -= OnFileTransferReceivedByPeer;
        _dispatcher.FileDataReceived -= OnFileDataReceived;
        base.OnFormClosed(e);
    }
}
