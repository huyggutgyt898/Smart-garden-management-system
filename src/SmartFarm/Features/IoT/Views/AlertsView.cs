using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Data;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.IoT.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.IoT.Views;

public sealed class AlertsView : UserControl
{
    public static event Action<long>? AlertsChanged;

    public static void NotifyAlertsChanged(long greenhouseId) =>
        AlertsChanged?.Invoke(greenhouseId);

    private readonly AlertRepository repository = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly ComboBox cboStatusFilter;
    private readonly AppButton btnEdit;
    private readonly AppButton btnRefresh;
    private readonly Label lblStatus;
    private readonly AppDataGridView grid;

    private IReadOnlyList<AlertRecord> allAlerts = Array.Empty<AlertRecord>();
    private IReadOnlyList<AlertSensorOption> sensors = Array.Empty<AlertSensorOption>();
    private IReadOnlyList<string> allowedSeverities = Array.Empty<string>();
    private IReadOnlyList<string> allowedStatuses = Array.Empty<string>();
    private bool hasLoaded;
    private bool isBusy;
    private bool pendingReload;
    private bool pendingCheckThreshold;
    private BusyOperation? busyOperation;

    public AlertsView()
    {
        FeaturePage.Demand(Permission.ViewDashboard);
        SuspendLayout();
        BackColor = AppColors.Background;
        Dock = DockStyle.Fill;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(24, 18, 24, 24),
            BackColor = AppColors.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Control header = FeaturePage.Header(
            "Cảnh báo",
            "Theo dõi, tự động ghi nhận vượt ngưỡng và cập nhật trạng thái cảnh báo trong nhà kính.");
        header.Dock = DockStyle.Fill;
        header.Margin = new Padding(0, 0, 0, 8);
        layout.Controls.Add(header, 0, 0);

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppColors.Background,
            Margin = new Padding(0, 0, 0, 10)
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var leftBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };
        cboStatusFilter = new ComboBox
        {
            Width = 170,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppFonts.Body,
            BackColor = AppColors.Card,
            ForeColor = AppColors.TextPrimary,
            Margin = new Padding(0, 6, 12, 0)
        };
        cboStatusFilter.Items.AddRange(new object[]
        {
            "Tất cả trạng thái",
            "Chưa xử lý",
            "Đang xử lý",
            "Đã xử lý"
        });
        cboStatusFilter.SelectedIndex = 0;
        cboStatusFilter.SelectedIndexChanged += (_, _) => ApplyFilter();

        lblStatus = new Label
        {
            AutoSize = true,
            Text = "Đang chuẩn bị dữ liệu cảnh báo...",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            Margin = new Padding(0, 12, 0, 0)
        };
        leftBar.Controls.Add(cboStatusFilter);
        leftBar.Controls.Add(lblStatus);

        var rightBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };

        btnEdit = new AppButton
        {
            Text = "Sửa cảnh báo",
            Kind = ButtonKind.Primary,
            Width = 132,
            Height = 38,
            Enabled = false,
            Margin = new Padding(8, 4, 0, 0)
        };
        btnEdit.Click += async (_, _) => await EditSelectedAlertAsync();

        btnRefresh = new AppButton
        {
            Text = "Kiểm tra ngưỡng",
            Kind = ButtonKind.Secondary,
            Width = 166,
            Height = 38,
            Margin = new Padding(0, 4, 0, 0)
        };
        btnRefresh.Click += async (_, _) => await ReloadAsync(checkThreshold: true);

        rightBar.Controls.Add(btnEdit);
        rightBar.Controls.Add(btnRefresh);

        toolbar.Controls.Add(leftBar, 0, 0);
        toolbar.Controls.Add(rightBar, 1, 0);
        layout.Controls.Add(toolbar, 0, 1);

        grid = ViewLayout.Grid(
            "Mã",
            "Cảm biến",
            "Giá trị đo",
            "Ngưỡng cho phép",
            "Mức độ",
            "Trạng thái",
            "Thời gian tạo",
            "Người xử lý",
            "Thời gian xử lý");
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ToggleSelectionOnClick = true;
        grid.SelectionChanged += (_, _) => UpdateActionButtons();

        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14), Margin = Padding.Empty };
        card.Controls.Add(grid);
        layout.Controls.Add(card, 0, 2);
        Controls.Add(layout);
        ResumeLayout(true);

        void OnAlertsChanged(long greenhouseId)
        {
            if (IsDisposed || lifetime.IsCancellationRequested) return;
            if (AppSession.CurrentGreenhouseId is not int currentId || currentId != greenhouseId) return;
            if (IsHandleCreated)
            {
                BeginInvoke(() =>
                {
                    if (!IsDisposed && !lifetime.IsCancellationRequested)
                        _ = ReloadAsync(checkThreshold: true);
                });
            }
            else if (Visible)
            {
                _ = ReloadAsync(checkThreshold: true);
            }
        }

        AlertsChanged += OnAlertsChanged;
        Load += async (_, _) =>
        {
            if (!hasLoaded && Visible && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                await ReloadAsync(checkThreshold: true);
        };
        VisibleChanged += (_, _) =>
        {
            if (Visible && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                _ = ReloadAsync(checkThreshold: true);
        };
        Disposed += (_, _) =>
        {
            AlertsChanged -= OnAlertsChanged;
            lifetime.Cancel();
        };
    }

    private async Task ReloadAsync(bool checkThreshold = false)
    {
        if (IsDisposed) return;
        if (isBusy)
        {
            pendingReload = true;
            pendingCheckThreshold |= checkThreshold;
            return;
        }
        if (AppSession.CurrentGreenhouseId is not int greenhouseId)
        {
            lblStatus.Text = "Tài khoản chưa được phân công nhà kính.";
            lblStatus.ForeColor = AppColors.Error;
            btnEdit.Enabled = false;
            return;
        }

        SetBusy(true, "Đang kiểm tra ngưỡng và tải danh sách cảnh báo...");
        try
        {
            int autoCreated = 0;
            string? syncWarning = null;
            if (checkThreshold)
            {
                try
                {
                    autoCreated = await repository.SyncThresholdAlertsAsync(greenhouseId, lifetime.Token);
                }
                catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception syncEx)
                {
                    syncWarning = syncEx.Message;
                }
            }

            (allowedSeverities, allowedStatuses) = await repository.GetAllowedChoicesAsync(lifetime.Token);
            sensors = await repository.GetSensorsAsync(greenhouseId, lifetime.Token);
            allAlerts = await repository.GetAlertsAsync(greenhouseId, lifetime.Token);
            hasLoaded = true;
            ApplyFilter();

            int unresolved = allAlerts.Count(a => !IsResolved(a.Status));
            if (syncWarning is not null)
            {
                lblStatus.ForeColor = AppColors.Warning;
                lblStatus.Text = $"Tổng {allAlerts.Count} cảnh báo · Lỗi đồng bộ ngưỡng: {syncWarning}";
            }
            else
            {
                lblStatus.ForeColor = AppColors.TextMuted;
                lblStatus.Text = autoCreated > 0
                    ? $"Đã tự động tạo {autoCreated} cảnh báo vượt ngưỡng · {unresolved}/{allAlerts.Count} chưa xử lý."
                    : $"Tổng {allAlerts.Count} cảnh báo · {unresolved} chưa xử lý.";
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (DatabaseConfigurationException ex)
        {
            lblStatus.ForeColor = AppColors.Error;
            lblStatus.Text = ex.Message;
        }
        catch (Exception ex)
        {
            lblStatus.ForeColor = AppColors.Error;
            lblStatus.Text = "Không tải được dữ liệu cảnh báo: " + ex.Message;
        }
        finally
        {
            SetBusy(false);
            if (pendingReload && !IsDisposed && !lifetime.IsCancellationRequested)
            {
                bool shouldCheck = pendingCheckThreshold;
                pendingReload = false;
                pendingCheckThreshold = false;
                _ = ReloadAsync(shouldCheck);
            }
        }
    }

    private async Task EditSelectedAlertAsync()
    {
        if (isBusy || AppSession.CurrentGreenhouseId is not int greenhouseId) return;
        AlertRecord? selected = GetSelectedAlert();
        if (selected is null) return;
        if (IsResolved(selected.Status))
        {
            MessageBox.Show(FindForm(), "Cảnh báo đã xử lý không thể chỉnh sửa.",
                "Không thể sửa", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (sensors.Count == 0)
        {
            try
            {
                using BusyOperation busy = AppBusyIndicator.Begin("Đang tải cảm biến...");
                sensors = await repository.GetSensorsAsync(greenhouseId, lifetime.Token);
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "Không tải được danh sách cảm biến: " + ex.Message,
                    "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        using var dialog = new AlertDialog(sensors, selected, allowedSeverities, allowedStatuses);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        SetBusy(true, $"Đang cập nhật cảnh báo #{selected.Id}...");
        try
        {
            await repository.UpdateAlertAsync(
                greenhouseId,
                selected.Id,
                dialog.SelectedSensorId,
                dialog.MeasuredValue,
                dialog.SelectedSeverity,
                dialog.SelectedStatus,
                AppSession.CurrentUserId ?? throw new InvalidOperationException("Không xác định được người dùng hiện tại."),
                lifetime.Token);
            SetBusy(false);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetBusy(false);
            MessageBox.Show(FindForm(), "Không thể cập nhật cảnh báo: " + ex.Message,
                "Lỗi lưu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ApplyFilter()
    {
        int filterIndex = cboStatusFilter.SelectedIndex;
        IEnumerable<AlertRecord> filtered = allAlerts;
        if (filterIndex == 1)
            filtered = allAlerts.Where(a => NormalizeStatus(a.Status) == "chua_xu_ly");
        else if (filterIndex == 2)
            filtered = allAlerts.Where(a => NormalizeStatus(a.Status) == "dang_xu_ly");
        else if (filterIndex == 3)
            filtered = allAlerts.Where(a => IsResolved(a.Status));

        grid.Rows.Clear();
        grid.ClearSelection();
        grid.CurrentCell = null;
        var vi = CultureInfo.GetCultureInfo("vi-VN");
        foreach (AlertRecord alert in filtered)
        {
            string sensorName = SensorLabel(alert.SensorType);
            if (!string.IsNullOrWhiteSpace(alert.DeviceName))
                sensorName = $"{sensorName} · {alert.DeviceName}";

            string unit = string.IsNullOrWhiteSpace(alert.Unit) ? string.Empty : $" {alert.Unit}";
            string measured = alert.MeasuredValue.ToString("0.##", vi) + unit;
            string min = alert.MinimumThreshold?.ToString("0.##", vi) + unit;
            string max = alert.MaximumThreshold?.ToString("0.##", vi) + unit;
            string range = alert.MinimumThreshold.HasValue || alert.MaximumThreshold.HasValue
                ? $"{(alert.MinimumThreshold.HasValue ? min : "—")} – {(alert.MaximumThreshold.HasValue ? max : "—")}"
                : "Chưa cấu hình";

            int rowIndex = grid.Rows.Add(
                $"#{alert.Id}",
                sensorName,
                measured,
                range,
                DisplaySeverity(alert.Severity),
                DisplayStatus(alert.Status),
                alert.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", vi),
                string.IsNullOrWhiteSpace(alert.ProcessorName) ? "—" : alert.ProcessorName,
                alert.ProcessedAt?.ToLocalTime().ToString("dd/MM/yyyy HH:mm", vi) ?? "—");
            grid.Rows[rowIndex].Tag = alert;
        }

        UpdateActionButtons();
    }

    private AlertRecord? GetSelectedAlert() =>
        grid.SelectedRows.Count == 1 ? grid.SelectedRows[0].Tag as AlertRecord : null;

    private void SetBusy(bool busy, string? message = null)
    {
        isBusy = busy;
        if (busy)
        {
            if (busyOperation is null)
                busyOperation = AppBusyIndicator.Begin(message ?? "Đang xử lý cảnh báo...");
            else if (message is not null)
                busyOperation.Report(message);
        }
        else
        {
            BusyOperation? operation = busyOperation;
            busyOperation = null;
            operation?.Dispose();
        }
        btnRefresh.Enabled = !busy;
        cboStatusFilter.Enabled = !busy;
        if (message is not null)
        {
            lblStatus.ForeColor = AppColors.TextMuted;
            lblStatus.Text = message;
        }
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        AlertRecord? selected = GetSelectedAlert();
        btnEdit.Enabled = !isBusy && selected is not null && !IsResolved(selected.Status);
    }

    private static string SensorLabel(string type) => type switch
    {
        "nhiet_do" => "Nhiệt độ không khí",
        "do_am_khong_khi" => "Độ ẩm không khí",
        "do_am_dat" => "Độ ẩm đất",
        "cuong_do_anh_sang" or "anh_sang" => "Ánh sáng",
        _ => type
    };

    private static string DisplaySeverity(string severity) => severity.Trim().ToLowerInvariant() switch
    {
        "khan_cap" or "khẩn cấp" or "urgent" => "Khẩn cấp",
        "nghiem_trong" or "critical" => "Nghiêm trọng",
        "cao" or "high" => "Cao",
        "trung_binh" or "medium" => "Trung bình",
        "canh_bao" or "warning" => "Cảnh báo",
        "thap" or "low" => "Thấp",
        _ => severity
    };

    private static string NormalizeStatus(string status) => status.Trim().ToLowerInvariant() switch
    {
        "da_xu_ly" or "đã xử lý" or "resolved" or "closed" or "hoan_thanh" => "da_xu_ly",
        "dang_xu_ly" or "đang xử lý" or "in_progress" => "dang_xu_ly",
        _ => "chua_xu_ly"
    };

    private static bool IsResolved(string status) =>
        NormalizeStatus(status) == "da_xu_ly";

    private static string DisplayStatus(string status) => NormalizeStatus(status) switch
    {
        "da_xu_ly" => "Đã xử lý",
        "dang_xu_ly" => "Đang xử lý",
        _ => "Chưa xử lý"
    };
}
