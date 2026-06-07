using System.Text.Json;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using ChatProtocol.Protocol;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 搜索并加入群组对话框
/// </summary>
public class JoinGroupForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private Guna2TextBox _txtSearch = null!;
    private FlowLayoutPanel _resultPanel = null!;
    private Guna2Elipse _elipse = null!;
    private ToolTip _toolTip = null!;

    public JoinGroupForm(ChatClientService client, MessageDispatcher dispatcher)
    {
        _client = client;
        _dispatcher = dispatcher;
        InitializeUI();
        ThemeManager.ApplyToForm(this);
        _dispatcher.GroupSearchResult += OnSearchResult;
        _dispatcher.ResponseReceived += OnResponse;
    }

    private void InitializeUI()
    {
        Text = "加入群组"; Size = new Size(420, 400);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        _elipse = new Guna2Elipse { BorderRadius = 10, TargetControl = this };
        _toolTip = new ToolTip();

        // 标题栏
        var headerPanel = new Panel { Height = 38, Dock = DockStyle.Top, BackColor = Color.Transparent };
        var lblTitle = new Label { Text = "搜索群组", Font = new Font("微软雅黑", 13f, FontStyle.Bold), Location = new Point(20, 8), AutoSize = true, ForeColor = ThemeManager.Current.ForeColor };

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
        _txtSearch = new Guna2TextBox { PlaceholderText = "输入群名称搜索...", Width = 280, Height = 36, BorderRadius = 8, Font = new Font("微软雅黑", 10f) };
        var btnSearch = new Guna2Button { Text = "搜索", Width = 80, Height = 36, BorderRadius = 8, FillColor = ThemeManager.Current.Accent, ForeColor = Color.White, Cursor = Cursors.Hand };
        btnSearch.Click += async (s, e) =>
        {
            var kw = _txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(kw)) return;
            await _client.SendAsync(nameof(MessageType.SearchGroup), new SearchGroupRequest { Keyword = kw });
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

    private void OnSearchResult(List<GroupModel> groups)
    {
        this.BeginInvoke(() =>
        {
            _resultPanel.Controls.Clear();
            foreach (var g in groups)
            {
                var rowWidth = Math.Max(200, _resultPanel.ClientSize.Width - _resultPanel.Padding.Horizontal - 8);
                var panel = new Panel { Width = rowWidth, Height = 55, BackColor = Color.Transparent };
                var lbl = new Label { Text = $"📁 {g.Name}", Font = new Font("微软雅黑", 10f, FontStyle.Bold), ForeColor = ThemeManager.Current.ForeColor };
                var lblInfo = new Label { Text = $"群主: {g.OwnerName} | {g.MemberCount} 人", Font = new Font("微软雅黑", 8f), ForeColor = Color.Gray };
                var btnJoin = new Guna2Button { Text = "加入", Height = 30, BorderRadius = 6, FillColor = ThemeManager.Current.Accent, ForeColor = Color.White, Cursor = Cursors.Hand, Tag = g.Id };
                LayoutHelper.LayoutResultRow(panel, lbl, lblInfo, btnJoin);
                btnJoin.Click += async (s, e) =>
                {
                    btnJoin.Enabled = false;
                    await _client.SendAsync(nameof(MessageType.JoinGroup), new GroupActionRequest { GroupId = g.Id });
                };
                panel.Controls.AddRange(new Control[] { lbl, lblInfo, btnJoin });
                _resultPanel.Controls.Add(panel);
            }
        });
    }

    private void OnResponse(string type, JsonElement? payload)
    {
        if (type == nameof(MessageType.JoinGroupResponse))
        {
            var resp = MessageSerializer.ExtractPayload<GroupActionResponse>(payload);
            this.BeginInvoke(() => { LayoutHelper.ShowPrompt(this, resp?.Message); if (resp?.Success == true) Close(); });
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _dispatcher.GroupSearchResult -= OnSearchResult;
        _dispatcher.ResponseReceived -= OnResponse;
        base.OnFormClosed(e);
    }
}
