using System.Text.Json;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using ChatProtocol.Protocol;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 创建群组对话框
/// </summary>
public class CreateGroupForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private Guna2TextBox _txtName = null!;
    private Guna2TextBox _txtDesc = null!;
    private Guna2Elipse _elipse = null!;
    private ToolTip _toolTip = null!;

    public CreateGroupForm(ChatClientService client, MessageDispatcher dispatcher)
    {
        _client = client;
        _dispatcher = dispatcher;
        InitializeUI();
        ThemeManager.ApplyToForm(this);
        _dispatcher.ResponseReceived += OnResponse;
    }

    private void InitializeUI()
    {
        Text = "创建群组"; Size = new Size(380, 280);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        MinimumSize = new Size(320, 260);
        _elipse = new Guna2Elipse { BorderRadius = 10, TargetControl = this };
        _toolTip = new ToolTip();

        var headerPanel = new Panel { Height = 44, Dock = DockStyle.Top, BackColor = Color.Transparent };
        var lblTitle = new Label { Text = "创建新群组", Font = new Font("微软雅黑", 13f, FontStyle.Bold), Location = new Point(24, 12), AutoSize = true, ForeColor = ThemeManager.Current.ForeColor };
        var btnClose = new Button
        {
            Text = "✕", Width = 28, Height = 28,
            FlatStyle = FlatStyle.Flat, ForeColor = ThemeManager.Current.ForeColor,
            Font = new Font("微软雅黑", 10f), Cursor = Cursors.Hand, Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        btnClose.FlatAppearance.BorderSize = 0;
        _toolTip.SetToolTip(btnClose, "关闭");
        btnClose.Click += (s, e) => Close();
        headerPanel.Resize += (s, e) => { btnClose.Left = headerPanel.Width - 34; btnClose.Top = 8; };
        btnClose.Left = 342; btnClose.Top = 8;
        headerPanel.Controls.AddRange(new Control[] { lblTitle, btnClose });

        var contentPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 8, 24, 20) };
        var formLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        _txtName = new Guna2TextBox { PlaceholderText = "群组名称", Dock = DockStyle.Fill, BorderRadius = 8, Font = new Font("微软雅黑", 10f) };
        _txtDesc = new Guna2TextBox { PlaceholderText = "群组描述（可选）", Dock = DockStyle.Fill, BorderRadius = 8, Font = new Font("微软雅黑", 10f) };

        var btnRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        var btnCreate = new Guna2Button { Text = "创建", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0), BorderRadius = 8, FillColor = ThemeManager.Current.Accent, ForeColor = Color.White, Font = new Font("微软雅黑", 11f), Cursor = Cursors.Hand };
        btnCreate.Click += async (s, e) =>
        {
            var name = _txtName.Text.Trim();
            if (string.IsNullOrEmpty(name)) { MessageBox.Show("请输入群名称"); return; }
            btnCreate.Enabled = false;
            await _client.SendAsync(nameof(MessageType.CreateGroup), new CreateGroupRequest { Name = name, Description = _txtDesc.Text.Trim() });
        };

        var btnCancel = new Guna2Button { Text = "取消", Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 0), BorderRadius = 8, FillColor = Color.Gray, ForeColor = Color.White, Font = new Font("微软雅黑", 11f), Cursor = Cursors.Hand };
        btnCancel.Click += (s, e) => Close();

        btnRow.Controls.Add(btnCreate, 0, 0);
        btnRow.Controls.Add(btnCancel, 1, 0);

        formLayout.Controls.Add(_txtName, 0, 0);
        formLayout.Controls.Add(_txtDesc, 0, 1);
        formLayout.Controls.Add(new Panel(), 0, 2);
        formLayout.Controls.Add(btnRow, 0, 3);
        contentPanel.Controls.Add(formLayout);

        LayoutHelper.AddDocked(this, contentPanel, headerPanel);
        LayoutHelper.EnableFormDrag(this, headerPanel, lblTitle);
    }

    private void OnResponse(string type, JsonElement? payload)
    {
        if (type == nameof(MessageType.CreateGroupResponse))
        {
            var resp = MessageSerializer.ExtractPayload<GroupActionResponse>(payload);
            this.BeginInvoke(() =>
            {
                LayoutHelper.ShowPrompt(this, resp?.Message ?? "创建结果");
                if (resp?.Success == true) Close();
            });
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _dispatcher.ResponseReceived -= OnResponse;
        base.OnFormClosed(e);
    }
}
