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
    private readonly AlertRepository repository = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly ComboBox cboStatusFilter;
    private readonly AppButton btnAdd;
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

    public AlertsView()
    {
        FeaturePage.Demand(Permission.ViewDashboard);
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
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(FeaturePage.Header(
            "Cảnh báo",
            "Theo dõi, tự động ghi nhận vượt ngưỡng và cập nhật trạng thái cảnh báo trong nhà kính."), 0, 0);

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

        btnAdd = new AppButton
        {
            Text = "Thêm cảnh báo",
            Kind = ButtonKind.Primary,
            Width = 140,
            Height = 38,
            Margin = new Padding(8, 4, 0, 0)
        };
        btnAdd.Click += async (_, _) => await CreateAlertAsync();

        btnEdit = new AppButton
        {
            Text = "Sửa cảnh báo",
            Kind = ButtonKind.Secondary,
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
        btnRefresh.Click += async (_, _) => await ReloadAsync();

        rightBar.Controls.Add(btnAdd);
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
            "Thời gian tạo");
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.SelectionChanged += (_, _) => btnEdit.Enabled = !isBusy && GetSelectedAlert() is not null;
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && !isBusy)
                await EditSelectedAlertAsync();
        };

        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14), Margin = Padding.Empty };
        card.Controls.Add(grid);
        layout.Controls.Add(card, 0, 2);
        Controls.Add(layout);

        VisibleChanged += (_, _) =>
        {
            if (Visible && !hasLoaded && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                _ = ReloadAsync();
        };
        Disposed += (_, _) => lifetime.Cancel();
    }

    private async Task ReloadAsync()
    {
        if (isBusy || IsDisposed) return;
        if (AppSession.CurrentGreenhouseId is not int greenhouseId)
        {
            lblStatus.Text = "Tài khoản chưa được phân công nhà kính.";
            lblStatus.ForeColor = AppColors.Error;
            btnAdd.Enabled = false;
            btnEdit.Enabled = false;
            return;
        }

        SetBusy(true, "Đang kiểm tra ngưỡng và tải danh sách cảnh báo...");
        try
        {
            int autoCreated = 0;
            string? syncWarning = null;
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
        }
    }

    private async Task CreateAlertAsync()
    {
        if (isBusy || AppSession.CurrentGreenhouseId is not int greenhouseId) return;

        if (sensors.Count == 0)
        {
            try { sensors = await repository.GetSensorsAsync(greenhouseId, lifetime.Token); }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "Không tải được danh sách cảm biến: " + ex.Message,
                    "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        if (sensors.Count == 0)
        {
            MessageBox.Show(FindForm(), "Nhà kính hiện chưa có cảm biến nào để tạo cảnh báo.",
                "Chưa có cảm biến", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new AlertDialog(sensors, null, allowedSeverities, allowedStatuses);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        SetBusy(true, "Đang lưu cảnh báo mới...");
        try
        {
            await repository.CreateAlertAsync(
                greenhouseId,
                dialog.SelectedSensorId,
                dialog.MeasuredValue,
                dialog.SelectedSeverity,
                dialog.SelectedStatus,
                lifetime.Token);
            SetBusy(false);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetBusy(false);
            MessageBox.Show(FindForm(), "Không thể tạo cảnh báo: " + ex.Message,
                "Lỗi lưu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task EditSelectedAlertAsync()
    {
        if (isBusy || AppSession.CurrentGreenhouseId is not int greenhouseId) return;
        AlertRecord? selected = GetSelectedAlert();
        if (selected is null) return;

        if (sensors.Count == 0)
        {
            try { sensors = await repository.GetSensorsAsync(greenhouseId, lifetime.Token); }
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
                alert.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", vi));
            grid.Rows[rowIndex].Tag = alert;
        }

        btnEdit.Enabled = !isBusy && GetSelectedAlert() is not null;
    }

    private AlertRecord? GetSelectedAlert() =>
        grid.CurrentRow?.Tag as AlertRecord;

    private void SetBusy(bool busy, string? message = null)
    {
        isBusy = busy;
        btnAdd.Enabled = !busy && AppSession.CurrentGreenhouseId.HasValue;
        btnRefresh.Enabled = !busy;
        cboStatusFilter.Enabled = !busy;
        btnEdit.Enabled = !busy && GetSelectedAlert() is not null;
        if (message is not null)
        {
            lblStatus.ForeColor = AppColors.TextMuted;
            lblStatus.Text = message;
        }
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
        "nghiem_trong" or "critical" => "Nghiêm trọng",
        "cao" or "high" => "Cao",
        "trung_binh" or "medium" => "Trung bình",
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
