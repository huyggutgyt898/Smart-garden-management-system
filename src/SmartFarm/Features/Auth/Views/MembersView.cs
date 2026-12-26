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
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Services;
using SmartFarm.Features.Garden.Models;
using SmartFarm.Features.Garden.Views;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Views;

/// <summary>Danh sách thật qua NhanVienService; không gọi Repository hoặc giữ dữ liệu xác thực.</summary>
public partial class MembersView : UserControl
{
    private readonly NhanVienService service;
    private readonly SearchBox search = new() { Width = 270 };
    private readonly AppComboBox role = new() { Width = 155 };
    private readonly AppComboBox active = new() { Width = 145 };
    private readonly AppComboBox assigned = new() { Width = 155 };
    private readonly AppComboBox greenhouse = new() { Width = 190 };
    private readonly AppButton refresh = new() { Text = "Làm mới", Kind = ButtonKind.Secondary, Width = 110 };
    private readonly AppButton export = new()
    {
        Text = "\uE896",
        Font = new Font("Segoe MDL2 Assets", 14F),
        Kind = ButtonKind.Secondary,
        Width = 38,
        Height = 36,
        AccessibleName = "Xuất danh sách nhân viên ra Excel",
        AccessibleDescription = "Xuất toàn bộ nhân viên khớp bộ lọc hiện tại"
    };
    private readonly AppButton add = new() { Text = "Thêm kỹ thuật viên", Width = 155 };
    private readonly AppButton edit = new() { Text = "Sửa hồ sơ", Kind = ButtonKind.Secondary, Width = 115 };
    private readonly AppButton detail = new() { Text = "Chi tiết", Kind = ButtonKind.Secondary, Width = 100 };
    private readonly AppButton assignment = new() { Text = "Phân công / Chuyển", Kind = ButtonKind.Secondary, Width = 185 };
    private readonly AppButton unassign = new() { Text = "Gỡ phân công", Kind = ButtonKind.Secondary, Width = 145 };
    private readonly AppButton changeRole = new() { Text = "Đổi vai trò", Kind = ButtonKind.Secondary, Width = 120 };
    private readonly AppButton toggleActive = new() { Text = "Khóa / Mở", Kind = ButtonKind.Secondary, Width = 140 };
    private readonly AppButton delete = new() { Text = "Xóa", Kind = ButtonKind.Danger, Width = 80 };
    private readonly AppButton previous = new() { Text = "Trang trước", Kind = ButtonKind.Secondary, Width = 120 };
    private readonly AppButton next = new() { Text = "Trang sau", Kind = ButtonKind.Secondary, Width = 115 };
    private readonly Label pageLabel = new() { AutoSize = true, Font = AppFonts.Body };
    private readonly Label notice = new()
    {
        Dock = DockStyle.Fill,
        Font = AppFonts.Small,
        AutoEllipsis = true,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly DataPane pane;
    private readonly System.Windows.Forms.Timer searchTimer = new() { Interval = 350 };
    private readonly ToolTip exportToolTip = new();
    private CancellationTokenSource? loadCts;
    private CancellationTokenSource? exportCts;
    private int loadVersion;
    private int pageNumber = 1;
    private long totalCount;
    private const int PageSize = 50;
    private bool loading, acting, hasPage, suppressFilters, released;
    private bool isGlobalAdmin;
    private EmployeeListItem? Selected => pane.SelectedTag as EmployeeListItem;

    public MembersView() : this(new NhanVienService()) { }
    public MembersView(NhanVienService service)
    {
        FeaturePage.Demand(Permission.ManageMembers);
        this.service = service ?? throw new ArgumentNullException(nameof(service));
        isGlobalAdmin = AppSession.IsAdmin && AppSession.CurrentGreenhouseId is null;
        InitializeComponent();
        pane = new DataPane(isGlobalAdmin
            ? new[] { "Mã", "Họ và tên", "Tên đăng nhập", "Email", "Số điện thoại", "Vai trò", "Trạng thái", "Nhà kính" }
            : new[] { "Mã", "Họ và tên", "Tên đăng nhập", "Email", "Số điện thoại", "Trạng thái", "Nhà kính" });
        search.Input.PlaceholderText = "Tìm tên, tài khoản, email, điện thoại...";
        role.Items.AddRange(new object[] { "Tất cả vai trò", "Quản trị viên", "Kỹ thuật viên" });
        active.Items.AddRange(new object[] { "Mọi trạng thái", "Hoạt động", "Đã khóa" });
        assigned.Items.AddRange(new object[] { "Mọi phân công", "KTV đã phân công", "KTV chưa phân công" });
        greenhouse.Items.Add(new GardenChoice(null, "Tất cả nhà kính"));
        role.SelectedIndex = active.SelectedIndex = assigned.SelectedIndex = greenhouse.SelectedIndex = 0;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = AppColors.Card };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.Controls.Add(isGlobalAdmin
            ? Toolbar(search, role, active, assigned, greenhouse, refresh, export)
            : Toolbar(search, refresh), 0, 0);
        layout.Controls.Add(isGlobalAdmin
            ? Toolbar(add, detail, edit, assignment, unassign, changeRole, toggleActive, delete)
            : Toolbar(add, detail, edit, toggleActive, unassign), 0, 1);
        layout.Controls.Add(notice, 0, 2);
        pane.Dock = DockStyle.Fill;
        layout.Controls.Add(pane, 0, 3);
        layout.Controls.Add(Toolbar(previous, pageLabel, next), 0, 4);
        FeaturePage.Attach(this, "Nhân viên", isGlobalAdmin
                ? "Quản trị toàn bộ tài khoản và nhà kính."
                : "Chỉ hiển thị KTV thuộc nhà kính do bạn quản lý.",
            new FeatureTab("Nhân viên & tài khoản", layout));
        search.SearchTextChanged += OnSearchChanged;
        searchTimer.Tick += OnSearchTick;
        if (isGlobalAdmin)
            foreach (AppComboBox combo in new[] { role, active, assigned, greenhouse })
                combo.SelectedIndexChanged += OnFilterChanged;
        refresh.Click += OnRefresh;
        exportToolTip.SetToolTip(export, "Xuất danh sách nhân viên ra Excel");
        export.Click += OnExport;
        previous.Click += OnPrevious;
        next.Click += OnNext;
        add.Click += OnAdd;
        edit.Click += OnEdit;
        detail.Click += OnDetail;
        assignment.Click += OnAssign;
        unassign.Click += OnUnassign;
        changeRole.Click += OnChangeRole;
        toggleActive.Click += OnToggleActive;
        delete.Click += OnDelete;
        pane.Grid.SelectionChanged += OnSelectionChanged;
        pane.Grid.CellDoubleClick += OnGridCellDoubleClick;
        pane.RetryClicked += OnRefresh;
        Load += OnLoad;
        UpdateControls();
    }

    private static FlowLayoutPanel Toolbar(params Control[] controls)
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 4, 0, 4),
            Margin = Padding.Empty,
            BackColor = AppColors.Card
        };
        foreach (Control control in controls) { control.Margin = new Padding(0, 3, 8, 3); bar.Controls.Add(control); }
        return bar;
    }
    public Task RefreshAsync() => LoadAsync(refreshGardens: isGlobalAdmin);
    private async void OnLoad(object? sender, EventArgs e)
    { if (LicenseManager.UsageMode != LicenseUsageMode.Designtime) await RefreshAsync(); }
    private void OnSearchChanged(object? sender, EventArgs e)
    {
        if (acting) return;
        searchTimer.Stop();
        loadCts?.Cancel();
        loadVersion++;
        loading = false;
        hasPage = false; // Không thao tác trên bảng cũ khi đang chờ debounce.
        pane.ShowLoading("Đang chờ tìm kiếm...");
        UpdateControls();
        searchTimer.Start();
    }
    private async void OnSearchTick(object? sender, EventArgs e) { searchTimer.Stop(); pageNumber = 1; await LoadAsync(); }
    private async void OnFilterChanged(object? sender, EventArgs e)
    { if (!suppressFilters && !acting) { pageNumber = 1; await LoadAsync(); } }
    private async void OnRefresh(object? sender, EventArgs e) { if (!acting) await RefreshAsync(); }
    private async void OnExport(object? sender, EventArgs e)
    {
        if (!isGlobalAdmin || !CanAct(Permission.ManageMembers)) return;

        using var dialog = new SaveFileDialog
        {
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            DefaultExt = "xlsx",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = "NhanVien_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".xlsx",
            Title = "Xuất danh sách nhân viên"
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        exportCts = cts;
        acting = true;
        searchTimer.Stop();
        UpdateControls();
        using BusyOperation busy = AppBusyIndicator.Begin("Đang xuất danh sách nhân viên...");
        try
        {
            var employees = new List<EmployeeListItem>();
            var employeeIds = new HashSet<int>();
            long expectedTotal = -1;
            int exportPage = 1;
            while (true)
            {
                Result<EmployeePage> result = await service.GetEmployeePageAsync(
                    CreateQuery(exportPage, 200), cts.Token);
                if (released || cts.IsCancellationRequested) return;
                if (result.IsFailure || result.Data is null)
                {
                    MessageBox.Show(this,
                        result.IsFailure ? result.Message : "Database không trả về danh sách nhân viên hợp lệ.",
                        "Không thể xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                EmployeePage page = result.Data;
                if (expectedTotal < 0) expectedTotal = page.TotalCount;
                else if (page.TotalCount != expectedTotal)
                    throw new InvalidOperationException("Danh sách đã thay đổi trong lúc xuất. Hãy tải lại rồi thử lại.");

                foreach (EmployeeListItem employee in page.Items)
                {
                    if (!employeeIds.Add(employee.NguoiDungID))
                        throw new InvalidOperationException("Danh sách đã thay đổi trong lúc xuất. Hãy tải lại rồi thử lại.");
                    employees.Add(employee);
                }

                if (employees.Count >= expectedTotal) break;
                if (page.Items.Count == 0)
                    throw new InvalidOperationException("Không thể đọc đủ danh sách nhân viên. Hãy tải lại rồi thử lại.");
                exportPage++;
            }

            await Task.Run(
                () => EmployeeExcelService.Write(dialog.FileName, employees, cts.Token),
                cts.Token);
            if (released) return;
            ShowNotice("Đã xuất " + employees.Count + " nhân viên ra Excel.", false);
            MessageBox.Show(this, "Đã xuất " + employees.Count + " nhân viên ra tệp Excel.",
                "Xuất Excel hoàn tất", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (!released)
                MessageBox.Show(this, "Quá thời gian xuất dữ liệu. Hãy thử lại.",
                    "Không thể xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            if (!released)
                MessageBox.Show(this, "Không thể xuất danh sách nhân viên: " + exception.Message,
                    "Không thể xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (ReferenceEquals(exportCts, cts)) exportCts = null;
            acting = false;
            if (!released) UpdateControls();
        }
    }

    private EmployeeQuery CreateQuery(int requestedPage, int pageSize) => new()
    {
        Keyword = search.SearchText,
        VaiTro = isGlobalAdmin
            ? role.SelectedIndex switch { 1 => RoleEnum.Admin, 2 => RoleEnum.Technician, _ => null }
            : RoleEnum.Technician,
        TrangThai = isGlobalAdmin ? active.SelectedIndex switch { 1 => true, 2 => false, _ => null } : null,
        DaPhanCong = isGlobalAdmin ? assigned.SelectedIndex switch { 1 => true, 2 => false, _ => null } : null,
        NhaKinhID = isGlobalAdmin ? (greenhouse.SelectedItem as GardenChoice)?.Id : null,
        PageNumber = requestedPage,
        PageSize = pageSize
    };
    private async void OnPrevious(object? sender, EventArgs e)
    { if (pageNumber > 1 && !acting && !loading) { pageNumber--; await LoadAsync(); } }
    private async void OnNext(object? sender, EventArgs e)
    { if ((long)pageNumber * PageSize < totalCount && !acting && !loading) { pageNumber++; await LoadAsync(); } }
    private void OnSelectionChanged(object? sender, EventArgs e) => UpdateControls();

    private async Task LoadAsync(int? preferId = null, bool refreshGardens = false)
    {
        if (released || acting) return;
        using BusyOperation busy = AppBusyIndicator.Begin("Đang tải danh sách nhân viên...");
        searchTimer.Stop();
        loadCts?.Cancel();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        loadCts = cts;
        int version = ++loadVersion;
        int? keepId = preferId ?? Selected?.NguoiDungID;
        loading = true;
        hasPage = false;
        pane.Clear();
        pane.ShowLoading("Đang tải nhân viên...");
        pageLabel.Text = "Đang tải...";
        UpdateControls();
        try
        {
            if (refreshGardens)
            {
                int? selectedGarden = (greenhouse.SelectedItem as GardenChoice)?.Id;
                Result<IReadOnlyList<GardenDto>> gardens = await service.GetGardensAsync(cancellationToken: cts.Token);
                if (released || version != loadVersion) return;
                if (gardens.IsFailure) { pane.ShowError(gardens.Message); return; }
                if (gardens.Data is null) { pane.ShowError("Database không trả về danh sách nhà kính hợp lệ."); return; }
                suppressFilters = true;
                try
                {
                    greenhouse.Items.Clear();
                    greenhouse.Items.Add(new GardenChoice(null, "Tất cả nhà kính"));
                    int index = 0;
                    foreach (GardenDto garden in gardens.Data)
                    {
                        int addedIndex = greenhouse.Items.Add(new GardenChoice(garden.NhaKinhID, garden.TenNhaKinh));
                        if (garden.NhaKinhID == selectedGarden) index = addedIndex;
                    }
                    greenhouse.SelectedIndex = index;
                }
                finally { suppressFilters = false; }
            }
            EmployeeQuery query = CreateQuery(pageNumber, PageSize);
            Result<EmployeePage> result = await service.GetEmployeePageAsync(query, cts.Token);
            if (released || version != loadVersion || cts.IsCancellationRequested) return;
            if (result.IsFailure) { pane.ShowError(result.Message); return; }
            if (result.Data is null) { pane.ShowError("Database không trả về trang nhân viên hợp lệ."); return; }
            EmployeePage page = result.Data;
            totalCount = page.TotalCount;
            if (totalCount == 0) pageNumber = 1;
            if (page.Items.Count == 0 && pageNumber > 1 && totalCount > 0)
            { pageNumber = (int)((totalCount - 1) / PageSize + 1); await LoadAsync(preferId); return; }
            var rows = new List<DataRowItem>();
            foreach (EmployeeListItem item in page.Items)
                rows.Add(new DataRowItem(isGlobalAdmin
                    ? new[] { "#" + item.NguoiDungID, item.HoTen, item.TenDangNhap, item.Email,
                        item.SoDienThoai ?? "—", item.VaiTro.ToDisplayName(), item.TrangThai ? "Hoạt động" : "Đã khóa",
                        item.VaiTro == RoleEnum.Admin
                            ? item.NhaKinhID is int greenhouseId
                                ? item.TenNhaKinh ?? "Nhà kính #" + greenhouseId
                                : "Tất cả nhà kính"
                            : item.TenNhaKinh ?? "Chưa phân công" }
                    : new[] { "#" + item.NguoiDungID, item.HoTen, item.TenDangNhap, item.Email,
                        item.SoDienThoai ?? "—", item.TrangThai ? "Hoạt động" : "Đã khóa",
                        item.TenNhaKinh ?? "Chưa phân công" }, item));
            pane.SetRows(rows, "Không có nhân viên phù hợp với bộ lọc.");
            pane.ClearSelection();
            if (keepId is int id) pane.SelectWhere(tag => tag is EmployeeListItem item && item.NguoiDungID == id);
            hasPage = true;
            pageLabel.Text = "Trang " + pageNumber + "/" + Math.Max(1, (totalCount + PageSize - 1) / PageSize) + " · " + totalCount + " nhân viên";
        }
        catch (OperationCanceledException)
        { if (!released && version == loadVersion) pane.ShowError("Quá thời gian tải dữ liệu. Hãy thử lại."); }
        catch (Exception)
        { if (!released && version == loadVersion) pane.ShowError("Không thể tải dữ liệu nhân viên. Hãy thử lại."); }
        finally
        {
            if (ReferenceEquals(loadCts, cts)) loadCts = null;
            if (!released && version == loadVersion)
            { loading = false; if (!hasPage) pageLabel.Text = "Chưa tải được dữ liệu"; UpdateControls(); }
        }
    }

    private async void OnAdd(object? sender, EventArgs e)
    {
        if (!isGlobalAdmin)
        {
            if (Selected is not null || !CanAct(Permission.ManageGreenhouses)) return;
            using var dialog = new TechnicianPickerDialog(service);
            if (dialog.ShowDialog(FindForm()) == DialogResult.OK && !released)
            {
                ShowNotice(dialog.ResultMessage, false);
                await LoadAsync();
            }
            return;
        }

        await EditAsync(null);
    }
    private async void OnEdit(object? sender, EventArgs e) { if (Selected is { } selected) await EditAsync(selected.NguoiDungID); }
    private async Task EditAsync(int? id)
    {
        if (!CanAct(id.HasValue ? Permission.ManageMembers : Permission.ManageAccounts)) return;
        acting = true;
        UpdateControls();
        int? savedId = null;
        string message = string.Empty;
        try
        {
            using var dialog = new EmployeeEditDialog(id, service);
            if (dialog.ShowDialog(FindForm()) == DialogResult.OK) { savedId = dialog.SavedEmployeeId; message = dialog.SuccessMessage; }
        }
        catch (UnauthorizedAccessException) { ShowNotice("Bạn không có quyền thực hiện thao tác này.", true); }
        catch (Exception) { ShowNotice("Không thể mở hộp thoại nhân viên. Hãy thử lại.", true); }
        finally { acting = false; if (!released) UpdateControls(); }
        if (savedId.HasValue && !released) { ShowNotice(message, false); await LoadAsync(savedId); }
    }
    private void OnDetail(object? sender, EventArgs e)
    {
        if (Selected is { } employee) ShowDetail(employee);
    }
    private void OnGridCellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || pane.Grid.Rows[e.RowIndex].Tag is not EmployeeListItem employee) return;
        ShowDetail(employee);
    }
    private void ShowDetail(EmployeeListItem employee)
    {
        if (!CanAct(Permission.ManageMembers)) return;
        acting = true;
        UpdateControls();
        try { using var dialog = new EmployeeDetailDialog(employee.NguoiDungID, service); dialog.ShowDialog(FindForm()); }
        catch (UnauthorizedAccessException) { ShowNotice("Bạn không có quyền xem nhân viên.", true); }
        catch (Exception) { ShowNotice("Không thể mở chi tiết nhân viên. Hãy thử lại.", true); }
        finally { acting = false; if (!released) UpdateControls(); }
    }
    private async void OnAssign(object? sender, EventArgs e)
    {
        if (!CanAct(Permission.ManageGreenhouses) || Selected is not { VaiTro: RoleEnum.Technician, TrangThai: true } employee) return;
        acting = true;
        UpdateControls();
        bool changed = false;
        string message = string.Empty;
        try
        {
            using var dialog = new EmployeeAssignmentDialog(employee, service);
            changed = dialog.ShowDialog(FindForm()) == DialogResult.OK;
            message = dialog.ResultMessage;
        }
        catch (UnauthorizedAccessException) { ShowNotice("Bạn không có quyền phân công.", true); }
        catch (Exception) { ShowNotice("Không thể mở hộp thoại phân công. Hãy thử lại.", true); }
        finally { acting = false; if (!released) UpdateControls(); }
        if (changed && !released) { ShowNotice(message, false); await LoadAsync(employee.NguoiDungID); }
    }
    private async void OnUnassign(object? sender, EventArgs e)
    {
        if (!CanAct(Permission.ManageGreenhouses) || Selected is not { VaiTro: RoleEnum.Technician, NhaKinhID: int house } employee) return;
        if (!Confirm("Gỡ phân công của " + employee.HoTen + " khỏi " + employee.TenNhaKinh + "?")) return;
        await WriteAsync(employee, async () =>
        {
            Result<AssignmentOutcome> result = isGlobalAdmin
                ? await service.UnassignTechnicianAsync(house, employee.NguoiDungID)
                : await service.UnassignTechnicianFromManagedGreenhouseAsync(house, employee.NguoiDungID);
            return result.IsSuccess ? Result<int>.Success(employee.NguoiDungID, result.Message)
                : Result<int>.Failure(result.ErrorKind, result.Message);
        });
    }
    private async void OnToggleActive(object? sender, EventArgs e)
    {
        if (!CanAct(Permission.ManageAccounts) || Selected is not { } employee) return;
        if (!Confirm((employee.TrangThai ? "Khóa" : "Mở lại") + " tài khoản " + employee.TenDangNhap + "?")) return;
        EmployeeSnapshot expected = Snapshot(employee);
        await WriteAsync(employee, () => service.SetEmployeeActiveAsync(employee.NguoiDungID, !employee.TrangThai, expected));
    }
    private async void OnChangeRole(object? sender, EventArgs e)
    {
        if (!CanAct(Permission.AssignRoles) || Selected is not { } employee) return;
        using var dialog = new Form
        {
            Text = "Đổi vai trò · " + employee.HoTen,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(460, 200),
            BackColor = AppColors.Card,
            Padding = new Padding(16)
        };
        var combo = new AppComboBox { Dock = DockStyle.Top };
        combo.Items.AddRange(new object[] { RoleEnum.Admin.ToDisplayName(), RoleEnum.Technician.ToDisplayName() });
        combo.SelectedIndex = employee.VaiTro == RoleEnum.Admin ? 0 : 1;
        var text = new Label
        {
            Text = "Bàn giao nhà kính hoặc gỡ phân công trước khi đổi vai trò. Nhân viên sẽ cần đăng nhập lại.",
            Dock = DockStyle.Top,
            Height = 72,
            Font = AppFonts.Body
        };
        var save = new AppButton { Text = "Xác nhận", DialogResult = DialogResult.OK, Width = 130 };
        var cancel = new AppButton { Text = "Hủy", DialogResult = DialogResult.Cancel, Kind = ButtonKind.Secondary, Width = 100 };
        dialog.Controls.Add(combo);
        dialog.Controls.Add(text);
        dialog.Controls.Add(ViewLayout.Actions(save, cancel));
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        RoleEnum target = combo.SelectedIndex == 0 ? RoleEnum.Admin : RoleEnum.Technician;
        if (target == employee.VaiTro) return;
        EmployeeSnapshot expected = Snapshot(employee);
        await WriteAsync(employee, () => service.ChangeEmployeeRoleAsync(employee.NguoiDungID, target, expected));
    }
    private async void OnDelete(object? sender, EventArgs e)
    {
        if (!CanAct(Permission.ManageAccounts) || Selected is not { VaiTro: RoleEnum.Technician, NhaKinhID: null } employee) return;
        if (!Confirm("Xóa tài khoản " + employee.TenDangNhap + "? Nếu có công việc hoặc nhật ký lịch sử, hãy dùng Khóa tài khoản.")) return;
        EmployeeSnapshot expected = Snapshot(employee);
        await WriteAsync(employee, () => service.DeleteEmployeeAsync(employee.NguoiDungID, expected));
    }
    private async Task WriteAsync(EmployeeListItem employee, Func<Task<Result<int>>> write)
    {
        if (acting || loading || released) return;
        using BusyOperation busy = AppBusyIndicator.Begin("Đang cập nhật hồ sơ nhân viên...");
        acting = true;
        UpdateControls();
        ShowNotice("Đang lưu...", false);
        Result<int>? result = null;
        try { result = await write(); }
        catch (Exception) { if (!released) ShowNotice("Chưa xác định thay đổi đã lưu hay chưa. Hãy làm mới trước khi thử lại.", true); }
        finally { acting = false; if (!released) UpdateControls(); }
        if (released || result is null) return;
        ShowNotice(result.Message, result.IsFailure);
        await LoadAsync(employee.NguoiDungID);
    }
    private static EmployeeSnapshot Snapshot(EmployeeListItem employee) => new()
    {
        TaiKhoan = new UserAssignmentInfo
        {
            NguoiDungID = employee.NguoiDungID,
            VaiTro = employee.VaiTro,
            TrangThai = employee.TrangThai,
            NhaKinhID = employee.NhaKinhID
        },
        HoTen = employee.HoTen,
        TenDangNhap = employee.TenDangNhap,
        Email = employee.Email,
        SoDienThoai = employee.SoDienThoai
    };
    private bool Confirm(string message) => MessageBox.Show(FindForm(), message, Constants.AppName,
        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    private bool CanAct(Permission permission) => !released && !acting && !loading && hasPage && AuthorizationService.HasPermission(permission);
    private void ShowNotice(string message, bool error) { notice.Text = message; notice.ForeColor = error ? AppColors.Error : AppColors.TextSecondary; }
    private void UpdateControls()
    {
        if (released) return;
        bool manage = !acting && !loading && hasPage && AuthorizationService.HasPermission(Permission.ManageMembers);
        EmployeeListItem? selected = Selected;
        bool hasSelection = manage && selected is not null;
        detail.Visible = edit.Visible = toggleActive.Visible = true;
        assignment.Visible = changeRole.Visible = delete.Visible = isGlobalAdmin;
        unassign.Visible = true;
        add.Enabled = manage && AuthorizationService.HasPermission(Permission.ManageAccounts) && selected is null;
        detail.Enabled = edit.Enabled = hasSelection;
        assignment.Enabled = hasSelection && selected is { VaiTro: RoleEnum.Technician, TrangThai: true };
        unassign.Enabled = hasSelection && selected is { VaiTro: RoleEnum.Technician, NhaKinhID: not null };
        changeRole.Enabled = hasSelection && selected!.NguoiDungID != AppSession.CurrentUserId && AuthorizationService.HasPermission(Permission.AssignRoles);
        toggleActive.Text = selected?.TrangThai == false ? "Mở tài khoản" : "Khóa tài khoản";
        toggleActive.Enabled = hasSelection && selected!.NguoiDungID != AppSession.CurrentUserId && AuthorizationService.HasPermission(Permission.ManageAccounts);
        delete.Enabled = hasSelection && selected is { VaiTro: RoleEnum.Technician, NhaKinhID: null } && selected.NguoiDungID != AppSession.CurrentUserId;
        refresh.Enabled = !acting;
        previous.Enabled = manage && pageNumber > 1;
        next.Enabled = manage && (long)pageNumber * PageSize < totalCount;
        search.Enabled = !acting;
        foreach (AppComboBox combo in new[] { role, active, assigned, greenhouse })
            combo.Enabled = isGlobalAdmin && !acting && !loading;
        export.Enabled = isGlobalAdmin && manage;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F5 && !acting && !released)
        {
            _ = RefreshAsync();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }
    private void ReleaseMembersResources()
    {
        if (released) return;
        released = true;
        loadVersion++;
        loadCts?.Cancel();
        exportCts?.Cancel();
        pane.Grid.SelectionChanged -= OnSelectionChanged;
        pane.Grid.CellDoubleClick -= OnGridCellDoubleClick;
        searchTimer.Stop();
        searchTimer.Dispose();
        exportToolTip.Dispose();
    }
    private sealed record GardenChoice(int? Id, string Name) { public override string ToString() => Name; }
}
