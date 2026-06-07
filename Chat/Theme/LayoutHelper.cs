using ChatClient.Controls;
using System.Runtime.InteropServices;

namespace ChatClient.Theme;

/// <summary>
/// WinForms 布局辅助：按正确 Z 序添加 Dock 控件，避免相互覆盖
/// </summary>
public static class LayoutHelper
{
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    /// <summary>
    /// 通过标题栏等区域拖动无边框窗体（兼容 Guna2 圆角控件）
    /// </summary>
    public static void EnableFormDrag(Form form, params Control[] dragAreas)
    {
        foreach (var area in dragAreas)
        {
            area.MouseDown += (_, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(form.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            };
        }
    }

    /// <summary>
    /// 显示提示对话框，避免反序列化失败时出现空白内容
    /// </summary>
    public static void ShowPrompt(IWin32Window? owner, string? message, string title = "提示")
    {
        var text = string.IsNullOrWhiteSpace(message) ? "操作已完成" : message;
        if (owner != null)
            MessageBox.Show(owner, text, title);
        else
            MessageBox.Show(text, title);
    }
    /// <summary>
    /// 按 WinForms Dock 规则添加控件（先 Fill/内容，再 Bottom/侧边，最后 Top）
    /// </summary>
    public static void AddDocked(Control parent, params Control[] controls)
    {
        parent.SuspendLayout();
        foreach (var control in controls)
            parent.Controls.Add(control);
        parent.ResumeLayout(true);
    }

    /// <summary>
    /// 标题栏标签：窗口缩小时自动省略，避免与右侧按钮重叠
    /// </summary>
    public static void BindTitleLabel(Label label, Control titleBar, int reservedRight, int left = 15)
    {
        label.AutoEllipsis = true;
        label.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        label.Location = new Point(left, label.Top);
        void UpdateWidth()
        {
            var width = titleBar.ClientSize.Width - reservedRight - left - 8;
            if (width < 40) width = 40;
            label.Width = width;
        }
        titleBar.Resize += (_, _) => UpdateWidth();
        UpdateWidth();
    }

    /// <summary>
    /// 水平搜索栏：文本框与按钮并排，随面板宽度自适应
    /// </summary>
    public static void LayoutHorizontalPair(Control container, Control primary, Control secondary, int gap = 8, int verticalPad = 7)
    {
        primary.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        secondary.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        void UpdateLayout()
        {
            var area = container is Panel p ? p.DisplayRectangle : container.ClientRectangle;
            primary.Top = area.Top + verticalPad;
            secondary.Top = area.Top + verticalPad;
            secondary.Left = area.Right - secondary.Width;
            primary.Left = area.Left;
            primary.Width = Math.Max(80, secondary.Left - area.Left - gap);
        }

        container.Resize += (_, _) => UpdateLayout();
        container.Layout += (_, _) => UpdateLayout();
        UpdateLayout();
        secondary.BringToFront();
    }

    /// <summary>
    /// 将可滚动面板滚到最底部（显示最新消息），需在布局完成后调用
    /// </summary>
    public static void ScrollPanelToBottom(ScrollableControl panel)
    {
        if (panel.Controls.Count == 0) return;

        panel.PerformLayout();
        var last = panel.Controls[panel.Controls.Count - 1];
        panel.ScrollControlIntoView(last);

        if (panel.VerticalScroll.Visible)
            panel.VerticalScroll.Value = panel.VerticalScroll.Maximum;
    }

    /// <summary>
    /// 窗体显示后滚到消息面板底部
    /// </summary>
    public static void BindScrollToBottomOnShown(Form form, ScrollableControl panel)
    {
        void Scroll()
        {
            if (panel.IsDisposed) return;
            ScrollPanelToBottom(panel);
        }

        form.Shown += (_, _) =>
        {
            Scroll();
            form.BeginInvoke(Scroll);
        };
    }

    /// <summary>
    /// 标题行：主标题 + 副标题（数量等）横向排列，避免重叠
    /// </summary>
    public static Panel CreateSectionHeader(string title, out Label countLabel)
    {
        var header = new Panel { Height = 36, Dock = DockStyle.Top, BackColor = Color.Transparent };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(5, 6, 5, 0),
            BackColor = Color.Transparent
        };
        var lblTitle = new Label
        {
            Text = title,
            Font = new Font("微软雅黑", 12f, FontStyle.Bold),
            ForeColor = ThemeManager.Current.ForeColor,
            AutoSize = true,
            Margin = new Padding(0)
        };
        countLabel = new Label
        {
            Text = "",
            Font = new Font("微软雅黑", 9f),
            ForeColor = Color.Gray,
            AutoSize = true,
            Margin = new Padding(8, 4, 0, 0)
        };
        flow.Controls.Add(lblTitle);
        flow.Controls.Add(countLabel);
        header.Controls.Add(flow);
        return header;
    }

    /// <summary>
    /// 底部输入栏：文本框 + 右侧按钮组，避免重叠
    /// </summary>
    public static void LayoutInputBar(Control bar, Control input, params Control[] rightButtons)
    {
        input.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        input.Top = 10;
        input.Left = 10;
        foreach (var btn in rightButtons)
        {
            btn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btn.Top = 10;
        }

        void UpdateLayout()
        {
            var right = bar.ClientSize.Width - 10;
            for (var i = rightButtons.Length - 1; i >= 0; i--)
            {
                rightButtons[i].Left = right - rightButtons[i].Width;
                right -= rightButtons[i].Width + 6;
            }
            input.Width = Math.Max(80, right - input.Left);
        }

        bar.Resize += (_, _) => UpdateLayout();
        UpdateLayout();
    }

    /// <summary>
    /// 结果列表项：左侧信息 + 右侧操作按钮
    /// </summary>
    public static void LayoutResultRow(Panel row, Label primary, Label? secondary, Control actionButton, int buttonWidth = 60)
    {
        primary.AutoEllipsis = true;
        primary.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        primary.Location = new Point(5, 5);

        if (secondary != null)
        {
            secondary.AutoEllipsis = true;
            secondary.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            secondary.Location = new Point(5, 28);
        }

        actionButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        actionButton.Width = buttonWidth;

        void UpdateLayout()
        {
            actionButton.Left = row.ClientSize.Width - buttonWidth - 5;
            actionButton.Top = (row.Height - actionButton.Height) / 2;
            var textRight = actionButton.Left - 8;
            primary.Width = Math.Max(40, textRight - primary.Left);
            if (secondary != null)
                secondary.Width = Math.Max(40, textRight - secondary.Left);
        }

        row.Resize += (_, _) => UpdateLayout();
        UpdateLayout();
    }

    /// <summary>纵向滚动条占用宽度（AutoScroll 时始终预留，避免子项过宽触发横向滚动）</summary>
    private static int GetVerticalScrollBarReserve(ScrollableControl panel)
    {
        if (panel.AutoScroll)
            return SystemInformation.VerticalScrollBarWidth;
        return panel.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
    }

    /// <summary>计算 FlowLayoutPanel 子项可用宽度（避免触发横向滚动条）</summary>
    public static int GetFlowItemWidth(FlowLayoutPanel panel)
    {
        var scrollBar = GetVerticalScrollBarReserve(panel);
        var width = panel.ClientSize.Width - panel.Padding.Horizontal - scrollBar - 2;
        return Math.Max(100, width);
    }

    /// <summary>禁用 FlowLayoutPanel 横向滚动条并重置横向偏移</summary>
    public static void SuppressHorizontalScroll(FlowLayoutPanel panel)
    {
        if (panel.HorizontalScroll.Visible || panel.HorizontalScroll.Value > 0)
        {
            var y = panel.VerticalScroll.Visible ? panel.VerticalScroll.Value : 0;
            panel.AutoScrollPosition = new Point(0, -y);
        }

        panel.HorizontalScroll.Value = 0;
        panel.HorizontalScroll.Enabled = false;
        panel.HorizontalScroll.Visible = false;
        panel.HorizontalScroll.Maximum = 0;

        if (panel.AutoScrollMinSize.Width > panel.ClientSize.Width)
            panel.AutoScrollMinSize = new Size(0, panel.AutoScrollMinSize.Height);
    }

    /// <summary>
    /// FlowLayoutPanel 子项宽度随容器变化，仅保留纵向滚动
    /// </summary>
    public static void BindFlowItemWidth(FlowLayoutPanel panel, Action<int> setWidth)
    {
        var lastWidth = -1;

        void Update()
        {
            var w = GetFlowItemWidth(panel);
            if (w != lastWidth)
            {
                lastWidth = w;
                setWidth(w);
            }
            SuppressHorizontalScroll(panel);
        }

        panel.Resize += (_, _) => Update();
        panel.Layout += (_, _) => Update();
        panel.ControlAdded += (_, _) => Update();
        Update();
    }

    /// <summary>消息面板宽度随容器变化（与主界面好友列表相同的 BindFlowItemWidth 机制）</summary>
    public static void BindMessageBubblePanel(FlowLayoutPanel panel)
    {
        BindFlowItemWidth(panel, w =>
        {
            panel.SuspendLayout();
            foreach (Control c in panel.Controls)
            {
                switch (c)
                {
                    case ChatBubble cb:
                        c.Width = w;
                        c.Height = cb.GetPreferredSize(new Size(w, 0)).Height;
                        break;
                    case FileBubble fb:
                        c.Width = w;
                        c.Height = fb.GetPreferredSize(new Size(w, 0)).Height;
                        fb.RefreshDisplay();
                        break;
                }
            }
            panel.ResumeLayout(true);
        });
    }
}
