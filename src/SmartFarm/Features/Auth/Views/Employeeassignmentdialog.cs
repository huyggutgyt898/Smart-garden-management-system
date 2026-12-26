using System;
using System.Collections.Generic;
using System.Drawing;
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

/// <summary>
/// Hộp thoại "Phân công / Chuyển nhà kính" cho một kỹ thuật viên đang chọn ở màn hình Nhân viên.
/// Không có nghiệp vụ phân công riêng: chỉ chọn nhà kính rồi gọi
/// <see cref="NhanVienService"/> (bọc <c>GardenService</c> dùng chung với màn hình Nhà kính).
/// <list type="bullet">
/// <item>Chưa có nhà kính: gọi AssignTechnicianAsync.</item>
/// <item>Đang ở nhà kính A, chọn B: hỏi xác nhận nêu rõ nhà kính cũ và mới rồi gọi TransferTechnicianAsync,
/// giữ nguyên A đã hiển thị làm nhà kính nguồn để Service phát hiện xung đột.</item>
/// <item>Hủy không ghi database. Điều kiện cấm (KTV bị khóa, còn công việc dở...) do Service kiểm tra;
/// hộp thoại chỉ hiển thị kết quả. Thành công trả <see cref="DialogResult.OK"/> (xem <see cref="ResultMessage"/>).</item>
/// </list>
/// </summary>
public class EmployeeAssignmentDialog : Form
{
    private readonly NhanVienService service;
    private readonly EmployeeListItem employee;
    private readonly int? currentGreenhouseId;
    private readonly string currentGreenhouseName;
    private readonly IReadOnlyList<GardenDto>? allowedGreenhouses;

    private readonly DataPane pane = new(new[] { "Mã", "Tên nhà kính", "Vị trí", "Người quản lý" }) { Dock = DockStyle.Fill };
    private readonly Label lblStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 56,
        Font = AppFonts.Small,
        ForeColor = AppColors.Error,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly AppButton btnSave = new() { Width = 170, Enabled = false };
    private readonly AppButton btnCancel = new() { Text = "Hủy", Kind = ButtonKind.Secondary, Width = 110 };
    private readonly AppButton btnReload = new() { Text = "Tải lại", Kind = ButtonKind.Secondary, Width = 110 };

    private CancellationTokenSource? loadCts;
    private CancellationTokenSource? saveCts;
    private bool isBusy;     // đang tải hoặc đang ghi
    private bool isWriting;  // đang ghi: không cho đóng để nhận đúng kết quả
    private bool loaded;

    /// <summary>Thông báo thành công do Service trả về (khi DialogResult = OK).</summary>
    public string ResultMessage { get; private set; } = string.Empty;

    public EmployeeAssignmentDialog(EmployeeListItem employee) : this(employee, new NhanVienService()) { }

    public EmployeeAssignmentDialog(EmployeeListItem employee, NhanVienService service)
        : this(employee, service, null) { }

    public EmployeeAssignmentDialog(
        EmployeeListItem employee, NhanVienService service, IReadOnlyList<GardenDto>? allowedGreenhouses)
    {
        // Lớp bảo vệ thứ nhất; Service vẫn đọc lại quyền từ database.
        FeaturePage.Demand(Permission.ManageMembers);
        FeaturePage.Demand(Permission.ManageGreenhouses);
        ArgumentNullException.ThrowIfNull(employee);
        if (employee.VaiTro != RoleEnum.Technician)
            throw new ArgumentException("Chỉ phân công nhà kính cho kỹ thuật viên.", nameof(employee));
        this.employee = employee;
        this.service = service ?? throw new ArgumentNullException(nameof(service));
        this.allowedGreenhouses = allowedGreenhouses is null
            ? null
            : new List<GardenDto>(allowedGreenhouses).AsReadOnly();
        if (this.allowedGreenhouses is { Count: 0 })
            throw new ArgumentException("Danh sách nhà kính được phép không được rỗng.", nameof(allowedGreenhouses));
        currentGreenhouseId = employee.NhaKinhID;
        currentGreenhouseName = currentGreenhouseId.HasValue
            ? (string.IsNullOrWhiteSpace(employee.TenNhaKinh) ? "#" + currentGreenhouseId : employee.TenNhaKinh!)
            : string.Empty;

        string caption = currentGreenhouseId.HasValue ? "Chuyển nhà kính" : "Phân công nhà kính";
        Text = caption;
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
        int maxHeight = (Screen.PrimaryScreen?.WorkingArea.Height ?? 800) - 80;
        ClientSize = new Size(620, Math.Min(540, maxHeight));
        btnSave.Text = currentGreenhouseId.HasValue ? "Chuyển nhà kính" : "Phân công";

        var title = new Label
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 40,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var subtitle = new Label
        {
            Text = "Nhân viên: " + employee.HoTen + "  |  Hiện tại: "
                + (currentGreenhouseId.HasValue ? currentGreenhouseName : "chưa được phân công"),
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        FlowLayoutPanel actions = ViewLayout.Actions(btnSave, btnCancel, btnReload);

        Controls.Add(pane);       // Fill trước
        Controls.Add(subtitle);   // Top
        Controls.Add(title);      // Top (nằm trên cùng)
        Controls.Add(lblStatus);  // Bottom
        Controls.Add(actions);    // Bottom (sát đáy)
        AcceptButton = btnSave;
        CancelButton = btnCancel;

        pane.Grid.SelectionChanged += OnSelectionChanged;
        pane.RetryClicked += OnRetryClicked;
        btnSave.Click += OnSaveClick;
        btnReload.Click += OnReloadClick;
        btnCancel.Click += OnCancelClick;
        FormClosing += OnFormClosing;
        FormClosed += OnFormClosed;
        Shown += OnShown;
        UpdateControls();
    }

    // ---------------------------------------------------------------- tải danh sách nhà kính

    private async void OnShown(object? sender, EventArgs e) => await LoadAsync();
    private async void OnReloadClick(object? sender, EventArgs e) => await LoadAsync();
    private async void OnRetryClicked(object? sender, EventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        if (isBusy) return;
        isBusy = true;
        loaded = false;
        SetStatus(string.Empty, false);
        pane.Clear();
        pane.ShowLoading("Đang tải danh sách nhà kính...");
        UpdateControls();

        using var cts = new CancellationTokenSource();
        loadCts = cts;
        try
        {
            IReadOnlyList<GardenDto> gardens;
            if (allowedGreenhouses is null)
            {
                Result<IReadOnlyList<GardenDto>> result = await service.GetGardensAsync(null, cts.Token);
                if (IsDisposed || cts.IsCancellationRequested) return;
                if (result.IsFailure)
                {
                    if (IsFatal(result.ErrorKind)) { CloseWithWarning(result.Message); return; }
                    pane.ShowError(result.Message);
                    return;
                }

                gardens = result.Data ?? Array.Empty<GardenDto>();
            }
            else
                gardens = allowedGreenhouses;
            var rows = new List<DataRowItem>();
            foreach (GardenDto garden in gardens)
            {
                string name = garden.NhaKinhID == currentGreenhouseId ? garden.TenNhaKinh + " (hiện tại)" : garden.TenNhaKinh;
                rows.Add(new DataRowItem(new[]
                {
                    "#" + garden.NhaKinhID,
                    name,
                    string.IsNullOrWhiteSpace(garden.ViTri) ? "—" : garden.ViTri!,
                    string.IsNullOrWhiteSpace(garden.TenNguoiQuanLy) ? "Chưa chỉ định" : garden.TenNguoiQuanLy!
                }, garden));
            }
            pane.SetRows(rows, "Chưa có nhà kính nào để phân công.");
            pane.ClearSelection();
            loaded = true;
        }
        catch (OperationCanceledException)
        {
            // Hộp thoại đang đóng.
        }
        catch (Exception)
        {
            if (!IsDisposed) pane.ShowError("Không thể tải danh sách nhà kính. Vui lòng thử lại.");
        }
        finally
        {
            loadCts = null;
            isBusy = false;
            if (!IsDisposed) UpdateControls();
        }
    }

    // ---------------------------------------------------------------- phân công / chuyển

    private async void OnSaveClick(object? sender, EventArgs e) => await SaveAsync();

    private async Task SaveAsync()
    {
        if (isBusy || !loaded) return; // chặn gửi trùng (Enter, double click...)
        if (!AuthorizationService.HasPermission(Permission.ManageGreenhouses))
        {
            CloseWithWarning("Bạn không có quyền thực hiện thao tác này.");
            return;
        }
        if (pane.SelectedTag is not GardenDto target)
        {
            SetStatus("Hãy chọn một nhà kính trong danh sách.", true);
            return;
        }
        if (target.NhaKinhID == currentGreenhouseId)
        {
            SetStatus("Nhân viên đang thuộc nhà kính này. Hãy chọn nhà kính khác.", true);
            return;
        }

        if (currentGreenhouseId.HasValue)
        {
            // Chuyển: nêu rõ nhà kính cũ và mới. Hủy xác nhận thì không gọi Service.
            DialogResult confirm = MessageBox.Show(this,
                "Chuyển kỹ thuật viên \"" + employee.HoTen + "\"?\n\n"
                + "Nhà kính cũ: " + currentGreenhouseName + "\n"
                + "Nhà kính mới: " + target.TenNhaKinh,
                Constants.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes) return;
        }

        isBusy = true;
        isWriting = true;
        UpdateControls();
        SetStatus("Đang lưu...", false);
        var cts = new CancellationTokenSource();
        saveCts = cts;
        Result<AssignmentOutcome>? result = null;
        try
        {
            result = allowedGreenhouses is not null
                ? await service.AssignTechnicianToManagedGreenhouseAsync(
                    target.NhaKinhID, employee.NguoiDungID, currentGreenhouseId, cts.Token)
                : currentGreenhouseId is int fromId
                    ? await service.TransferTechnicianAsync(employee.NguoiDungID, fromId, target.NhaKinhID, confirmed: true, cts.Token)
                    : await service.AssignTechnicianAsync(target.NhaKinhID, employee.NguoiDungID, null, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Hộp thoại đang đóng.
        }
        catch (Exception)
        {
            if (!IsDisposed) SetStatus("Không thể lưu. Hãy làm mới danh sách nhân viên để kiểm tra kết quả.", true);
        }
        finally
        {
            if (ReferenceEquals(saveCts, cts)) saveCts = null;
            cts.Dispose();
            isWriting = false;
            isBusy = false;
            if (!IsDisposed) UpdateControls();
        }

        if (IsDisposed || result is null) return;
        if (result.IsFailure)
        {
            if (IsFatal(result.ErrorKind)) { CloseWithWarning(result.Message); return; }
            SetStatus(result.Message, true); // giữ hộp thoại để người dùng chọn lại
            return;
        }

        AssignmentOutcome outcome = result.Data!;
        if (outcome.Kind == AssignmentOutcomeKind.RequiresConfirmation)
        {
            // Chưa ghi gì: nhà kính hiện tại của KTV đã khác dữ liệu đang hiển thị.
            SetStatus("Phân công của nhân viên vừa thay đổi. Hãy đóng hộp thoại, làm mới danh sách rồi thử lại.", true);
            return;
        }
        ResultMessage = !string.IsNullOrWhiteSpace(result.Message) ? result.Message : outcome.Kind switch
        {
            AssignmentOutcomeKind.Assigned => "Đã phân công nhà kính.",
            AssignmentOutcomeKind.Transferred => "Đã chuyển nhà kính.",
            AssignmentOutcomeKind.AlreadyAssigned => "Nhân viên đã thuộc nhà kính này; không có thay đổi.",
            _ => "Đã cập nhật phân công nhà kính."
        };
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        if (!IsDisposed) UpdateControls();
    }

    private void OnCancelClick(object? sender, EventArgs e)
    {
        // Hủy: không gọi Service, không ghi database.
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        // Đang ghi thì giữ hộp thoại mở để người dùng nhận đúng kết quả (đã ghi hay chưa).
        if (isWriting)
        {
            e.Cancel = true;
            return;
        }
        loadCts?.Cancel();
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        pane.Grid.SelectionChanged -= OnSelectionChanged;
        pane.RetryClicked -= OnRetryClicked;
        btnSave.Click -= OnSaveClick;
        btnReload.Click -= OnReloadClick;
        btnCancel.Click -= OnCancelClick;
        FormClosing -= OnFormClosing;
        FormClosed -= OnFormClosed;
        Shown -= OnShown;
    }

    // ---------------------------------------------------------------- trạng thái

    private static bool IsFatal(ResultErrorKind kind) =>
        kind is ResultErrorKind.Unauthorized or ResultErrorKind.AccountLocked
            or ResultErrorKind.InvalidRole or ResultErrorKind.GreenhouseNotAssigned;

    private void CloseWithWarning(string message)
    {
        MessageBox.Show(this, message, Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void UpdateControls()
    {
        bool hasTarget = pane.SelectedTag is GardenDto garden && garden.NhaKinhID != currentGreenhouseId;
        btnSave.Enabled = !isBusy && loaded && hasTarget && AuthorizationService.HasPermission(Permission.ManageGreenhouses);
        btnCancel.Enabled = !isWriting;
        btnReload.Enabled = !isBusy;
        UseWaitCursor = isBusy;
    }

    private void SetStatus(string text, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextSecondary;
        lblStatus.Text = text;
    }
}