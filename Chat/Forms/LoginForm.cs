using System.Text.Json;
using ChatClient.Services;
using ChatClient.Theme;
using ChatProtocol.Models;
using ChatProtocol.Protocol;
using Guna.UI2.WinForms;

namespace ChatClient.Forms;

/// <summary>
/// 登录/注册窗体
/// </summary>
public class LoginForm : Form
{
    private readonly ChatClientService _client;
    private readonly MessageDispatcher _dispatcher;
    private Guna2GradientPanel _headerPanel = null!;
    private Guna2TextBox _txtUsername = null!;
    private Guna2TextBox _txtPassword = null!;
    private Guna2TextBox _txtNickname = null!;
    private Guna2Button _btnAction = null!;
    private Guna2Button _btnSwitch = null!;
    private Label _lblStatus = null!;
    private bool _isLoginMode = true;
    private Guna2Elipse _elipse = null!;
    private ToolTip _toolTip = null!;

    public LoginForm()
    {
        _client = new ChatClientService();
        _dispatcher = new MessageDispatcher(_client);

        InitializeUI();
        ThemeManager.ApplyToForm(this);

        _dispatcher.ResponseReceived += OnResponseReceived;
        _dispatcher.ForceLogoutReceived += OnForceLogout;
        _dispatcher.NotificationReceived += (title, msg) =>
            this.BeginInvoke(() => _lblStatus.Text = msg);
    }

    private void OnForceLogout(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => OnForceLogout(message));
            return;
        }
        _client.Disconnect();
        MessageBox.Show(message, "连接已断开", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Application.Exit();
    }

    private void InitializeUI()
    {
        Text = "Chat - 登录";
        Size = new Size(400, 520);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MinimumSize = new Size(360, 460);

        _elipse = new Guna2Elipse { BorderRadius = 16, TargetControl = this };
        _toolTip = new ToolTip();

        // 头部面板
        _headerPanel = new Guna2GradientPanel
        {
            Height = 120, Dock = DockStyle.Top,
            FillColor = Color.FromArgb(0, 122, 204),
            FillColor2 = Color.FromArgb(0, 160, 230),
            GradientMode = System.Drawing.Drawing2D.LinearGradientMode.Vertical
        };
        var titleLabel = new Label
        {
            Text = "💬 实时通讯", Font = new Font("微软雅黑", 18f, FontStyle.Bold),
            ForeColor = Color.White, AutoSize = true,
            Location = new Point(130, 25)
        };
        var subtitleLabel = new Label
        {
            Text = "欢迎使用", Font = new Font("微软雅黑", 11f),
            ForeColor = Color.FromArgb(220, 255, 255, 255),
            AutoSize = true, Location = new Point(155, 65)
        };
        _headerPanel.Controls.Add(titleLabel);
        _headerPanel.Controls.Add(subtitleLabel);

        // 窗口控制按钮（放在 header 面板内，确保在渐变层之上）
        var btnMin = new Button
        {
            Text = "—", Width = 28, Height = 28,
            FlatStyle = FlatStyle.Flat, ForeColor = Color.White,
            Font = new Font("微软雅黑", 10f, FontStyle.Bold), Cursor = Cursors.Hand
        };
        btnMin.FlatAppearance.BorderSize = 0;
        btnMin.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 255, 255, 255);
        _toolTip.SetToolTip(btnMin, "最小化");
        btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;

        var btnClose = new Button
        {
            Text = "✕", Width = 28, Height = 28,
            FlatStyle = FlatStyle.Flat, ForeColor = Color.White,
            Font = new Font("微软雅黑", 10f), Cursor = Cursors.Hand
        };
        btnClose.FlatAppearance.BorderSize = 0;
        btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(200, 255, 80, 80);
        _toolTip.SetToolTip(btnClose, "关闭");
        btnClose.Click += (s, e) => { _client.Disconnect(); Application.Exit(); };

        // 锚定到右上角
        btnClose.Location = new Point(_headerPanel.Width - 34, 8);
        btnMin.Location = new Point(_headerPanel.Width - 66, 8);
        _headerPanel.Resize += (s, e) =>
        {
            btnClose.Left = _headerPanel.Width - 34;
            btnMin.Left = _headerPanel.Width - 66;
        };
        _headerPanel.Controls.Add(btnMin);
        _headerPanel.Controls.Add(btnClose);

        var contentPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(50, 24, 50, 16) };
        var formLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6
        };
        formLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        formLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _txtUsername = new Guna2TextBox
        {
            PlaceholderText = "请输入用户名", Dock = DockStyle.Fill,
            BorderRadius = 8, Animated = true, Font = new Font("微软雅黑", 11f)
        };
        _txtPassword = new Guna2TextBox
        {
            PlaceholderText = "请输入密码", Dock = DockStyle.Fill,
            BorderRadius = 8, Animated = true,
            PasswordChar = '●', UseSystemPasswordChar = true,
            Font = new Font("微软雅黑", 11f)
        };
        _txtNickname = new Guna2TextBox
        {
            PlaceholderText = "请输入昵称", Dock = DockStyle.Fill,
            BorderRadius = 8, Animated = true,
            Visible = false, Font = new Font("微软雅黑", 11f)
        };
        _btnAction = new Guna2Button
        {
            Text = "登录", Dock = DockStyle.Fill,
            BorderRadius = 8, FillColor = Color.FromArgb(0, 122, 204),
            Font = new Font("微软雅黑", 12f, FontStyle.Bold), ForeColor = Color.White,
            Cursor = Cursors.Hand
        };
        _btnAction.Click += BtnAction_Click;
        _btnSwitch = new Guna2Button
        {
            Text = "还没有账号？立即注册", Dock = DockStyle.Fill,
            BorderRadius = 8, FillColor = Color.Transparent,
            Font = new Font("微软雅黑", 10f),
            ForeColor = Color.FromArgb(0, 122, 204),
            BorderColor = Color.FromArgb(0, 122, 204), BorderThickness = 1,
            Cursor = Cursors.Hand
        };
        _btnSwitch.Click += (s, e) => ToggleMode();
        _lblStatus = new Label
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopCenter,
            ForeColor = Color.Gray, Font = new Font("微软雅黑", 9f), AutoEllipsis = true
        };

        formLayout.Controls.Add(_txtUsername, 0, 0);
        formLayout.Controls.Add(_txtPassword, 0, 1);
        formLayout.Controls.Add(_txtNickname, 0, 2);
        formLayout.Controls.Add(_btnAction, 0, 3);
        formLayout.Controls.Add(_btnSwitch, 0, 4);
        formLayout.Controls.Add(_lblStatus, 0, 5);
        contentPanel.Controls.Add(formLayout);

        LayoutHelper.AddDocked(this, contentPanel, _headerPanel);
        LayoutHelper.EnableFormDrag(this, _headerPanel);
    }

    private void ToggleMode()
    {
        _isLoginMode = !_isLoginMode;
        if (_isLoginMode)
        {
            _btnAction.Text = "登录"; _btnSwitch.Text = "还没有账号？立即注册";
            _txtNickname.Visible = false;
            Text = "Chat - 登录";
        }
        else
        {
            _btnAction.Text = "注册"; _btnSwitch.Text = "已有账号？去登录";
            _txtNickname.Visible = true;
            Text = "Chat - 注册";
        }
    }

    private async void BtnAction_Click(object? sender, EventArgs e)
    {
        var username = _txtUsername.Text.Trim();
        var password = _txtPassword.Text.Trim();

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            _lblStatus.Text = "请填写用户名和密码"; return;
        }

        _btnAction.Enabled = false;
        _lblStatus.Text = _isLoginMode ? "正在连接服务器..." : "正在注册...";

        try
        {
            if (!_client.IsConnected)
            {
                var connected = await _client.ConnectAsync("127.0.0.1", 8888);
                if (!connected) { _lblStatus.Text = "无法连接到服务器"; _btnAction.Enabled = true; return; }
            }

            if (_isLoginMode)
            {
                await _client.SendAsync(nameof(MessageType.Login),
                    new LoginRequest { Username = username, Password = password });
            }
            else
            {
                await _client.SendAsync(nameof(MessageType.Register),
                    new RegisterRequest { Username = username, Password = password, Nickname = _txtNickname.Text.Trim() });
            }
        }
        catch (Exception ex)
        {
            _lblStatus.Text = $"连接失败: {ex.Message}";
            _btnAction.Enabled = true;
        }
    }

    private void OnResponseReceived(string type, JsonElement? payload)
    {
        this.BeginInvoke(() =>
        {
            _btnAction.Enabled = true;

            if (type == nameof(MessageType.LoginResponse))
            {
                var resp = MessageSerializer.ExtractPayload<LoginResponse>(payload);
                if (resp != null && resp.Success)
                {
                    _client.UserId = resp.UserId;
                    _client.Username = _txtUsername.Text.Trim();
                    _client.Nickname = resp.Nickname;
                    _dispatcher.SetCurrentUser(resp.UserId);

                    var mainForm = new MainForm(_client, _dispatcher);
                    mainForm.Show();
                    Hide();
                }
                else
                {
                    _lblStatus.Text = resp?.Message ?? "登录失败";
                }
            }
            else if (type == nameof(MessageType.RegisterResponse))
            {
                var resp = MessageSerializer.ExtractPayload<RegisterResponse>(payload);
                _lblStatus.Text = resp?.Message ?? "注册结果未知";
                if (resp != null && resp.Success)
                {
                    ToggleMode();
                    _lblStatus.Text = "注册成功，请登录";
                }
            }
        });
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _dispatcher.ForceLogoutReceived -= OnForceLogout;
        _client.Dispose();
        base.OnFormClosed(e);
    }
}
