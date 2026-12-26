using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Dashboard.Models;
using SmartFarm.Dashboard.Services;
using SmartFarm.Data;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Dashboard.Views;

public sealed class OverviewView : UserControl
{
    private readonly DashboardService dashboardService = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly System.Windows.Forms.Timer liveRefreshTimer = new() { Interval = 5000 };
    private readonly System.Collections.Generic.Dictionary<(long GreenhouseId, string SensorType), SensorCardRefs> sensorCards = new();
    private readonly System.Collections.Generic.List<long> renderedGreenhouseIds = new();
    private readonly Label statusLabel;

    private sealed class SensorCardRefs
    {
        public required Label ValueLabel { get; init; }
        public required Panel StatusDot { get; init; }
        public required Label StatusLabel { get; init; }
        public required Label ThresholdLabel { get; init; }
        public required Label TimeLabel { get; init; }
        public required Panel TrendHost { get; init; }
        public SimpleLineChart? TrendChart { get; set; }
    }
    private readonly AppButton refreshButton;
    private readonly Panel contentPanel;
    private readonly TableLayoutPanel contentStack;
    private bool isLoading;
    private bool hasLoaded;
    private bool hasSuccessfulLoad;

    public OverviewView()
    {
        FeaturePage.Demand(Permission.ViewDashboard);
        BackColor = AppColors.Background;
        Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(24, 18, 24, 24),
            BackColor = AppColors.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 12),
            BackColor = AppColors.Background
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        header.Controls.Add(FeaturePage.Header(
            "Tổng quan",
            AppSession.IsAdmin && AppSession.CurrentGreenhouseId is null
                ? "Dữ liệu tổng hợp của tất cả nhà kính."
                : "Dữ liệu của nhà kính được phân công cho tài khoản đang đăng nhập."), 0, 0);

        statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Chưa tải dữ liệu.",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            TextAlign = ContentAlignment.MiddleRight,
            AutoEllipsis = true
        };
        refreshButton = new AppButton
        {
            Text = "Cập nhật",
            Kind = ButtonKind.Secondary,
            Width = 120,
            Height = 38,
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Right
        };
        refreshButton.Click += async (_, _) => await RefreshAsync();

        var headerActions = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            BackColor = AppColors.Background
        };
        headerActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerActions.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        headerActions.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        headerActions.Controls.Add(statusLabel, 0, 0);
        headerActions.Controls.Add(refreshButton, 0, 1);
        header.Controls.Add(headerActions, 1, 0);
        layout.Controls.Add(header, 0, 0);

        contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = AppColors.Background
        };
        contentStack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 0,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        contentStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        contentPanel.Controls.Add(contentStack);
        contentPanel.Resize += (_, _) => FitContentWidth();
        layout.Controls.Add(contentPanel, 0, 1);
        Controls.Add(layout);

        liveRefreshTimer.Tick += async (_, _) =>
        {
            if (Visible && !isLoading && !IsDisposed && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                await RefreshAsync(silent: true);
        };

        Load += (_, _) =>
        {
            if (!hasLoaded && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
            {
                _ = RefreshAsync();
                liveRefreshTimer.Start();
            }
        };
        VisibleChanged += (_, _) =>
        {
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime || IsDisposed)
                return;

            if (Visible)
            {
                liveRefreshTimer.Start();
                if (hasLoaded && !isLoading)
                    _ = RefreshAsync(silent: true);
            }
            else
            {
                liveRefreshTimer.Stop();
            }
        };
        Disposed += (_, _) =>
        {
            liveRefreshTimer.Stop();
            liveRefreshTimer.Dispose();
            lifetime.Cancel();
        };
        FitContentWidth();
        ShowMessage("Đang tải dữ liệu nhà kính...");
    }

    private async Task RefreshAsync(bool silent = false)
    {
        if (isLoading || IsDisposed)
        {
            return;
        }

        using BusyOperation? busy = silent
            ? null
            : AppBusyIndicator.Begin("Đang tải dữ liệu tổng quan...");
        isLoading = true;
        if (!silent)
        {
            refreshButton.Enabled = false;
            statusLabel.Text = "Đang tải dữ liệu từ Supabase và Open-Meteo...";
        }
        if (!hasSuccessfulLoad)
        {
            ShowMessage("Đang tải dữ liệu nhà kính...");
        }

        try
        {
            bool hadSuccessfulLoad = hasSuccessfulLoad;
            var summary = await dashboardService.LoadOverviewAsync(lifetime.Token);
            if (IsDisposed) return;

            bool canUpdateInPlace = silent
                && hadSuccessfulLoad
                && renderedGreenhouseIds.Count == summary.Greenhouses.Count
                && summary.Greenhouses.Select(g => g.GreenhouseId).SequenceEqual(renderedGreenhouseIds);

            if (canUpdateInPlace)
            {
                UpdateSensorValuesInPlace(summary);
            }
            else
            {
                Point scrollOffset = new(-contentPanel.AutoScrollPosition.X, -contentPanel.AutoScrollPosition.Y);
                contentPanel.SuspendLayout();
                try
                {
                    RenderSummary(summary);
                    contentPanel.AutoScrollPosition = hadSuccessfulLoad ? scrollOffset : Point.Empty;
                }
                finally
                {
                    contentPanel.ResumeLayout(true);
                }
            }
            hasLoaded = true;
            hasSuccessfulLoad = true;
            statusLabel.Text = summary.Greenhouses.Count == 0
                ? "Không tìm thấy nhà kính được phân công cho tài khoản này."
                : $"Cập nhật lúc {summary.LoadedAt.ToString("HH:mm:ss", CultureInfo.GetCultureInfo("vi-VN"))}.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (DatabaseConfigurationException exception)
        {
            hasLoaded = true;
            Debug.WriteLine($"[Overview] {exception.GetType().Name}: {exception.Message}");
            statusLabel.Text = hasSuccessfulLoad
                ? "Không cập nhật được dữ liệu Supabase."
                : exception.Message;
            if (!hasSuccessfulLoad)
            {
                ShowMessage("Chưa thể kết nối Supabase. Kiểm tra cấu hình kết nối rồi chọn Cập nhật.");
            }
        }
        catch (NpgsqlException exception)
        {
            hasLoaded = true;
            Debug.WriteLine($"[Overview] {exception.GetType().Name}: {exception.Message}");
            statusLabel.Text = hasSuccessfulLoad
                ? "Không cập nhật được dữ liệu Supabase."
                : "Không tải được dữ liệu Supabase.";
            if (!hasSuccessfulLoad)
            {
                ShowMessage("Không tải được dữ liệu Supabase. Kiểm tra kết nối rồi chọn Cập nhật.");
            }
        }
        catch (UnauthorizedAccessException exception)
        {
            hasLoaded = true;
            Debug.WriteLine($"[Overview] {exception.GetType().Name}: {exception.Message}");
            statusLabel.Text = "Không thể xác định phạm vi nhà kính của tài khoản.";
            if (!hasSuccessfulLoad)
            {
                ShowMessage("Tài khoản hiện không có phạm vi nhà kính hợp lệ.");
            }
        }
        finally
        {
            isLoading = false;
            if (!IsDisposed)
            {
                refreshButton.Enabled = true;
            }
        }
    }

    private void RenderSummary(DashboardSummary summary)
    {
        ClearContent();
        sensorCards.Clear();
        renderedGreenhouseIds.Clear();

        if (summary.Greenhouses.Count == 0)
        {
            FeaturePage.ClearScopeContext();
            bool globalAdmin = AppSession.IsAdmin && AppSession.CurrentGreenhouseId is null;
            AddContentItem(ViewLayout.Card(
                globalAdmin ? "Nhà kính trong hệ thống" : "Nhà kính được phân công",
                ViewLayout.EmptyState(globalAdmin
                    ? "Hệ thống chưa có nhà kính nào."
                    : "Không tìm thấy nhà kính trong phạm vi tài khoản.")), 150);
            return;
        }

        var primaryGreenhouse = summary.Greenhouses[0];
        FeaturePage.UpdateScopeContext(
            primaryGreenhouse.Name,
            primaryGreenhouse.Location,
            primaryGreenhouse.HasActiveSeason);

        foreach (var greenhouse in summary.Greenhouses)
        {
            renderedGreenhouseIds.Add(greenhouse.GreenhouseId);
            AddContentItem(BuildSeasonRevenueCard(greenhouse), 116);
            AddContentItem(ViewLayout.Card(
                "Cảm biến · Xu hướng 24 giờ",
                BuildSensorsBody(greenhouse.GreenhouseId, greenhouse.Sensors)), 250);
            AddContentItem(BuildDetailsGrid(greenhouse), 380);
        }

        FitContentWidth();
    }

    private void UpdateSensorValuesInPlace(DashboardSummary summary)
    {
        string[] types = ["nhiet_do", "do_am_khong_khi", "do_am_dat", "cuong_do_anh_sang"];
        foreach (var greenhouse in summary.Greenhouses)
        {
            foreach (string type in types)
            {
                if (!sensorCards.TryGetValue((greenhouse.GreenhouseId, type), out SensorCardRefs? card) || card is null)
                    continue;

                SensorSnapshot? sensor = greenhouse.Sensors.FirstOrDefault(item => item.Type == type);
                ApplySensorSnapshot(card, type, sensor);
            }
        }
    }

    private static Control BuildSeasonRevenueCard(GreenhouseOverview greenhouse)
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 8, 10, 8),
            Margin = Padding.Empty
        };
        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        metrics.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        metrics.Controls.Add(BuildMetricCell(
            "Mùa vụ hiện tại",
            greenhouse.HasActiveSeason ? greenhouse.CropName ?? "Chưa ghi nhận cây trồng" : "Tạm nghỉ",
            FormatSeasonPeriod(greenhouse),
            SidebarIcon.Plant), 0, 0);
        metrics.Controls.Add(new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppColors.Border,
            Margin = new Padding(0, 5, 0, 5)
        }, 1, 0);
        metrics.Controls.Add(BuildMetricCell(
            "Doanh thu mùa vụ ước tính",
            greenhouse.EstimatedRevenue.HasValue
                ? greenhouse.EstimatedRevenue.Value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫"
                : "—",
            greenhouse.EstimatedRevenue.HasValue
                ? "Sản lượng thu hoạch × giá bán trung bình"
                : "Chưa có đủ dữ liệu mùa vụ và giá bán",
            SidebarIcon.Report), 2, 0);
        card.Controls.Add(metrics);
        return card;
    }

    private static Control BuildMetricCell(string title, string value, string detail, SidebarIcon iconKind)
    {
        var cell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = AppColors.Card,
            Margin = new Padding(5, 0, 5, 0)
        };
        cell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 28));
        cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cell.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        cell.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        cell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cell.Controls.Add(CreateIconPicture(iconKind, 20), 0, 0);
        cell.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        }, 1, 0);
        var metricValue = new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            ForeColor = AppColors.TextPrimary,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cell.Controls.Add(metricValue, 0, 1);
        cell.SetColumnSpan(metricValue, 2);
        var metricDetail = new Label
        {
            Text = detail,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        cell.Controls.Add(metricDetail, 0, 2);
        cell.SetColumnSpan(metricDetail, 2);
        return cell;
    }

    private static Control BuildDetailsGrid(GreenhouseOverview greenhouse)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        CardPanel alerts = ViewLayout.Card(
            $"Cảnh báo chưa xử lý ({greenhouse.Alerts.Count})",
            BuildAlertsBody(greenhouse.Alerts));
        ConfigureDashboardCard(alerts);
        alerts.Margin = new Padding(0, 0, 10, 0);

        var rightStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        rightStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 48));

        CardPanel work = ViewLayout.Card(
            "Công việc kỹ thuật viên · hiện tại và sắp tới",
            BuildTechnicianWorkBody(greenhouse.TechnicianWork));
        ConfigureDashboardCard(work);
        work.Margin = new Padding(0, 0, 0, 8);
        CardPanel weather = ViewLayout.Card(
            "Dự báo thời tiết · từ ngày mai",
            BuildWeatherBody(greenhouse.Weather));
        ConfigureDashboardCard(weather);

        rightStack.Controls.Add(work, 0, 0);
        rightStack.Controls.Add(weather, 0, 1);
        grid.Controls.Add(alerts, 0, 0);
        grid.Controls.Add(rightStack, 1, 0);
        return grid;
    }

    private static Control BuildAlertsBody(System.Collections.Generic.IReadOnlyList<DashboardAlert> alerts)
    {
        if (alerts.Count == 0)
        {
            return ViewLayout.EmptyState("Không có cảnh báo chưa xử lý.");
        }

        var list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppColors.Card,
            Padding = new Padding(0, 0, 4, 0)
        };
        foreach (var alert in alerts)
        {
            var row = new TableLayoutPanel
            {
                Height = 52,
                ColumnCount = 3,
                RowCount = 2,
                Margin = new Padding(0, 0, 0, 6),
                BackColor = AppColors.Card
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 4));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            var severityColor = SeverityColor(alert.Severity);
            Color severityTextColor = IsCriticalSeverity(alert.Severity)
                ? AppColors.Error
                : AppColors.TextPrimary;
            var marker = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = severityColor,
                Margin = new Padding(0, 5, 0, 5)
            };
            row.Controls.Add(marker, 0, 0);
            row.SetRowSpan(marker, 2);
            row.Controls.Add(new Label
            {
                Text = $"{DescribeAlertViolation(alert)} · {SensorLabel(alert.SensorType)}",
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = severityTextColor,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 4, 0)
            }, 1, 0);
            var details = new Label
            {
                Text = FormatAlertDetails(alert),
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextMuted,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 4, 0)
            };
            row.Controls.Add(details, 1, 1);
            var value = new Label
            {
                Text = alert.MeasuredValue is decimal measured
                    ? FormatSensorReading(alert.SensorType, measured, alert.Unit)
                    : "—",
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = severityTextColor,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(2, 0, 2, 0)
            };
            row.Controls.Add(value, 2, 0);
            row.Controls.Add(new Label
            {
                Text = alert.CreatedAt.ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.GetCultureInfo("vi-VN")),
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextMuted,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(2, 0, 2, 0)
            }, 2, 1);
            list.Controls.Add(row);
        }
        void FitAlertRows(object? sender, EventArgs args)
        {
            int width = Math.Max(240, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
            foreach (Control row in list.Controls)
            {
                row.Width = width;
            }
        }
        list.Resize += FitAlertRows;
        FitAlertRows(list, EventArgs.Empty);
        return list;
    }

    private static string DescribeAlertViolation(DashboardAlert alert)
    {
        if (alert.MeasuredValue is decimal measured &&
            alert.MaximumThreshold is decimal maximum &&
            measured > maximum)
        {
            return "Vượt ngưỡng trên";
        }

        if (alert.MeasuredValue is decimal lowReading &&
            alert.MinimumThreshold is decimal minimum &&
            lowReading < minimum)
        {
            return "Thấp hơn ngưỡng dưới";
        }

        return DisplaySeverity(alert.Severity);
    }

    private static string FormatAlertDetails(DashboardAlert alert)
    {
        string details = alert.DeviceName ?? "Thiết bị";
        if (!string.IsNullOrWhiteSpace(alert.DeviceLocation))
            details += $" · {alert.DeviceLocation}";

        if (alert.MeasuredValue is decimal measured &&
            alert.MaximumThreshold is decimal maximum &&
            measured > maximum)
        {
            details += $" · Ngưỡng hiện tại tối đa {FormatThreshold(maximum, alert.Unit)}";
        }
        else if (alert.MeasuredValue is decimal lowReading &&
                 alert.MinimumThreshold is decimal minimum &&
                 lowReading < minimum)
        {
            details += $" · Ngưỡng hiện tại tối thiểu {FormatThreshold(minimum, alert.Unit)}";
        }

        return details;
    }

    private static string FormatThreshold(decimal threshold, string? unit) =>
        threshold.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) +
        (string.IsNullOrWhiteSpace(unit) ? string.Empty : $" {unit}");

    private static Color SeverityColor(string severity) =>
        IsCriticalSeverity(severity)
            ? AppColors.Error
            : severity.Trim().ToLowerInvariant() is "cao" or "high" or "trung_binh" or "medium"
                ? AppColors.Warning
                : AppColors.TextSecondary;

    private static Control BuildTechnicianWorkBody(
        System.Collections.Generic.IReadOnlyList<TechnicianWorkItem> workItems)
    {
        if (workItems.Count == 0)
        {
            return ViewLayout.EmptyState("Không có công việc đang thực hiện hoặc sắp tới.");
        }

        var list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppColors.Card,
            Padding = new Padding(0, 0, 4, 0)
        };
        foreach (var workItem in workItems)
        {
            var row = new TableLayoutPanel
            {
                Height = 46,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0, 0, 0, 4),
                BackColor = AppColors.Background
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            row.Controls.Add(new Label
            {
                Text = workItem.Title,
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextPrimary,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 2, 0)
            }, 0, 0);
            row.Controls.Add(new Label
            {
                Text = DisplayWorkStatus(workItem.Status),
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = string.Equals(workItem.Status, "dang_thuc_hien", StringComparison.OrdinalIgnoreCase)
                    ? AppColors.Primary
                    : AppColors.TextMuted,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(2, 0, 4, 0)
            }, 1, 0);
            row.Controls.Add(new Label
            {
                Text = $"{workItem.TechnicianName} · {FormatWorkDates(workItem)}",
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextMuted,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 2, 0)
            }, 0, 1);
            row.SetColumnSpan(row.GetControlFromPosition(0, 1)!, 2);
            list.Controls.Add(row);
        }

        void FitWorkRows(object? sender, EventArgs args)
        {
            int width = Math.Max(240, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
            foreach (Control row in list.Controls)
            {
                row.Width = width;
            }
        }

        list.Resize += FitWorkRows;
        FitWorkRows(list, EventArgs.Empty);
        return list;
    }

    private static string FormatWorkDates(TechnicianWorkItem workItem)
    {
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        string assignedDate = workItem.AssignedDate is DateTime assigned
            ? $"Giao {assigned.ToString("dd/MM", culture)}"
            : string.Empty;
        string dueDate = workItem.DueDate is DateTime due
            ? $"Hạn {due.ToString("dd/MM", culture)}"
            : string.Empty;
        string formattedDates = string.Join(" · ", new[] { assignedDate, dueDate }.Where(value => value.Length > 0));
        return formattedDates.Length == 0 ? "Chưa có ngày giao hoặc hạn hoàn thành" : formattedDates;
    }

    private static string DisplayWorkStatus(string status) => status switch
    {
        "dang_thuc_hien" => "Đang thực hiện",
        "moi_tao" => "Mới giao",
        _ => status
    };

    private Control BuildSensorsBody(long greenhouseId, System.Collections.Generic.IReadOnlyList<SensorSnapshot> sensors)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppColors.Card,
            Padding = new Padding(0, 2, 0, 2)
        };
        for (int index = 0; index < 4; index++)
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        string[] types = ["nhiet_do", "do_am_khong_khi", "do_am_dat", "cuong_do_anh_sang"];
        for (int index = 0; index < types.Length; index++)
        {
            var sensor = sensors.FirstOrDefault(item => item.Type == types[index]);
            var item = BuildSensorItem(greenhouseId, types[index], sensor);
            item.Dock = DockStyle.Fill;
            item.Margin = new Padding(index == 0 ? 0 : 6, 0, index == types.Length - 1 ? 0 : 6, 0);
            panel.Controls.Add(item, index, 0);
        }
        return panel;
    }

    private Control BuildSensorItem(long greenhouseId, string type, SensorSnapshot? sensor)
    {
        var item = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppColors.Background,
            Padding = new Padding(6, 4, 6, 4),
            AccessibleName = SensorLabel(type)
        };
        item.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        item.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        item.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        item.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        item.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));

        var title = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        title.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 25));
        title.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        title.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        title.Controls.Add(CreateIconPicture(SidebarIcon.Sensor, 19), 0, 0);
        title.Controls.Add(new Label
        {
            Text = SensorLabel(type),
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextPrimary,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        }, 1, 0);
        item.Controls.Add(title, 0, 0);

        var valueRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        valueRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        valueRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        valueRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var valueLabel = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppFonts.Metric,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        valueRow.Controls.Add(valueLabel, 0, 0);
        var statusCell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        statusCell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 8));
        statusCell.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusCell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var statusDot = new Panel
        {
            Size = new Size(6, 6),
            Margin = new Padding(0, 0, 2, 0),
            Anchor = AnchorStyles.Left
        };
        var statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(2, 0, 0, 0)
        };
        statusCell.Controls.Add(statusDot, 0, 0);
        statusCell.Controls.Add(statusLabel, 1, 0);
        valueRow.Controls.Add(statusCell, 1, 0);
        item.Controls.Add(valueRow, 0, 1);

        var trendHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        item.Controls.Add(trendHost, 0, 2);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var thresholdLabel = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var timeLabel = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleRight
        };
        footer.Controls.Add(thresholdLabel, 0, 0);
        footer.Controls.Add(timeLabel, 1, 0);
        item.Controls.Add(footer, 0, 3);

        var refs = new SensorCardRefs
        {
            ValueLabel = valueLabel,
            StatusDot = statusDot,
            StatusLabel = statusLabel,
            ThresholdLabel = thresholdLabel,
            TimeLabel = timeLabel,
            TrendHost = trendHost
        };
        sensorCards[(greenhouseId, type)] = refs;
        ApplySensorSnapshot(refs, type, sensor);
        return item;
    }

    private static void ApplySensorSnapshot(SensorCardRefs card, string type, SensorSnapshot? sensor)
    {
        string value = sensor?.LatestValue is decimal reading
            ? FormatSensorReading(type, reading, sensor.Unit)
            : "—";
        bool outsideThreshold = sensor?.LatestValue is decimal current &&
            ((sensor.MinimumThreshold.HasValue && current < sensor.MinimumThreshold.Value) ||
             (sensor.MaximumThreshold.HasValue && current > sensor.MaximumThreshold.Value));
        string status = sensor is null ? "Chưa kết nối"
            : !sensor.IsConnected ? "Ngoại tuyến"
            : !sensor.IsActive ? "Đang tạm dừng"
            : sensor.LatestValue is null ? "Chưa có dữ liệu"
            : outsideThreshold ? "Cần chú ý"
            : "Bình thường";
        Color statusColor = outsideThreshold
            ? AppColors.Error
            : sensor is null || !sensor.IsConnected
                ? AppColors.Warning
                : !sensor.IsActive || sensor.LatestValue is null
                    ? AppColors.TextMuted
                    : AppColors.Success;
        Color valueColor = outsideThreshold ? AppColors.Error : AppColors.TextPrimary;
        Color statusTextColor = outsideThreshold ? AppColors.Error : AppColors.TextSecondary;
        string thresholdText = FormatSensorThresholds(type, sensor);
        string timeText = sensor?.RecordedAt is DateTimeOffset recordedAt
            ? recordedAt.ToLocalTime().ToString("HH:mm", CultureInfo.GetCultureInfo("vi-VN"))
            : "—";

        if (card.ValueLabel.Text != value) card.ValueLabel.Text = value;
        if (card.ValueLabel.ForeColor != valueColor) card.ValueLabel.ForeColor = valueColor;
        if (card.StatusDot.BackColor != statusColor) card.StatusDot.BackColor = statusColor;
        if (card.StatusLabel.Text != status) card.StatusLabel.Text = status;
        if (card.StatusLabel.ForeColor != statusTextColor) card.StatusLabel.ForeColor = statusTextColor;
        if (card.ThresholdLabel.Text != thresholdText) card.ThresholdLabel.Text = thresholdText;
        if (card.TimeLabel.Text != timeText) card.TimeLabel.Text = timeText;

        bool hasAdjacentMeasurements = false;
        if (sensor is not null)
        {
            for (int index = 1; index < sensor.Trend.Count; index++)
            {
                if (sensor.Trend[index - 1].Value.HasValue && sensor.Trend[index].Value.HasValue)
                {
                    hasAdjacentMeasurements = true;
                    break;
                }
            }
        }

        if (hasAdjacentMeasurements && sensor is not null)
        {
            var values = sensor.Trend
                .Select(point => point.Value is decimal pointValue ? (float)pointValue : float.NaN)
                .ToArray();
            if (card.TrendChart is not null)
            {
                card.TrendChart.Values = values;
            }
            else
            {
                card.TrendHost.Controls.Clear();
                var chart = BuildSensorTrend(type, sensor) as SimpleLineChart;
                if (chart is not null)
                {
                    card.TrendChart = chart;
                    card.TrendHost.Controls.Add(chart);
                }
            }
        }
        else if (card.TrendChart is not null || card.TrendHost.Controls.Count == 0)
        {
            card.TrendChart = null;
            card.TrendHost.Controls.Clear();
            card.TrendHost.Controls.Add(BuildSensorTrend(type, sensor));
        }
    }

    private static Control BuildSensorTrend(string type, SensorSnapshot? sensor)
    {
        bool hasAdjacentMeasurements = false;
        if (sensor is not null)
        {
            for (int index = 1; index < sensor.Trend.Count; index++)
            {
                if (sensor.Trend[index - 1].Value.HasValue && sensor.Trend[index].Value.HasValue)
                {
                    hasAdjacentMeasurements = true;
                    break;
                }
            }
        }

        if (!hasAdjacentMeasurements)
        {
            return new Label
            {
                Text = "Chưa đủ dữ liệu xu hướng",
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                AccessibleName = $"Xu hướng 24 giờ của {SensorLabel(type)}"
            };
        }

        return new SimpleLineChart
        {
            Dock = DockStyle.Fill,
            BackColor = AppColors.Background,
            LineColor = AppColors.Primary,
            ShowGridLines = false,
            ShowPointMarkers = false,
            ShowLastPoint = true,
            Values = sensor!.Trend
                .Select(point => point.Value is decimal pointValue ? (float)pointValue : float.NaN)
                .ToArray(),
            AccessibleName = $"Xu hướng 24 giờ của {SensorLabel(type)}",
            AccessibleDescription = "Mỗi điểm là số đo gần nhất trong một giờ; khoảng trống không có số đo."
        };
    }

    private static string FormatSensorThresholds(string type, SensorSnapshot? sensor)
    {
        if (sensor is null)
            return "Chưa cấu hình ngưỡng";

        string? minimum = sensor.MinimumThreshold is decimal min
            ? FormatSensorReading(type, min, sensor.Unit)
            : null;
        string? maximum = sensor.MaximumThreshold is decimal max
            ? FormatSensorReading(type, max, sensor.Unit)
            : null;

        if (minimum is not null && maximum is not null)
            return $"Ngưỡng {minimum}–{maximum}";
        if (minimum is not null)
            return $"Tối thiểu {minimum}";
        if (maximum is not null)
            return $"Tối đa {maximum}";
        return "Chưa cấu hình ngưỡng";
    }

    private static Control BuildWeatherBody(WeatherForecastResult weather)
    {
        if (weather.Status != WeatherForecastStatus.Available || weather.Days.Count == 0)
        {
            return ViewLayout.EmptyState(weather.Message ?? "Chưa có dữ liệu dự báo thời tiết.");
        }

        WeatherForecastDay[] days = weather.Days.Take(3).ToArray();
        var list = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = days.Length + 1,
            BackColor = AppColors.Card,
            Padding = new Padding(2, 0, 2, 0)
        };
        list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        list.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        list.Controls.Add(new Label
        {
            Text = string.IsNullOrWhiteSpace(weather.Location)
                ? "Open-Meteo"
                : $"{weather.Location} · Open-Meteo",
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        for (int index = 0; index < days.Length; index++)
        {
            var day = days[index];
            list.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / days.Length));
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppColors.Card,
                Margin = Padding.Empty
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 22));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            row.Controls.Add(CreateIconPicture(SidebarIcon.Sparkles, 16), 0, 0);
            row.Controls.Add(new Label
            {
                Text = $"{day.Date.ToString("ddd dd/MM", CultureInfo.GetCultureInfo("vi-VN"))} · " +
                       $"{DescribeWeather(day.WeatherCode)} · " +
                       $"{FormatTemperature(day.MinimumTemperature)}–{FormatTemperature(day.MaximumTemperature)} · " +
                       $"mưa {FormatProbability(day.PrecipitationProbability)}",
                Dock = DockStyle.Fill,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextPrimary,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            }, 1, 0);
            list.Controls.Add(row, 0, index + 1);
        }
        return list;
    }

    private static void ConfigureDashboardCard(CardPanel card)
    {
        card.Dock = DockStyle.Fill;
        card.Padding = new Padding(12);
        card.Margin = Padding.Empty;
    }

    private static PictureBox CreateIconPicture(SidebarIcon icon, int size)
    {
        Bitmap image = SidebarIcons.Create(icon);
        var picture = new PictureBox
        {
            Size = new Size(size, size),
            BackColor = AppColors.Primary,
            Image = image,
            SizeMode = PictureBoxSizeMode.Zoom,
            Padding = new Padding(Math.Max(2, size / 5)),
            Margin = Padding.Empty,
            TabStop = false
        };
        picture.Disposed += (_, _) => image.Dispose();
        return picture;
    }

    private void ShowMessage(string message)
    {
        ClearContent();
        AddContentItem(ViewLayout.Card(
            "Tổng quan nhà kính",
            ViewLayout.EmptyState(message)), 160);
        FitContentWidth();
    }

    private void AddContentItem(Control item, int height)
    {
        int row = contentStack.RowCount;
        contentStack.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        item.Dock = DockStyle.Fill;
        item.Margin = new Padding(0, 0, 0, 10);
        contentStack.Controls.Add(item, 0, row);
        contentStack.RowCount++;
    }

    private void ClearContent()
    {
        foreach (Control control in contentStack.Controls.Cast<Control>().ToArray())
        {
            contentStack.Controls.Remove(control);
            control.Dispose();
        }
        contentStack.RowStyles.Clear();
        contentStack.RowCount = 0;
    }

    private void FitContentWidth()
    {
        if (contentPanel is null || contentStack is null)
        {
            return;
        }

        int width = Math.Max(940, contentPanel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2);
        contentStack.Width = width;
        foreach (Control control in contentStack.Controls)
        {
            control.Width = width;
        }
    }

    private static string FormatSeasonPeriod(GreenhouseOverview greenhouse)
    {
        if (greenhouse.SeasonStart is null)
        {
            return greenhouse.HasActiveSeason ? "Đang diễn ra" : "Không có mùa vụ đang diễn ra";
        }

        string start = greenhouse.SeasonStart.Value.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("vi-VN"));
        string end = greenhouse.SeasonEnd?.ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("vi-VN")) ?? "chưa kết thúc";
        return $"{start} – {end}";
    }

    private static string SensorLabel(string type) => type switch
    {
        "nhiet_do" => "Nhiệt độ không khí",
        "do_am_khong_khi" => "Độ ẩm không khí",
        "do_am_dat" => "Độ ẩm đất",
        "cuong_do_anh_sang" or "anh_sang" => "Ánh sáng",
        _ => type
    };

    private static string DisplaySeverity(string severity) => severity switch
    {
        "nghiem_trong" or "critical" => "Nghiêm trọng",
        "cao" or "high" => "Cao",
        "trung_binh" or "medium" => "Trung bình",
        "thap" or "low" => "Thấp",
        _ => severity
    };

    private static bool IsCriticalSeverity(string severity) =>
        severity.Trim().ToLowerInvariant() is "nghiem_trong" or "critical";

    private static string FormatTemperature(decimal? temperature) =>
        temperature.HasValue
            ? temperature.Value.ToString("0", CultureInfo.GetCultureInfo("vi-VN")) + "°C"
            : "—";

    private static string FormatSensorReading(string type, decimal reading, string? unit)
    {
        if (type == "cuong_do_anh_sang" &&
            unit?.Contains("sang=1", StringComparison.OrdinalIgnoreCase) == true &&
            unit.Contains("toi=0", StringComparison.OrdinalIgnoreCase))
        {
            if (reading == 1)
            {
                return "Sáng";
            }

            if (reading == 0)
            {
                return "Tối";
            }
        }

        return reading.ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) +
               (string.IsNullOrWhiteSpace(unit) ? string.Empty : $" {unit}");
    }

    private static string FormatProbability(int? probability) =>
        probability.HasValue ? $"{probability.Value}%" : "—";

    private static string DescribeWeather(int code) => code switch
    {
        0 => "Trời quang",
        1 => "Ít mây",
        2 => "Có mây",
        3 => "Nhiều mây",
        45 or 48 => "Sương mù",
        51 or 53 or 55 or 56 or 57 => "Mưa phùn",
        61 or 63 or 65 or 66 or 67 => "Mưa",
        71 or 73 or 75 or 77 => "Tuyết",
        80 or 81 or 82 => "Mưa rào",
        85 or 86 => "Mưa tuyết",
        95 or 96 or 99 => "Dông",
        _ => "Không rõ"
    };
}
