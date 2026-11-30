using System;
using System.Drawing;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.IoT.Views;

public partial class IoTDashboardView : UserControl
{
    private const int CompactWidth = 820;

    public IoTDashboardView()
    {
        FeaturePage.Demand(Permission.ViewIoT);
        InitializeComponent();
        FeaturePage.Attach(this, "Thiết bị & cảm biến",
            "Theo dõi môi trường và điều khiển thiết bị trong vườn. Dữ liệu minh họa; chưa kết nối IoT.",
            new FeatureTab("Giám sát", BuildDashboard()));
    }

    private Control BuildDashboard()
    {
        bool canControl = AuthorizationService.HasPermission(Permission.UpdateDeviceStatus);
        var viewport = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppColors.Background,
            Padding = Padding.Empty
        };
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppColors.Background,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var notice = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Bản xem trước · Nút điều khiển chỉ đổi trạng thái trên giao diện, chưa tác động thiết bị thật.",
            BackColor = AppColors.Highlight,
            ForeColor = AppColors.TextSecondary,
            Font = AppFonts.Small,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 4, 12, 4),
            Margin = new Padding(0, 0, 0, 12),
            AutoEllipsis = true
        };

        var soilCard = BuildSoilCard(canControl);
        var lightCard = BuildLightCard();
        var airCard = BuildAirCard(canControl);
        var ledCard = BuildLedCard(canControl);
        var deviceCard = BuildDeviceCard(canControl);
        var cameraCard = BuildCameraCard();
        var sensorGrid = new TableLayoutPanel { Dock = DockStyle.Top, Margin = Padding.Empty };
        var controlGrid = new TableLayoutPanel { Dock = DockStyle.Top, Margin = Padding.Empty };

        stack.Controls.Add(notice, 0, 0);
        stack.Controls.Add(sensorGrid, 0, 1);
        stack.Controls.Add(controlGrid, 0, 2);
        stack.Controls.Add(cameraCard, 0, 3);
        viewport.Controls.Add(stack);

        void UpdateLayout(object? sender, EventArgs args)
        {
            int width = Math.Max(1, viewport.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6);
            bool compact = width < CompactWidth;
            stack.Width = width;
            ConfigureSensorGrid(sensorGrid, soilCard, lightCard, airCard, compact);
            ConfigureControlGrid(controlGrid, ledCard, deviceCard, compact);
        }

        viewport.Resize += UpdateLayout;
        UpdateLayout(viewport, EventArgs.Empty);
        return viewport;
    }

    private static void ConfigureSensorGrid(
        TableLayoutPanel grid,
        Control soil,
        Control light,
        Control air,
        bool compact)
    {
        grid.SuspendLayout();
        grid.SetColumnSpan(soil, 1);
        grid.SetRowSpan(soil, 1);
        grid.SetColumnSpan(light, 1);
        grid.SetRowSpan(light, 1);
        grid.SetColumnSpan(air, 1);
        grid.SetRowSpan(air, 1);
        grid.Controls.Clear();
        grid.ColumnStyles.Clear();
        grid.RowStyles.Clear();
        grid.ColumnCount = compact ? 1 : 2;
        grid.RowCount = compact ? 3 : 2;
        grid.BackColor = AppColors.Background;

        if (compact)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 350));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
            grid.Height = 800;
            grid.Controls.Add(soil, 0, 0);
            grid.Controls.Add(light, 0, 1);
            grid.Controls.Add(air, 0, 2);
        }
        else
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
            grid.Height = 450;
            grid.Controls.Add(soil, 0, 0);
            grid.SetRowSpan(soil, 2);
            grid.Controls.Add(light, 1, 0);
            grid.Controls.Add(air, 1, 1);
        }

        foreach (Control card in grid.Controls)
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, compact ? 0 : 12, 12);
        }
        grid.ResumeLayout(true);
    }

    private static void ConfigureControlGrid(
        TableLayoutPanel grid,
        Control leds,
        Control devices,
        bool compact)
    {
        grid.SuspendLayout();
        grid.Controls.Clear();
        grid.ColumnStyles.Clear();
        grid.RowStyles.Clear();
        grid.ColumnCount = compact ? 1 : 2;
        grid.RowCount = compact ? 2 : 1;
        grid.BackColor = AppColors.Background;

        if (compact)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 440));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 320));
            grid.Height = 760;
            grid.Controls.Add(leds, 0, 0);
            grid.Controls.Add(devices, 0, 1);
        }
        else
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 390));
            grid.Height = 390;
            grid.Controls.Add(leds, 0, 0);
            grid.Controls.Add(devices, 1, 0);
        }

        foreach (Control card in grid.Controls)
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, compact ? 0 : 12, 12);
        }
        grid.ResumeLayout(true);
    }

    private static CardPanel BuildSoilCard(bool canControl)
    {
        var toggle = CreateToggle("Cảm biến độ ẩm đất", canControl, true);
        var status = CreateStatusLabel(toggle, "Đang hoạt động", "Đã tắt");
        var body = CreateBodyTable(3);
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(CreateStatusRow(status, toggle), 0, 0);
        body.Controls.Add(CreateSoilReading(), 0, 1);
        body.Controls.Add(CreateChart(new[] { 36f, 38f, 35f, 42f, 40f, 45f, 43f, 47f, 44f }), 0, 2);
        return CreateCard("Độ ẩm đất", "ĐA-01 · Luống A1", body);
    }

    private static Control CreateSoilReading()
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        var value = new Label
        {
            Dock = DockStyle.Fill,
            Text = "34%  ·  Ngưỡng 30–65%",
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        var updated = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Trong ngưỡng cho phép\nCập nhật 10:42",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleRight
        };
        row.Controls.Add(value, 0, 0);
        row.Controls.Add(updated, 1, 0);
        return row;
    }

    private static CardPanel BuildLightCard()
    {
        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        body.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "●  Sáng\n1.280 lux",
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.Primary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        body.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Cảm biến AS-02\nĐang hoạt động",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleRight
        }, 1, 0);
        return CreateCard("Cảm biến ánh sáng", "AS-02 · Khu trồng A", body);
    }

    private static CardPanel BuildAirCard(bool canControl)
    {
        var toggle = CreateToggle("Cảm biến nhiệt độ và độ ẩm không khí", canControl, true);
        var status = CreateStatusLabel(toggle, "Đang hoạt động", "Đã tắt");
        var readings = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        readings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        readings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        readings.Controls.Add(CreateMetric("Nhiệt độ", "28,4°C"), 0, 0);
        readings.Controls.Add(CreateMetric("Độ ẩm", "68%"), 1, 0);

        var chartArea = CreateBodyTable(3);
        chartArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        chartArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        chartArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        chartArea.Controls.Add(CreateStatusRow(status, toggle), 0, 0);
        chartArea.Controls.Add(readings, 0, 1);
        chartArea.Controls.Add(CreateAirChart(), 0, 2);
        return CreateCard("Nhiệt độ & độ ẩm không khí", "KK-03 · Nhà kính A", chartArea);
    }

    private static Control CreateAirChart()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        layout.Controls.Add(CreateChart(
            new[] { 25f, 26f, 25.5f, 28f, 27f, 29f, 28.4f },
            new[] { 63f, 66f, 65f, 70f, 68f, 72f, 68f }), 0, 0);
        var legend = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        legend.Controls.Add(CreateLegend("● Nhiệt độ", AppColors.Primary));
        legend.Controls.Add(CreateLegend("● Độ ẩm", AppColors.Info));
        layout.Controls.Add(legend, 0, 1);
        return layout;
    }

    private static Label CreateLegend(string text, Color color) => new()
    {
        AutoSize = true,
        Text = text,
        Font = AppFonts.Small,
        ForeColor = color,
        Margin = new Padding(0, 2, 14, 0)
    };

    private static CardPanel BuildLedCard(bool canControl)
    {
        var body = CreateBodyTable(3);
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 33.34F));
        body.Controls.Add(CreateLedRow("Đèn LED xanh", AppColors.Primary, canControl, true, true, 18, 22), 0, 0);
        body.Controls.Add(CreateLedRow("Đèn LED đỏ", AppColors.Error, canControl, false, true, 18, 20), 0, 1);
        body.Controls.Add(CreateLedRow("Đèn trộn màu", Color.FromArgb(196, 146, 44), canControl, true, false, 18, 22), 0, 2);
        return CreateCard("Đèn LED", "Bật/tắt thủ công hoặc thiết lập lịch hoạt động.", body);
    }

    private static Control CreateLedRow(
        string title,
        Color indicatorColor,
        bool canControl,
        bool initiallyOn,
        bool useSchedule,
        int startHour,
        int endHour)
    {
        var layout = CreateBodyTable(2);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var toggle = CreateToggle(title, canControl, initiallyOn);
        var status = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 28));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        var description = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        description.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        description.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        description.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        description.Controls.Add(status, 0, 1);
        details.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "●",
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = indicatorColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        details.Controls.Add(description, 1, 0);
        details.Controls.Add(toggle, 2, 0);
        toggle.Anchor = AnchorStyles.Right;

        var schedule = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = AppColors.Card,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        var scheduled = new CheckBox
        {
            Text = "Theo lịch",
            Checked = useSchedule,
            AutoSize = true,
            Enabled = canControl,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary,
            Margin = new Padding(0, 8, 8, 0)
        };
        var start = CreateTimePicker(startHour);
        var end = CreateTimePicker(endHour);
        schedule.Controls.Add(scheduled);
        AddTimeField(schedule, "Từ", start);
        AddTimeField(schedule, "Đến", end);

        void RefreshStatus(object? sender, EventArgs args)
        {
            bool on = toggle.Checked;
            string mode = scheduled.Checked
                ? $"Theo lịch · {start.Value:HH:mm}–{end.Value:HH:mm}"
                : "Thủ công";
            status.Text = (on ? "Đang bật" : "Đang tắt") + " · " + mode;
            status.ForeColor = on ? AppColors.TextSecondary : AppColors.TextMuted;
            start.Enabled = canControl && scheduled.Checked;
            end.Enabled = canControl && scheduled.Checked;
        }

        toggle.CheckedChanged += RefreshStatus;
        scheduled.CheckedChanged += RefreshStatus;
        start.ValueChanged += RefreshStatus;
        end.ValueChanged += RefreshStatus;
        RefreshStatus(null, EventArgs.Empty);

        layout.Controls.Add(details, 0, 0);
        layout.Controls.Add(schedule, 0, 1);
        return layout;
    }

    private static void AddTimeField(FlowLayoutPanel parent, string label, DateTimePicker picker)
    {
        parent.Controls.Add(new Label
        {
            AutoSize = true,
            Text = label,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            Margin = new Padding(0, 8, 4, 0)
        });
        parent.Controls.Add(picker);
    }

    private static DateTimePicker CreateTimePicker(int hour) => new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "HH:mm",
        ShowUpDown = true,
        Value = DateTime.Today.AddHours(hour),
        Width = 76,
        Height = 30,
        Font = AppFonts.Small,
        Enabled = false,
        Margin = new Padding(0, 4, 8, 0)
    };

    private static CardPanel BuildDeviceCard(bool canControl)
    {
        var body = CreateBodyTable(5);
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var pumpToggle = CreateToggle("Máy bơm nước", canControl, false);
        var pumpStatus = CreateDeviceRow("Máy bơm nước", "Đang tắt · Bơm số 1", pumpToggle);
        pumpToggle.CheckedChanged += (_, _) =>
            pumpStatus.Subtitle.Text = pumpToggle.Checked ? "Đang bật · Bơm số 1" : "Đang tắt · Bơm số 1";

        var buzzerToggle = CreateToggle("Còi báo hiệu", canControl, true);
        var buzzerStatus = CreateDeviceRow("Còi báo hiệu", "Đang bật cảnh báo", buzzerToggle);
        buzzerToggle.CheckedChanged += (_, _) =>
            buzzerStatus.Subtitle.Text = buzzerToggle.Checked ? "Đang bật cảnh báo" : "Đã tắt cảnh báo";

        var sensorSelect = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppFonts.Small,
            BackColor = AppColors.Card,
            ForeColor = AppColors.TextPrimary,
            Enabled = canControl,
            Margin = new Padding(0, 2, 0, 4)
        };
        sensorSelect.Items.AddRange(new object[]
        {
            "Độ ẩm đất",
            "Nhiệt độ không khí",
            "Độ ẩm không khí",
            "Ánh sáng"
        });
        sensorSelect.SelectedIndex = 0;
        var directionSelect = new ComboBox
        {
            Width = 112,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppFonts.Small,
            BackColor = AppColors.Card,
            ForeColor = AppColors.TextPrimary,
            Enabled = canControl,
            Margin = new Padding(0, 3, 8, 0)
        };
        directionSelect.Items.AddRange(new object[] { "Dưới ngưỡng", "Trên ngưỡng" });
        directionSelect.SelectedIndex = 0;
        var threshold = new NumericUpDown
        {
            Width = 88,
            Minimum = 0,
            Maximum = 10000,
            Value = 30,
            Font = AppFonts.Body,
            Enabled = canControl,
            Margin = new Padding(0, 3, 8, 0)
        };
        var unit = new Label
        {
            AutoSize = true,
            Text = "%",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            Margin = new Padding(0, 8, 0, 0)
        };
        sensorSelect.SelectedIndexChanged += (_, _) =>
        {
            unit.Text = sensorSelect.SelectedIndex == 1 ? "°C" :
                sensorSelect.SelectedIndex == 3 ? "lux" : "%";
            directionSelect.SelectedIndex = sensorSelect.SelectedIndex == 1 ? 1 : 0;
        };

        var thresholdRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        thresholdRow.Controls.Add(directionSelect);
        thresholdRow.Controls.Add(threshold);
        thresholdRow.Controls.Add(unit);

        body.Controls.Add(pumpStatus.Layout, 0, 0);
        body.Controls.Add(buzzerStatus.Layout, 0, 1);
        body.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Phát còi khi sự cố",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 2);
        body.Controls.Add(sensorSelect, 0, 3);
        body.Controls.Add(thresholdRow, 0, 4);
        return CreateCard("Thiết bị khác", "Bơm nước và cấu hình còi cảnh báo.", body);
    }

    private static (Control Layout, Label Subtitle) CreateDeviceRow(
        string title,
        string subtitle,
        ToggleSwitch toggle)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        var text = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        text.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        text.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var titleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var subtitleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };
        text.Controls.Add(titleLabel, 0, 0);
        text.Controls.Add(subtitleLabel, 0, 1);
        row.Controls.Add(text, 0, 0);
        row.Controls.Add(toggle, 1, 0);
        toggle.Anchor = AnchorStyles.Right;
        return (row, subtitleLabel);
    }

    private static CardPanel BuildCameraCard()
    {
        var body = new PictureBox
        {
            Dock = DockStyle.Fill,
            Image = UiAssets.LoginBackground,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = AppColors.Background,
            AccessibleName = "Ảnh minh họa khu vườn; camera chưa kết nối"
        };
        return CreateCard("Camera theo dõi vườn", "Ảnh minh họa · camera chưa kết nối trực tiếp.", body, 270);
    }

    private static CardPanel CreateCard(string title, string subtitle, Control body, int height = 0)
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            Margin = Padding.Empty,
            MinimumSize = new Size(0, height)
        };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);
        content.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 1);
        body.Dock = DockStyle.Fill;
        body.Margin = new Padding(0, 4, 0, 0);
        content.Controls.Add(body, 0, 2);
        card.Controls.Add(content);
        return card;
    }

    private static TableLayoutPanel CreateBodyTable(int rows)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = rows,
            BackColor = AppColors.Card,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return table;
    }

    private static Control CreateMetric(string title, string value)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = value,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        return layout;
    }

    private static Control CreateChart(float[] values, float[]? secondaryValues = null)
    {
        var chart = new SimpleLineChart
        {
            Dock = DockStyle.Fill,
            Values = values,
            SecondaryValues = secondaryValues ?? Array.Empty<float>(),
            LineColor = AppColors.Primary,
            SecondaryLineColor = AppColors.Info,
            BackColor = AppColors.Card,
            MinimumSize = new Size(0, 90)
        };
        return chart;
    }

    private static TableLayoutPanel CreateStatusRow(Label status, ToggleSwitch toggle)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        status.TextAlign = ContentAlignment.MiddleRight;
        row.Controls.Add(status, 0, 0);
        row.Controls.Add(toggle, 1, 0);
        toggle.Anchor = AnchorStyles.Right;
        return row;
    }

    private static Label CreateStatusLabel(ToggleSwitch toggle, string enabledText, string disabledText)
    {
        var status = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            TextAlign = ContentAlignment.MiddleRight
        };
        void Refresh(object? sender, EventArgs args)
        {
            status.Text = "●  " + (toggle.Checked ? enabledText : disabledText);
            status.ForeColor = toggle.Checked ? AppColors.Success : AppColors.TextMuted;
        }
        toggle.CheckedChanged += Refresh;
        Refresh(null, EventArgs.Empty);
        return status;
    }

    private static ToggleSwitch CreateToggle(string accessibleName, bool enabled, bool isChecked)
    {
        return new ToggleSwitch
        {
            AccessibleName = accessibleName,
            Checked = isChecked,
            Enabled = enabled,
            Width = 88,
            Height = 34,
            Margin = new Padding(2)
        };
    }
}
