using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.UI.Theme;

namespace SmartFarm.UI.Controls;

// Shared page composition. Every page gets the same scrollable, DPI-friendly shell.
public static class ViewLayout
{
    public static TableLayoutPanel Page(Control host, string title, string subtitle)
    {
        host.SuspendLayout();
        host.BackColor = AppColors.Background;
        host.Controls.Clear();
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = AppColors.Background };
        var stack = new TableLayoutPanel
        {
            ColumnCount = 1, RowCount = 0, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top,
            Padding = new Padding(22, 15, 22, 18), BackColor = AppColors.Background
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scroll.Controls.Add(stack);
        host.Controls.Add(scroll);
        Add(stack, new FarmBanner(title, subtitle), 185);
        void FitWidth(object? sender, EventArgs args)
        {
            // Smaller windows scroll instead of cutting off headings or form controls.
            int width = Math.Max(940, scroll.ClientSize.Width - 2);
            if (stack.Width != width) stack.Width = width;
        }
        scroll.Resize += FitWidth;
        host.ResumeLayout(true);
        FitWidth(scroll, EventArgs.Empty);
        return stack;
    }

    public static void Add(TableLayoutPanel stack, Control item, int height)
    {
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        item.Dock = DockStyle.Fill;
        item.Margin = new Padding(0, 0, 0, 14);
        stack.Controls.Add(item, 0, stack.RowCount);
        stack.RowCount++;
    }

    public static CardPanel Card(string title, Control? body = null)
    {
        var card = new CardPanel { Padding = new Padding(17) };
        body ??= EmptyState();
        body.Dock = DockStyle.Fill;
        card.Controls.Add(body);
        card.Controls.Add(new Label
        {
            Text = title, Dock = DockStyle.Top, Height = 43, AutoEllipsis = true,
            Font = AppFonts.CardTitle, ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        });
        return card;
    }

    public static Control EmptyState(string message = "Chưa có dữ liệu") => new Label
    {
        Dock = DockStyle.Fill, Text = message, Font = AppFonts.Body,
        ForeColor = AppColors.TextMuted, TextAlign = ContentAlignment.MiddleCenter,
        BackColor = AppColors.Card
    };

    public static TableLayoutPanel Columns(params int[] percentages)
    {
        var table = new TableLayoutPanel { ColumnCount = percentages.Length, RowCount = 1,
            Dock = DockStyle.Fill, BackColor = AppColors.Background };
        foreach (int percent in percentages)
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return table;
    }

    public static void Cells(TableLayoutPanel row, params Control[] controls)
    {
        for (int i = 0; i < controls.Length; i++)
        {
            controls[i].Dock = DockStyle.Fill;
            controls[i].Margin = new Padding(i == 0 ? 0 : 6, 0,
                i == controls.Length - 1 ? 0 : 6, 0);
            row.Controls.Add(controls[i], i, 0);
        }
    }

    public static CardPanel Metric(string title)
    {
        var card = new CardPanel { Padding = new Padding(17) };
        card.Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 29,
            Text = "Chưa có dữ liệu", ForeColor = AppColors.TextMuted, Font = AppFonts.Small });
        card.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "—",
            Font = AppFonts.Metric, ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft });
        card.Controls.Add(new Label { Dock = DockStyle.Top, Height = 30, Text = title,
            Font = AppFonts.Body, AutoEllipsis = true, ForeColor = AppColors.TextSecondary });
        return card;
    }

    public static AppDataGridView Grid(params string[] columns)
    {
        var grid = new AppDataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        foreach (string column in columns)
        {
            int index = grid.Columns.Add(column, column);
            grid.Columns[index].MinimumWidth = 120;
        }
        return grid;
    }

    public static TableLayoutPanel Form(params (string label, Control control)[] fields)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 1, RowCount = fields.Length,
            BackColor = AppColors.Card, Padding = new Padding(3, 2, 8, 2)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < fields.Length; i++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            var group = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
            fields[i].control.Dock = DockStyle.Top;
            fields[i].control.Height = 36;
            group.Controls.Add(fields[i].control);
            group.Controls.Add(new Label { Text = fields[i].label, Dock = DockStyle.Top,
                Height = 27, Font = AppFonts.Small, ForeColor = AppColors.TextSecondary,
                AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft });
            table.Controls.Add(group, 0, i);
        }
        return table;
    }

    public static AppComboBox Select(params string[] options)
    {
        var combo = new AppComboBox();
        combo.Items.AddRange(options);
        if (options.Length > 0) combo.SelectedIndex = 0;
        return combo;
    }

    public static FlowLayoutPanel Tabs(Action<int> change, params string[] names)
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, AutoScroll = true, BackColor = AppColors.Background };
        var buttons = new AppButton[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var button = new AppButton { Text = names[i], Width = Math.Max(140, names[i].Length * 10 + 38),
                Kind = i == 0 ? ButtonKind.Primary : ButtonKind.Secondary,
                Margin = new Padding(0, 2, 8, 2) };
            button.Click += (_, _) =>
            {
                for (int j = 0; j < buttons.Length; j++)
                    buttons[j].Kind = j == index ? ButtonKind.Primary : ButtonKind.Secondary;
                change(index);
            };
            buttons[i] = button;
            bar.Controls.Add(button);
        }
        return bar;
    }

    public static AppButton PendingAction(string title) => new AppButton
    {
        Text = title, Enabled = false, AutoSize = true,
        MinimumSize = new Size(140, 40)
    };

    public static FlowLayoutPanel Actions(params Control[] buttons)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 55,
            FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
            BackColor = AppColors.Card, AutoScroll = true };
        foreach (Control button in buttons) panel.Controls.Add(button);
        return panel;
    }
}
