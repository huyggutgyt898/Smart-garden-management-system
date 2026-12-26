using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Garden.Models;
using SmartFarm.Features.Garden.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Garden.Views;

/// <summary>
/// Hộp thoại "Thêm nhà kính" / "Cập nhật nhà kính" (WinForms, dùng control App* của project).
/// <list type="bullet">
/// <item>Thêm: <c>new GardenDialog()</c>. Sửa: <c>new GardenDialog(nhaKinhId)</c>.</item>
/// <item>Chỉ gọi <see cref="GardenService"/>; không gọi Repository và không đụng database khi bấm Hủy.</item>
/// <item>Trả <see cref="DialogResult.OK"/> khi lưu thành công (xem <see cref="SavedGardenId"/>);
/// màn hình danh sách chỉ cần tải lại khi nhận OK.</item>
/// <item>Người quản lý chọn từ danh sách Admin do Service trả về (hiển thị tên, lưu NguoiDungID).
/// Phân công kỹ thuật viên là nghiệp vụ riêng, không nằm trong hộp thoại này.</item>
/// </list>
/// Quyền được kiểm tra ở 3 lớp: constructor, ngay trước khi lưu, và GardenService (đọc lại từ database).
/// </summary>
public class GardenDialog : Form
{
    private const string NoManagerText = "— Chưa chọn người quản lý —";

    /// <summary>Một dòng của combobox: hiển thị <see cref="Text"/>, lưu <see cref="Id"/> (null = chưa chọn).</summary>
    private sealed class ManagerItem
    {
        public ManagerItem(int? id, string text) { Id = id; Text = text; }
        public int? Id { get; }
        public string Text { get; }
        public override string ToString() => Text;
    }

    private readonly GardenService service;
    private readonly int? greenhouseId;
    private readonly bool isScopedAdmin;

    private readonly Label lblTitle = new()
    {
        Dock = DockStyle.Top,
        Height = 44,
        Font = new Font("Segoe UI", 14F, FontStyle.Bold),
        ForeColor = AppColors.TextPrimary,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly AppTextBox txtName = new();
    private readonly AppTextBox txtLocation = new();
    private readonly AppComboBox cboManager = new();
    private readonly Label lblNameError = CreateErrorLabel();
    private readonly Label lblLocationError = CreateErrorLabel();
    private readonly Label lblManagerError = CreateErrorLabel();
    private readonly Label lblStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 42,
        Font = AppFonts.Small,
        ForeColor = AppColors.Error,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly AppButton btnSave = new() { Text = "Lưu", Width = 120 };
    private readonly AppButton btnCancel = new() { Text = "Hủy", Kind = ButtonKind.Secondary, Width = 110 };
    private readonly AppButton btnRetry = new() { Text = "Tải lại", Kind = ButtonKind.Secondary, Width = 110, Visible = false };

    private CancellationTokenSource? loadCts;
    private bool isBusy;       // đang tải hoặc đang lưu: khóa mọi thao tác gửi trùng
    private bool isSaving;     // đang lưu: không cho đóng để chắc chắn nhận được kết quả
    private bool canEdit;      // đã tải xong dữ liệu cần thiết
    private bool loadFailed;

    /// <summary>true khi cập nhật một nhà kính có sẵn; false khi thêm mới.</summary>
    public bool IsEditMode => greenhouseId.HasValue;

    /// <summary>NhaKinhID vừa được thêm/cập nhật. Chỉ có giá trị khi DialogResult = OK.</summary>
    public int? SavedGardenId { get; private set; }

    /// <summary>Thông báo thành công do Service trả về. Rỗng nếu chưa lưu.</summary>
    public string SuccessMessage { get; private set; } = string.Empty;

    /// <summary>Chế độ "Thêm nhà kính".</summary>
    public GardenDialog() : this(null, new GardenService()) { }

    /// <summary>Chế độ "Cập nhật nhà kính" cho nhà kính có mã <paramref name="greenhouseId"/>.</summary>
    public GardenDialog(int greenhouseId) : this(greenhouseId, new GardenService()) { }

    public GardenDialog(int? greenhouseId, GardenService service)
    {
        // Lớp bảo vệ thứ nhất: Kỹ thuật viên không thể mở hộp thoại này dù gọi từ đường khác.
        FeaturePage.Demand(Permission.ManageGreenhouses);
        if (greenhouseId is <= 0) throw new ArgumentOutOfRangeException(nameof(greenhouseId));
        if (greenhouseId.HasValue && !AuthorizationService.CanAccessGreenhouse(greenhouseId.Value))
            throw new UnauthorizedAccessException("Nhà kính nằm ngoài phạm vi được giao của bạn.");
        if (greenhouseId is null
            && AppSession.CurrentUser is { VaiTro: RoleEnum.Admin, NhaKinhID: not null })
            throw new UnauthorizedAccessException("Chỉ Admin tổng mới được thêm nhà kính.");
        this.service = service ?? throw new ArgumentNullException(nameof(service));
        this.greenhouseId = greenhouseId;
        isScopedAdmin = AppSession.CurrentUser is { VaiTro: RoleEnum.Admin, NhaKinhID: not null };

        string title = IsEditMode ? "Cập nhật nhà kính" : "Thêm nhà kính";
        Text = title;
        lblTitle.Text = title;
        Icon = UiAssets.CreateAppIcon();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppColors.Card;
        Padding = new Padding(20, 16, 20, 8);
        ClientSize = new Size(460, 500);

        // Người quản lý chỉ được chọn trong danh sách, không gõ tên tự do.
        cboManager.DropDownStyle = ComboBoxStyle.DropDownList;
        cboManager.AutoCompleteMode = AutoCompleteMode.None;

        txtName.TabIndex = 0;
        txtLocation.TabIndex = 1;
        cboManager.TabIndex = 2;
        btnSave.TabIndex = 3;
        btnCancel.TabIndex = 4;
        btnRetry.TabIndex = 5;

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppColors.Card,
            Padding = new Padding(3, 2, 8, 2)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddField(fields, 0, "Tên nhà kính *", txtName, lblNameError);
        AddField(fields, 1, "Vị trí", txtLocation, lblLocationError);
        AddField(fields, 2, isScopedAdmin ? "Người quản lý (chỉ xem)" : "Người quản lý",
            cboManager, lblManagerError);

        FlowLayoutPanel actions = ViewLayout.Actions(btnSave, btnCancel, btnRetry);

        // Thứ tự Add quyết định vị trí dock: Fill trước, rồi Top, rồi hai vùng Bottom.
        Controls.Add(fields);
        Controls.Add(lblTitle);
        Controls.Add(lblStatus);
        Controls.Add(actions);

        AcceptButton = btnSave;
        CancelButton = btnCancel;

        txtName.TextChanged += (_, _) => lblNameError.Text = string.Empty;
        txtLocation.TextChanged += (_, _) => lblLocationError.Text = string.Empty;
        cboManager.SelectedIndexChanged += (_, _) => lblManagerError.Text = string.Empty;

        btnSave.Click += async (_, _) => await SaveAsync();
        btnRetry.Click += async (_, _) => await LoadAsync();
        btnCancel.Click += (_, _) =>
        {
            // Hủy: không gọi Service, không ghi database.
            DialogResult = DialogResult.Cancel;
            Close();
        };
        FormClosing += OnFormClosing;
        Shown += async (_, _) => await LoadAsync();

        UpdateControls();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        // Đang lưu thì giữ hộp thoại mở để người dùng nhận đúng kết quả (đã ghi hay chưa).
        if (isSaving)
        {
            e.Cancel = true;
            return;
        }
        loadCts?.Cancel(); // dừng việc tải dở khi đóng
    }

    // ---------------------------------------------------------------- tải dữ liệu

    /// <summary>
    /// Tải danh sách người quản lý (và nhà kính được chọn ở chế độ sửa) qua Service.
    /// await tiếp tục trên luồng UI (SynchronizationContext của WinForms) nên được phép chạm control.
    /// </summary>
    private async Task LoadAsync()
    {
        if (isBusy) return;
        isBusy = true;
        canEdit = false;
        loadFailed = false;
        ClearFieldErrors();
        SetStatus("Đang tải dữ liệu...", isError: false);
        UpdateControls();

        using var cts = new CancellationTokenSource();
        loadCts = cts;
        try
        {
            Task<Result<IReadOnlyList<ManagerOption>>> managersTask = isScopedAdmin
                ? Task.FromResult(Result<IReadOnlyList<ManagerOption>>.Success(Array.Empty<ManagerOption>()))
                : service.GetManagerOptionsAsync(cts.Token);
            Task<Result<GardenDto>>? gardenTask = greenhouseId is int id
                ? service.GetGardenAsync(id, cts.Token)
                : null;

            Result<IReadOnlyList<ManagerOption>> managers = await managersTask;
            Result<GardenDto>? garden = gardenTask is null ? null : await gardenTask;
            if (IsDisposed || cts.IsCancellationRequested) return;

            if (managers.IsFailure)
            {
                loadFailed = true;
                HandleFailure(managers, loading: true);
                return;
            }
            if (garden is not null && (garden.IsFailure || garden.Data is null))
            {
                loadFailed = true;
                HandleFailure(garden, loading: true);
                return;
            }

            GardenDto? current = garden?.Data;
            var actor = AppSession.CurrentUser;
            if (isScopedAdmin && actor is { VaiTro: RoleEnum.Admin, NhaKinhID: not null })
            {
                var ownManager = new ManagerOption
                {
                    NguoiDungID = actor.NguoiDungID,
                    HoTen = actor.HoTen,
                    VaiTro = actor.VaiTro,
                    TrangThai = actor.TrangThai
                };
                GardenDto? ownGarden = current is null
                    ? null
                    : current with { AdminID = actor.NguoiDungID, TenNguoiQuanLy = actor.HoTen };
                PopulateManagers(new[] { ownManager }, ownGarden);
            }
            else
            {
                PopulateManagers(managers.Data ?? Array.Empty<ManagerOption>(), current);
            }
            if (current is not null)
            {
                txtName.Text = current.TenNhaKinh;
                txtLocation.Text = current.ViTri ?? string.Empty;
                lblNameError.Text = string.Empty;
                lblLocationError.Text = string.Empty;
            }
            canEdit = true;
            SetStatus(string.Empty, isError: false);
        }
        catch (OperationCanceledException)
        {
            // Hộp thoại đang đóng.
        }
        catch (Exception)
        {
            loadFailed = true;
            if (!IsDisposed) SetStatus("Không thể tải dữ liệu. Vui lòng thử lại.", isError: true);
        }
        finally
        {
            loadCts = null;
            isBusy = false;
            if (!IsDisposed)
            {
                UpdateControls();
                if (canEdit) txtName.Focus();
            }
        }
    }

    private void PopulateManagers(IReadOnlyList<ManagerOption> options, GardenDto? current)
    {
        cboManager.BeginUpdate();
        try
        {
            cboManager.Items.Clear();
            cboManager.Items.Add(new ManagerItem(null, NoManagerText)); // AdminID cho phép NULL
            ManagerItem? selected = null;
            foreach (ManagerOption option in options)
            {
                var item = new ManagerItem(option.NguoiDungID, option.HoTen);
                cboManager.Items.Add(item);
                if (current?.AdminID == option.NguoiDungID) selected = item;
            }

            // Người quản lý hiện tại không còn trong danh sách (ví dụ đã bị khóa): vẫn hiển thị đúng
            // để không âm thầm đổi thành "chưa chọn". Service sẽ báo lỗi nếu lưu giữ nguyên người này.
            if (current?.AdminID is int adminId && selected is null)
            {
                string name = string.IsNullOrWhiteSpace(current.TenNguoiQuanLy)
                    ? "Mã " + adminId
                    : current.TenNguoiQuanLy;
                selected = new ManagerItem(adminId, name + " (không còn khả dụng)");
                cboManager.Items.Add(selected);
            }
            cboManager.SelectedItem = selected ?? cboManager.Items[0];
        }
        finally
        {
            cboManager.EndUpdate();
        }
    }

    // ---------------------------------------------------------------- lưu

    private async Task SaveAsync()
    {
        if (isBusy || !canEdit) return; // chặn gửi trùng (Enter, double click...)

        // Lớp bảo vệ thứ hai; GardenService vẫn đọc lại quyền từ database.
        if (!AuthorizationService.HasPermission(Permission.ManageGreenhouses))
        {
            CloseWithWarning("Bạn không có quyền thực hiện thao tác này.");
            return;
        }

        ClearFieldErrors();
        SetStatus(string.Empty, isError: false);
        if (!TryReadInput(out GardenInput input)) return;

        isBusy = true;
        isSaving = true;
        UpdateControls();
        SetStatus("Đang lưu...", isError: false);

        Result<int>? result = null;
        try
        {
            result = greenhouseId is int id
                ? await service.UpdateGardenAsync(id, input)
                : await service.CreateGardenAsync(input);
        }
        catch (Exception)
        {
            // Service trả Result thay vì ném lỗi; đây chỉ là lưới an toàn để async void không làm sập app.
            if (!IsDisposed) SetStatus("Không thể lưu. Hãy kiểm tra lại dữ liệu rồi thử lại.", isError: true);
        }
        finally
        {
            isSaving = false;
            isBusy = false;
            if (!IsDisposed) UpdateControls();
        }

        if (IsDisposed || result is null) return;
        if (result.IsFailure)
        {
            // Giữ nguyên dữ liệu người dùng đã nhập: không xóa, không nạp lại control.
            HandleFailure(result, loading: false);
            return;
        }

        SavedGardenId = result.Data;
        SuccessMessage = result.Message;
        DialogResult = DialogResult.OK; // tín hiệu cho màn hình danh sách tải lại
        Close();
    }

    private bool TryReadInput(out GardenInput input)
    {
        input = new GardenInput();
        string name = txtName.Text.Trim();
        if (name.Length == 0)
        {
            SetFieldError(lblNameError, "Vui lòng nhập tên nhà kính.");
            txtName.Focus();
            return false;
        }
        if (cboManager.SelectedItem is not ManagerItem manager)
        {
            SetFieldError(lblManagerError, "Vui lòng chọn người quản lý trong danh sách.");
            cboManager.Focus();
            return false;
        }

        string location = txtLocation.Text.Trim();
        // Chưa có metadata độ dài cột nên không tự đặt MaxLength; database/Service kiểm tra khi lưu.
        input = new GardenInput
        {
            TenNhaKinh = name,
            ViTri = location.Length == 0 ? null : location,
            AdminID = manager.Id
        };
        return true;
    }

    // ---------------------------------------------------------------- lỗi / trạng thái

    private void HandleFailure(Result result, bool loading)
    {
        switch (result.ErrorKind)
        {
            case ResultErrorKind.Unauthorized:        // mất quyền hoặc phiên đã đổi
            case ResultErrorKind.AccountLocked:
            case ResultErrorKind.GreenhouseNotAssigned:
            case ResultErrorKind.InvalidRole:
                CloseWithWarning(result.Message);
                return;
        }

        // Service chỉ trả về thông báo (chưa có mã trường), nên gắn lỗi vào đúng ô theo nội dung;
        // thông báo không nhận diện được sẽ hiện ở dòng trạng thái phía dưới.
        if (!loading && result.ErrorKind == ResultErrorKind.Validation)
        {
            string message = result.Message;
            if (message.Contains("quản lý", StringComparison.OrdinalIgnoreCase))
            {
                SetFieldError(lblManagerError, message);
                cboManager.Focus();
                return;
            }
            if (message.Contains("tên nhà kính", StringComparison.OrdinalIgnoreCase))
            {
                SetFieldError(lblNameError, message);
                txtName.Focus();
                return;
            }
        }
        SetStatus(result.Message, isError: true);
    }

    private void CloseWithWarning(string message)
    {
        MessageBox.Show(this, message, Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void UpdateControls()
    {
        bool editable = canEdit && !isBusy;
        txtName.Enabled = editable;
        txtLocation.Enabled = editable;
        cboManager.Enabled = editable && !isScopedAdmin;
        btnSave.Enabled = editable && AuthorizationService.HasPermission(Permission.ManageGreenhouses);
        btnCancel.Enabled = !isSaving;
        btnRetry.Visible = loadFailed;
        btnRetry.Enabled = !isBusy;
        UseWaitCursor = isBusy;
    }

    private void SetStatus(string text, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextSecondary;
        lblStatus.Text = text;
    }

    private static void SetFieldError(Label label, string message) => label.Text = message;

    private void ClearFieldErrors()
    {
        lblNameError.Text = string.Empty;
        lblLocationError.Text = string.Empty;
        lblManagerError.Text = string.Empty;
    }

    // ---------------------------------------------------------------- dựng giao diện

    private static Label CreateErrorLabel() => new()
    {
        Dock = DockStyle.Top,
        Height = 22,
        Font = AppFonts.Small,
        ForeColor = AppColors.Error,
        AutoEllipsis = true,
        TextAlign = ContentAlignment.MiddleLeft
    };

    /// <summary>Nhãn - ô nhập - dòng lỗi ngay bên dưới ô. (Control add sau nằm phía trên với Dock.Top.)</summary>
    private static void AddField(TableLayoutPanel table, int row, string label, Control input, Label error)
    {
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        var group = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        input.Dock = DockStyle.Top;
        group.Controls.Add(error);
        group.Controls.Add(input);
        group.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Top,
            Height = 27,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        });
        table.Controls.Add(group, 0, row);
    }
}