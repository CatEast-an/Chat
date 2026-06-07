namespace ChatClient.Theme;

/// <summary>
/// 主题配色
/// </summary>
public record ThemeColors
{
    public Color BackColor { get; init; }
    public Color ForeColor { get; init; }
    public Color SidebarBack { get; init; }
    public Color InputBack { get; init; }
    public Color Accent { get; init; }
    public Color BubbleSelf { get; init; }
    public Color BubbleOther { get; init; }
    public Color BubbleSelfText { get; init; }
    public Color BubbleOtherText { get; init; }
    public Color OnlineDot { get; init; }
    public Color OfflineDot { get; init; }
    public Color PanelBack { get; init; }
    public Color MessageAreaBack { get; init; }
}

/// <summary>
/// 主题管理器：亮色/暗色切换
/// </summary>
public static class ThemeManager
{
    public static ThemeColors LightTheme { get; } = new()
    {
        BackColor = Color.White,
        ForeColor = Color.FromArgb(30, 30, 30),
        SidebarBack = Color.FromArgb(45, 45, 48),
        InputBack = Color.FromArgb(245, 245, 245),
        Accent = Color.FromArgb(0, 122, 204),
        BubbleSelf = Color.FromArgb(0, 122, 204),
        BubbleOther = Color.FromArgb(229, 229, 234),
        BubbleSelfText = Color.White,
        BubbleOtherText = Color.FromArgb(30, 30, 30),
        OnlineDot = Color.FromArgb(52, 199, 89),
        OfflineDot = Color.Gray,
        PanelBack = Color.FromArgb(250, 250, 250),
        MessageAreaBack = Color.FromArgb(240, 240, 245)
    };

    public static ThemeColors DarkTheme { get; } = new()
    {
        BackColor = Color.FromArgb(30, 30, 30),
        ForeColor = Color.FromArgb(240, 240, 240),
        SidebarBack = Color.FromArgb(20, 20, 22),
        InputBack = Color.FromArgb(60, 60, 62),
        Accent = Color.FromArgb(0, 122, 204),
        BubbleSelf = Color.FromArgb(0, 122, 204),
        BubbleOther = Color.FromArgb(58, 58, 60),
        BubbleSelfText = Color.White,
        BubbleOtherText = Color.FromArgb(240, 240, 240),
        OnlineDot = Color.FromArgb(52, 199, 89),
        OfflineDot = Color.FromArgb(100, 100, 100),
        PanelBack = Color.FromArgb(44, 44, 46),
        MessageAreaBack = Color.FromArgb(37, 37, 38)
    };

    private static ThemeColors _current = LightTheme;
    public static ThemeColors Current => _current;

    public static event Action<ThemeColors>? ThemeChanged;

    public static void ToggleTheme()
    {
        _current = _current == LightTheme ? DarkTheme : LightTheme;
        ThemeChanged?.Invoke(_current);
    }

    public static void ApplyTheme(Control control, ThemeColors theme)
    {
        if (control is Form form)
        {
            form.BackColor = theme.BackColor;
            form.ForeColor = theme.ForeColor;
        }
        else if (control is Label || control is LinkLabel)
        {
            control.BackColor = Color.Transparent;
            // 标题栏/侧边栏上的标签保持白色文字，不变为主题前景色
            if (!IsOnDarkPanel(control))
                control.ForeColor = theme.ForeColor;
        }
        else if (control is TextBox textBox)
        {
            textBox.BackColor = theme.InputBack;
            textBox.ForeColor = theme.ForeColor;
        }
        else if (control is Button btn)
        {
            btn.BackColor = theme.Accent;
            btn.ForeColor = Color.White;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
        }
        else if (control is ListBox listBox)
        {
            listBox.BackColor = theme.InputBack;
            listBox.ForeColor = theme.ForeColor;
        }
        else if (control is Panel || control is FlowLayoutPanel)
        {
            // 根据 Tag 标记决定 Panel 使用哪个主题颜色
            var tag = control.Tag?.ToString();
            control.BackColor = tag switch
            {
                "titlebar" or "sidebar" => theme.SidebarBack,
                "content" => theme.PanelBack,
                "message" => theme.MessageAreaBack,
                _ => control.BackColor  // 无标记则保持原色不变
            };
        }

        foreach (Control child in control.Controls)
        {
            ApplyTheme(child, theme);
        }
    }

    /// <summary>检查控件是否位于深色面板（标题栏/侧边栏）内</summary>
    private static bool IsOnDarkPanel(Control control)
    {
        var parent = control.Parent;
        while (parent != null)
        {
            var tag = parent.Tag?.ToString();
            if (tag == "titlebar" || tag == "sidebar") return true;
            parent = parent.Parent;
        }
        return false;
    }

    public static void ApplyToForm(Form form)
    {
        ApplyTheme(form, _current);
        ThemeChanged += theme =>
        {
            if (!form.IsDisposed)
                form.BeginInvoke(() => ApplyTheme(form, theme));
        };
    }
}
