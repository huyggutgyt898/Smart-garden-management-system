using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Data;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Planting.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Planting.Views;

public sealed class GrowthLogsView : UserControl
{
    private readonly GrowthLogRepository repository = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly ComboBox cboSeasonFilter;
    private readonly SearchBox searchBox;
    private readonly AppButton btnRefresh;
    private readonly AppButton btnEdit;
    private readonly AppButton btnAdd;
    private readonly Label lblStatus;
    private readonly AppDataGridView grid;
    private readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 300 };

    private IReadOnlyList<GrowthLogSeasonOption> seasons = Array.Empty<GrowthLogSeasonOption>();
    private IReadOnlyList<GrowthLogRecord> logs = Array.Empty<GrowthLogRecord>();
    private bool hasLoaded;
    private bool isBusy;
    private bool suppressFilter;
    private BusyOperation? busyOperation;

    public GrowthLogsView()
    {
        FeaturePage.Demand(Permission.RecordGrowthLogs);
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
            "Nhật ký sinh trưởng",
            "Ghi chép, theo dõi và quản lý diễn biến sinh trưởng theo từng mùa vụ.");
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
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var leftBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppColors.Background,
            Margin = Padding.Empty
        };

        cboSeasonFilter = new ComboBox
        {
            Width = 220,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppFonts.Body,
            BackColor = AppColors.Card,
            ForeColor = AppColors.TextPrimary,
            Margin = new Padding(0, 6, 10, 0)
        };
        cboSeasonFilter.Items.Add("Tất cả mùa vụ");
        cboSeasonFilter.SelectedIndex = 0;
        cboSeasonFilter.SelectedIndexChanged += async (_, _) =>
        {
            if (!suppressFilter && hasLoaded)
                await ReloadAsync(reloadSeasons: false);
        };

        searchBox = new SearchBox
        {
            Width = 220,
            Height = 36,
            Margin = new Padding(0, 4, 12, 0)
        };
        searchBox.Input.PlaceholderText = "Tìm nội dung, người ghi...";
        searchBox.SearchTextChanged += (_, _) =>
        {
            searchTimer.Stop();
            searchTimer.Start();
        };
        searchTimer.Tick += async (_, _) =>
        {
            searchTimer.Stop();
            if (hasLoaded)
                await ReloadAsync(reloadSeasons: false);
        };

        lblStatus = new Label
        {
            AutoSize = true,
            Text = "Đang chuẩn bị dữ liệu...",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            Margin = new Padding(0, 12, 0, 0)
        };

        leftBar.Controls.Add(cboSeasonFilter);
        leftBar.Controls.Add(searchBox);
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
            Text = "Thêm nhật ký",
            Kind = ButtonKind.Primary,
            Width = 128,
            Height = 38,
            Margin = new Padding(8, 4, 0, 0)
        };
        btnAdd.Click += async (_, _) => await CreateLogAsync();

        btnEdit = new AppButton
        {
            Text = "Sửa",
            Kind = ButtonKind.Secondary,
            Width = 84,
            Height = 38,
            Enabled = false,
            Margin = new Padding(8, 4, 0, 0)
        };
        btnEdit.Click += async (_, _) => await EditSelectedLogAsync();

        btnRefresh = new AppButton
        {
            Text = "Làm mới",
            Kind = ButtonKind.Secondary,
            Width = 98,
            Height = 38,
            Margin = new Padding(0, 4, 0, 0)
        };
        btnRefresh.Click += async (_, _) => await ReloadAsync(reloadSeasons: true);

        rightBar.Controls.Add(btnAdd);
        rightBar.Controls.Add(btnEdit);
        rightBar.Controls.Add(btnRefresh);

        toolbar.Controls.Add(leftBar, 0, 0);
        toolbar.Controls.Add(rightBar, 1, 0);
        layout.Controls.Add(toolbar, 0, 1);

        grid = ViewLayout.Grid(
            "Mã",
            "Mùa vụ",
            "Nhà kính",
            "Ngày ghi",
            "Người ghi",
            "Nội dung",
            "Ảnh");
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ToggleSelectionOnClick = true;
        grid.Columns[0].FillWeight = 48;
        grid.Columns[3].FillWeight = 78;
        grid.Columns[5].FillWeight = 180;
        grid.Columns[6].FillWeight = 90;
        grid.SelectionChanged += (_, _) => UpdateActionButtons();
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && GetSelectedLog() is not null)
                await EditSelectedLogAsync();
        };

        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14), Margin = Padding.Empty };
        card.Controls.Add(grid);
        layout.Controls.Add(card, 0, 2);
        Controls.Add(layout);
        ResumeLayout(true);

        Load += async (_, _) =>
        {
            if (!hasLoaded && Visible && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                await ReloadAsync(reloadSeasons: true);
        };
        VisibleChanged += (_, _) =>
        {
            if (Visible && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                _ = ReloadAsync(reloadSeasons: true);
        };
        Disposed += (_, _) =>
        {
            searchTimer.Stop();
            searchTimer.Dispose();
            lifetime.Cancel();
            lifetime.Dispose();
        };
    }

    private async Task ReloadAsync(bool reloadSeasons)
    {
        if (isBusy || IsDisposed) return;

        SetBusy(true, "Đang tải nhật ký sinh trưởng...");
        try
        {
            if (reloadSeasons || seasons.Count == 0)
            {
                seasons = await repository.GetSeasonsAsync(lifetime.Token);
                PopulateSeasonFilter();
            }

            long? seasonFilter = cboSeasonFilter.SelectedItem is GrowthLogSeasonOption selectedSeason
                ? selectedSeason.MaMuaVu
                : null;
            logs = await repository.GetAllAsync(seasonFilter, searchBox.Input.Text, lifetime.Token);
            hasLoaded = true;
            BindGrid();

            lblStatus.ForeColor = AppColors.TextMuted;
            lblStatus.Text = $"Tổng {logs.Count} nhật ký.";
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
            lblStatus.Text = "Không tải được dữ liệu: " + ex.Message;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void PopulateSeasonFilter()
    {
        long? previousId = cboSeasonFilter.SelectedItem is GrowthLogSeasonOption current
            ? current.MaMuaVu
            : null;
        suppressFilter = true;
        try
        {
            cboSeasonFilter.Items.Clear();
            cboSeasonFilter.Items.Add("Tất cả mùa vụ");
            int selectedIndex = 0;
            for (int i = 0; i < seasons.Count; i++)
            {
                cboSeasonFilter.Items.Add(seasons[i]);
                if (previousId.HasValue && seasons[i].MaMuaVu == previousId.Value)
                    selectedIndex = i + 1;
            }
            cboSeasonFilter.SelectedIndex = selectedIndex;
        }
        finally
        {
            suppressFilter = false;
        }
    }

    private void BindGrid()
    {
        grid.Rows.Clear();
        grid.ClearSelection();
        grid.CurrentCell = null;
        var vi = CultureInfo.GetCultureInfo("vi-VN");
        foreach (GrowthLogRecord log in logs)
        {
            string imageText;
            if (string.IsNullOrWhiteSpace(log.DuongDanAnh))
                imageText = "—";
            else if (log.DuongDanAnh.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                imageText = "Đã lưu ảnh";
            else
            {
                string fileName = Path.GetFileName(log.DuongDanAnh);
                imageText = string.IsNullOrWhiteSpace(fileName) ? log.DuongDanAnh : fileName;
            }

            int rowIndex = grid.Rows.Add(
                $"#{log.MaNhatKy}",
                log.TenMuaVu,
                log.TenNhaKinh,
                log.NgayGhi.ToString("dd/MM/yyyy", vi),
                log.TenNguoiGhi,
                log.NoiDung,
                imageText);
            grid.Rows[rowIndex].Tag = log;
        }
        UpdateActionButtons();
    }

    private async Task CreateLogAsync()
    {
        if (isBusy) return;
        if (AppSession.CurrentUserId is not int userId)
        {
            MessageBox.Show(FindForm(), "Không xác định được người dùng hiện tại.",
                Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (seasons.Count == 0)
        {
            try
            {
                using BusyOperation busy = AppBusyIndicator.Begin("Đang tải danh sách mùa vụ...");
                seasons = await repository.GetSeasonsAsync(lifetime.Token);
                PopulateSeasonFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "Không tải được mùa vụ: " + ex.Message,
                    "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        if (seasons.Count == 0)
        {
            MessageBox.Show(FindForm(), "Chưa có mùa vụ nào trong phạm vi của bạn để ghi nhật ký.",
                "Chưa có mùa vụ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        GrowthLogSeasonOption? currentSeason = null;
        foreach (GrowthLogSeasonOption s in seasons)
        {
            if (s.IsActive)
            {
                currentSeason = s;
                break;
            }
        }
        currentSeason ??= seasons[0];

        using var dialog = new GrowthLogDialog(seasons, existing: null, defaultSeason: currentSeason);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        SetBusy(true, "Đang lưu nhật ký mới...");
        try
        {
            await repository.CreateAsync(
                dialog.SelectedSeasonId,
                userId,
                dialog.RecordDate,
                dialog.ContentText,
                dialog.ImagePath,
                lifetime.Token);
            SetBusy(false);
            await ReloadAsync(reloadSeasons: false);
        }
        catch (Exception ex)
        {
            SetBusy(false);
            MessageBox.Show(FindForm(), "Không thể thêm nhật ký: " + ex.Message,
                "Lỗi lưu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task EditSelectedLogAsync()
    {
        if (isBusy) return;
        GrowthLogRecord? selected = GetSelectedLog();
        if (selected is null) return;

        if (seasons.Count == 0)
        {
            try
            {
                using BusyOperation busy = AppBusyIndicator.Begin("Đang tải danh sách mùa vụ...");
                seasons = await repository.GetSeasonsAsync(lifetime.Token);
                PopulateSeasonFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "Không tải được mùa vụ: " + ex.Message,
                    "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        using var dialog = new GrowthLogDialog(seasons, selected);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        SetBusy(true, $"Đang cập nhật nhật ký #{selected.MaNhatKy}...");
        try
        {
            await repository.UpdateAsync(
                selected.MaNhatKy,
                dialog.SelectedSeasonId,
                dialog.RecordDate,
                dialog.ContentText,
                dialog.ImagePath,
                lifetime.Token);
            SetBusy(false);
            await ReloadAsync(reloadSeasons: false);
        }
        catch (Exception ex)
        {
            SetBusy(false);
            MessageBox.Show(FindForm(), "Không thể cập nhật nhật ký: " + ex.Message,
                "Lỗi lưu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private GrowthLogRecord? GetSelectedLog() =>
        grid.SelectedRows.Count == 1 ? grid.SelectedRows[0].Tag as GrowthLogRecord : null;

    private void SetBusy(bool busy, string? message = null)
    {
        isBusy = busy;
        if (busy)
        {
            if (busyOperation is null)
                busyOperation = AppBusyIndicator.Begin(message ?? "Đang xử lý...");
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
        cboSeasonFilter.Enabled = !busy;
        searchBox.Enabled = !busy;
        if (message is not null)
        {
            lblStatus.ForeColor = AppColors.TextMuted;
            lblStatus.Text = message;
        }
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        bool hasSelection = GetSelectedLog() is not null;
        btnAdd.Enabled = !isBusy;
        btnEdit.Enabled = !isBusy && hasSelection;
    }
}
