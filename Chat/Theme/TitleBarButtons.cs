using ChatClient.Controls;

namespace ChatClient.Theme;

/// <summary>
/// 无边框窗体标题栏按钮
/// </summary>
public static class TitleBarButtons
{
    public const int StandardSize = 32;
    public const int ThemeSize = 36;
    public const int ButtonGap = 8;
    public const int RightMargin = 10;

    public enum Kind
    {
        Minimize,
        Maximize,
        Restore,
        Close,
        Theme
    }

    public static TitleBarIconButton Create(Kind kind, int size = StandardSize)
    {
        var isTheme = kind == Kind.Theme;
        var buttonSize = isTheme ? ThemeSize : size;

        var (fill, fore) = kind switch
        {
            Kind.Close => (Color.FromArgb(180, 255, 80, 80), Color.White),
            _ => (Color.FromArgb(80, 255, 255, 255), Color.White)
        };

        var iconKind = kind == Kind.Restore ? Kind.Maximize : kind;

        return new TitleBarIconButton
        {
            IconKind = iconKind,
            FillColor = fill,
            IconColor = fore,
            Width = buttonSize,
            Height = buttonSize
        };
    }

    public static void SetMaximized(TitleBarIconButton btn, bool maximized) =>
        btn.SetMaximized(maximized);

    public static void WireMaximizeToggle(Form form, TitleBarIconButton btnMax)
    {
        void Sync() => SetMaximized(btnMax, form.WindowState == FormWindowState.Maximized);

        btnMax.Click += (_, _) =>
        {
            form.WindowState = form.WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal
                : FormWindowState.Maximized;
            Sync();
        };
        form.Resize += (_, _) => Sync();
    }

    /// <summary>自左向右排列（参数顺序即视觉从左到右）</summary>
    public static int LayoutLeftToRight(Control container, int top, params TitleBarIconButton[] buttons)
    {
        var x = 0;
        foreach (var btn in buttons)
        {
            btn.Top = top;
            btn.Left = x;
            x += btn.Width + ButtonGap;
        }
        return Math.Max(0, x - ButtonGap);
    }

    /// <summary>靠右排列（参数从左到右：最小化、最大化、关闭）</summary>
    public static void LayoutRightToLeft(Control bar, int top, params TitleBarIconButton[] buttons)
    {
        var x = bar.ClientSize.Width - RightMargin;
        for (var i = buttons.Length - 1; i >= 0; i--)
        {
            var btn = buttons[i];
            x -= btn.Width;
            btn.Top = top;
            btn.Left = x;
            x -= ButtonGap;
        }
    }

    public static void BindRightAligned(Control bar, int top, params TitleBarIconButton[] buttons)
    {
        void Layout() => LayoutRightToLeft(bar, top, buttons);
        bar.Resize += (_, _) => Layout();
        Layout();
    }
}
