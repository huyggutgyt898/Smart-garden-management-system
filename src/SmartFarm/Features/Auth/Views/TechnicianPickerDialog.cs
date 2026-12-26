using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Services;
using SmartFarm.Features.Garden.Models;
using SmartFarm.Features.Garden.Views;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Views;

internal sealed class TechnicianPickerDialog : Form
{
    private const int PageSize = 50;

    private readonly NhanVienService service;
    private readonly SearchBox search = new() { Width = 300 };
    private readonly DataPane pane = new(new[] { "Mã", "Họ và tên", "Tài khoản", "Nhà kính hiện tại" });
    private readonly AppButton refresh = new() { Text = "Làm mới", Kind = ButtonKind.Secondary, Width = 110 };
    private readonly AppButton previous = new() { Text = "Trang trước", Kind = ButtonKind.Secondary, Width = 120 };
    private readonly AppButton next = new() { Text = "Trang sau", Kind = ButtonKind.Secondary, Width = 115 };
    private readonly AppButton add = new() { Text = "Thêm vào nhà kính", Width = 165, Enabled = false };
    private readonly AppButton cancel = new() { Text = "Đóng", Kind = ButtonKind.Secondary, Width = 100 };
    private readonly Label pageLabel = new() { AutoSize = true, Font = AppFonts.Body };
    private readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 350 };
    private GardenDto? managedGreenhouse;
    private CancellationTokenSource? loadCts;
    private int pageNumber = 1;
    private long totalCount;
    private bool isBusy;
    private bool isDisposed;

    public string ResultMessage { get; private set; } = string.Empty;

    public TechnicianPickerDialog(NhanVienService service)
    {
        this.service = service ?? throw new ArgumentNullException(nameof(service));
        FeaturePage.Demand(Permission.ManageMembers);
        FeaturePage.Demand(Permission.ManageGreenhouses);

        Text = "Chọn kỹ thuật viên";
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppColors.Background;
        MinimumSize = new Size(720, 440);
        ClientSize = new Size(900, 560);
        Padding = new Padding(18);

        var title = new Label
        {
            Text = "Thêm KTV vào nhà kính do bạn quản lý",
            Dock = DockStyle.Top,
            Height = 36,
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = AppColors.TextPrimary
        };
        var subtitle = new Label
        {
            Text = "Chỉ KTV chưa được gán nhà kính mới xuất hiện. KTV đang thuộc nhà kính khác không thể chuyển vào đây.",
            Dock = DockStyle.Top,
            Height = 38,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextMuted,
            AutoEllipsis = true
        };
        search.Input.PlaceholderText = "Tìm KTV theo tên hoặc tài khoản...";
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 46,
            WrapContents = false,
            BackColor = AppColors.Card,
            Padding = new Padding(0, 4, 0, 4)
        };
        toolbar.Controls.Add(search);
        toolbar.Controls.Add(refresh);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 8, 0, 0)
        };
        footer.Controls.AddRange(new Control[] { previous, pageLabel, next, add, cancel });
        pane.Dock = DockStyle.Fill;

        Controls.Add(pane);
        Controls.Add(footer);
        Controls.Add(toolbar);
        Controls.Add(subtitle);
        Controls.Add(title);

        search.SearchTextChanged += OnSearchChanged;
        searchTimer.Tick += OnSearchTick;
        pane.Grid.SelectionChanged += OnSelectionChanged;
        pane.RetryClicked += OnRetry;
        refresh.Click += OnRefresh;
        previous.Click += OnPrevious;
        next.Click += OnNext;
        add.Click += OnAdd;
        cancel.Click += (_, _) => Close();
        Shown += OnShown;
        FormClosed += OnFormClosed;
        UpdateControls();
    }

    private async void OnShown(object? sender, EventArgs e) => await LoadAsync(loadManagedGreenhouses: true);

    private void OnSearchChanged(object? sender, EventArgs e)
    {
        if (isBusy) return;
        searchTimer.Stop();
        pageNumber = 1;
        pane.ClearSelection();
        pane.ShowLoading("Đang chờ tìm kiếm...");
        UpdateControls();
        searchTimer.Start();
    }

    private async void OnSearchTick(object? sender, EventArgs e)
    {
        searchTimer.Stop();
        await LoadAsync();
    }

    private async void OnRefresh(object? sender, EventArgs e) => await LoadAsync(loadManagedGreenhouses: true);
    private async void OnRetry(object? sender, EventArgs e) => await LoadAsync(loadManagedGreenhouses: true);

    private async void OnPrevious(object? sender, EventArgs e)
    {
        if (!isBusy && pageNumber > 1)
        {
            pageNumber--;
            await LoadAsync();
        }
    }

    private async void OnNext(object? sender, EventArgs e)
    {
        if (!isBusy && (long)pageNumber * PageSize < totalCount)
        {
            pageNumber++;
            await LoadAsync();
        }
    }

    private void OnSelectionChanged(object? sender, EventArgs e) => UpdateControls();

    private async void OnAdd(object? sender, EventArgs e)
    {
        if (isBusy || pane.SelectedTag is not EmployeeListItem employee || managedGreenhouse is null)
            return;

        try
        {
            GardenDto targetGreenhouse = managedGreenhouse;
            using var dialog = new EmployeeAssignmentDialog(employee, service, new[] { targetGreenhouse });
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            ResultMessage = dialog.ResultMessage;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Bạn không có quyền phân công KTV.", Constants.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception)
        {
            MessageBox.Show(this, "Không thể mở hộp thoại phân công. Hãy thử lại.", Constants.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task LoadAsync(bool loadManagedGreenhouses = false)
    {
        if (isBusy || isDisposed) return;
        isBusy = true;
        searchTimer.Stop();
        loadCts?.Cancel();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        loadCts = cts;
        pane.Clear();
        pane.ShowLoading("Đang tải danh sách KTV...");
        UpdateControls();

        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải danh sách KTV có thể thêm...");
        try
        {
            if (loadManagedGreenhouses || managedGreenhouse is null)
            {
                Result<GardenDto> managed = await service.GetCurrentManagedGreenhouseAsync(cts.Token);
                if (isDisposed || cts.IsCancellationRequested) return;
                if (managed.IsFailure)
                {
                    pane.ShowError(managed.Message);
                    return;
                }

                managedGreenhouse = managed.Data;
            }

            if (managedGreenhouse is null)
            {
                pane.ShowMessage("Tài khoản này chưa được gắn với nhà kính nào.");
                totalCount = 0;
                pageLabel.Text = "Chưa có nhà kính";
                return;
            }

            EmployeePage page;
            while (true)
            {
                var query = new EmployeeQuery
                {
                    Keyword = search.SearchText,
                    PageNumber = pageNumber,
                    PageSize = PageSize
                };
                Result<EmployeePage> result = await service.GetAssignableTechniciansAsync(query, cts.Token);
                if (isDisposed || cts.IsCancellationRequested) return;
                if (result.IsFailure)
                {
                    pane.ShowError(result.Message);
                    return;
                }
                if (result.Data is null)
                {
                    pane.ShowError("Database không trả về danh sách KTV hợp lệ.");
                    return;
                }

                page = result.Data;
                if (page.Items.Count > 0 || pageNumber <= 1) break;
                if (page.TotalCount == 0)
                {
                    pageNumber = 1;
                    break;
                }

                int lastPage = (int)((page.TotalCount - 1) / PageSize + 1);
                if (lastPage >= pageNumber) break;
                pageNumber = lastPage;
            }
            totalCount = page.TotalCount;

            var rows = new List<DataRowItem>(page.Items.Count);
            foreach (EmployeeListItem item in page.Items)
                rows.Add(new DataRowItem(new[]
                {
                    "#" + item.NguoiDungID,
                    item.HoTen,
                    item.TenDangNhap,
                    item.TenNhaKinh ?? "Chưa phân công"
                }, item));
            pane.SetRows(rows, "Không có KTV nào phù hợp để thêm.");
            pane.ClearSelection();
            pageLabel.Text = "Trang " + pageNumber + "/" + Math.Max(1, (totalCount + PageSize - 1) / PageSize)
                + " · " + totalCount + " KTV";
        }
        catch (OperationCanceledException)
        {
            if (!isDisposed) pane.ShowError("Quá thời gian tải danh sách KTV. Hãy thử lại.");
        }
        catch (Exception)
        {
            if (!isDisposed) pane.ShowError("Không thể tải danh sách KTV. Hãy thử lại.");
        }
        finally
        {
            if (ReferenceEquals(loadCts, cts)) loadCts = null;
            if (!isDisposed)
            {
                isBusy = false;
                UpdateControls();
            }
        }
    }

    private void UpdateControls()
    {
        if (isDisposed) return;
        refresh.Enabled = !isBusy;
        search.Enabled = !isBusy;
        previous.Enabled = !isBusy && pageNumber > 1;
        next.Enabled = !isBusy && (long)pageNumber * PageSize < totalCount;
        add.Enabled = !isBusy && managedGreenhouse is not null && pane.SelectedTag is EmployeeListItem;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5 && !isBusy)
        {
            _ = LoadAsync(loadManagedGreenhouses: true);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        isDisposed = true;
        loadCts?.Cancel();
        searchTimer.Stop();
        searchTimer.Dispose();
    }
}
