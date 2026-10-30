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
/// Hộp thoại "Phân kỹ thuật viên" cho một nhà kính (tên lớp giữ theo file đã chốt).
/// - Danh sách chỉ gồm kỹ thuật viên đang hoạt động và chưa thuộc nhà kính này.
/// - KTV đang ở nhà kính khác: hiện xác nhận "chuyển từ A sang B"; chỉ khi đồng ý mới gọi TransferTechnicianAsync.
/// - Chỉ gọi <see cref="GardenService"/>; Hủy không ghi database; thành công trả <see cref="DialogResult.OK"/>.
/// </summary>
public class PlotAssignDialog : Form
{
    private readonly GardenService service;
    private readonly int greenhouseId;
    private readonly string greenhouseName;

    private readonly DataPane pane = new(new[] { "Họ và tên", "Nhà kính hiện tại" }) { Dock = DockStyle.Fill };
    private readonly Label lblStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 42,
        Font = AppFonts.Small,
        ForeColor = AppColors.Error,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly AppButton btnAssign = new() { Text = "Phân công", Width = 130, Enabled = false };
    private readonly AppButton btnCancel = new() { Text = "Hủy", Kind = ButtonKind.Secondary, Width = 110 };
    private readonly AppButton btnReload = new() { Text = "Tải lại", Kind = ButtonKind.Secondary, Width = 110 };

    private CancellationTokenSource? cts;
    private bool isBusy;     // đang tải hoặc đang ghi
    private bool isWriting;  // đang ghi: không cho đóng để nhận đúng kết quả
    private bool loaded;

    /// <summary>Thông báo thành công do Service trả về (khi DialogResult = OK).</summary>
    public string ResultMessage { get; private set; } = string.Empty;

    public PlotAssignDialog(int greenhouseId, string greenhouseName)
        : this(greenhouseId, greenhouseName, new GardenService()) { }

    public PlotAssignDialog(int greenhouseId, string greenhouseName, GardenService service)
    {
        FeaturePage.Demand(Permission.ManageGreenhouses);
        if (greenhouseId <= 0) throw new ArgumentOutOfRangeException(nameof(greenhouseId));
        this.greenhouseId = greenhouseId;
        this.greenhouseName = string.IsNullOrWhiteSpace(greenhouseName) ? "#" + greenhouseId : greenhouseName;
        this.service = service ?? throw new ArgumentNullException(nameof(service));

        Text = "Phân kỹ thuật viên";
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
        ClientSize = new Size(560, 520);

        var title = new Label
        {
            Text = "Phân kỹ thuật viên",
            Dock = DockStyle.Top,
            Height = 40,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var subtitle = new Label
        {
            Text = "Nhà kính: " + this.greenhouseName,
            Dock = DockStyle.Top,
            Height = 32,
            Font = AppFonts.Body,
            ForeColor = AppColors.TextSecondary,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        FlowLayoutPanel actions = ViewLayout.Actions(btnAssign, btnCancel, btnReload);

        Controls.Add(pane);       // Fill trước
        Controls.Add(subtitle);   // Top
        Controls.Add(title);      // Top (nằm trên cùng)
        Controls.Add(lblStatus);  // Bottom
        Controls.Add(actions);    // Bottom (sát đáy)
        AcceptButton = btnAssign;
        CancelButton = btnCancel;

        pane.Grid.SelectionChanged += OnSelectionChanged;
        pane.RetryClicked += OnRetryClicked;
        btnAssign.Click += OnAssignClick;
        btnReload.Click += OnReloadClick;
        btnCancel.Click += OnCancelClick;
        FormClosing += OnFormClosing;
        Shown += OnShown;
        UpdateControls();
    }

    // ---------------------------------------------------------------- tải danh sách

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
        pane.ShowLoading("Đang tải danh sách kỹ thuật viên...");
        UpdateControls();

        using var loadCts = new CancellationTokenSource();
        cts = loadCts;
        try
        {
            Result<IReadOnlyList<TechnicianOption>> result =
                await service.GetAssignableTechniciansAsync(loadCts.Token);
            if (IsDisposed || loadCts.IsCancellationRequested) return;
            if (result.IsFailure)
            {
                if (IsFatal(result)) { CloseWithWarning(result.Message); return; }
                pane.ShowError(result.Message);
                return;
            }

            // Chỉ KTV hợp lệ: đúng vai trò, đang hoạt động, chưa thuộc nhà kính này.
            var rows = new List<DataRowItem>();
            foreach (TechnicianOption option in result.Data ?? Array.Empty<TechnicianOption>())
            {
                if (option.VaiTro != RoleEnum.Technician || !option.TrangThai) continue;
                if (option.NhaKinhID == greenhouseId) continue;
                string current = option.NhaKinhID is null
                    ? "Chưa phân công"
                    : (string.IsNullOrWhiteSpace(option.TenNhaKinh) ? "Nhà kính #" + option.NhaKinhID : option.TenNhaKinh!);
                rows.Add(new DataRowItem(new[] { option.HoTen, current }, option));
            }
            pane.SetRows(rows, "Không có kỹ thuật viên nào có thể phân công vào nhà kính này.");
            pane.ClearSelection();
            loaded = true;
        }
        catch (OperationCanceledException)
        {
            // Hộp thoại đang đóng.
        }
        catch (Exception)
        {
            if (!IsDisposed) pane.ShowError("Không thể tải danh sách kỹ thuật viên. Vui lòng thử lại.");
        }
        finally
        {
            if (ReferenceEquals(cts, loadCts)) cts = null;
            isBusy = false;
            if (!IsDisposed) UpdateControls();
        }
    }

    // ---------------------------------------------------------------- phân công

    private async void OnAssignClick(object? sender, EventArgs e) => await AssignAsync();

    private async Task AssignAsync()
    {
        if (isBusy || !loaded) return; // chặn gửi trùng
        if (!AuthorizationService.HasPermission(Permission.ManageGreenhouses))
        {
            CloseWithWarning("Bạn không có quyền thực hiện thao tác này.");
            return;
        }
        if (pane.SelectedTag is not TechnicianOption technician)
        {
            SetStatus("Vui lòng chọn một kỹ thuật viên trong danh sách.", true);
            return;
        }

        SetStatus(string.Empty, false);
        isBusy = true;
        isWriting = true;
        UpdateControls();
        SetStatus("Đang phân công...", false);
        try
        {
            // Bước 1: yêu cầu gán. Service không tự chuyển; nếu KTV thuộc nhà kính khác sẽ chỉ đề nghị xác nhận.
            Result<AssignmentOutcome> result = await service.AssignTechnicianAsync(
                greenhouseId, technician.NguoiDungID, technician.NhaKinhID);
            if (IsDisposed) return;
            if (result.IsFailure) { HandleFailure(result); return; }

            if (result.Data?.Kind == AssignmentOutcomeKind.RequiresConfirmation)
            {
                if (technician.NhaKinhID is not int fromId)
                {
                    // Dữ liệu đã đổi sau khi tải danh sách: không đoán nhà kính nguồn.
                    SetStatus("Phân công của kỹ thuật viên đã thay đổi. Hãy tải lại danh sách rồi thử lại.", true);
                    return;
                }
                string fromName = string.IsNullOrWhiteSpace(technician.TenNhaKinh)
                    ? "Nhà kính #" + fromId : technician.TenNhaKinh!;
                DialogResult confirm = MessageBox.Show(this,
                    "Kỹ thuật viên \"" + technician.HoTen + "\" đang thuộc nhà kính \"" + fromName + "\".\n\n"
                    + "Chuyển từ \"" + fromName + "\" sang \"" + greenhouseName + "\"?\n\n"
                    + "Công việc đang dở của kỹ thuật viên ở nhà kính cũ sẽ được kiểm tra khi chuyển; "
                    + "nếu còn việc chưa kết thúc, việc chuyển sẽ bị từ chối.",
                    Constants.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes)
                {
                    SetStatus("Đã hủy chuyển. Phân công chưa thay đổi.", false);
                    return;
                }

                // Bước 2: lệnh chuyển rõ ràng, giữ nguyên nhà kính nguồn đã hiển thị.
                result = await service.TransferTechnicianAsync(technician.NguoiDungID, fromId, greenhouseId);
                if (IsDisposed) return;
                if (result.IsFailure) { HandleFailure(result); return; }
            }

            ResultMessage = result.Message;
            isWriting = false; // cho phép đóng trước khi trả kết quả
            DialogResult = DialogResult.OK; // tín hiệu để màn hình Nhà kính tải lại danh sách liên quan
        }
        catch (Exception)
        {
            // Service trả Result thay vì ném lỗi; đây chỉ là lưới an toàn cho async void.
            if (!IsDisposed)
                SetStatus("Không thể phân công. Hãy tải lại danh sách để kiểm tra kết quả.", true);
        }
        finally
        {
            isWriting = false;
            isBusy = false;
            if (!IsDisposed) UpdateControls();
        }
    }

    private void HandleFailure(Result result)
    {
        if (IsFatal(result))
        {
            isWriting = false; // mất quyền/phiên: đóng hộp thoại
            CloseWithWarning(result.Message);
            return;
        }
        SetStatus(result.Message, true); // giữ nguyên lựa chọn; người dùng có thể "Tải lại"
    }

    private static bool IsFatal(Result result) => result.ErrorKind is ResultErrorKind.Unauthorized
        or ResultErrorKind.AccountLocked or ResultErrorKind.GreenhouseNotAssigned or ResultErrorKind.InvalidRole;

    private void CloseWithWarning(string message)
    {
        MessageBox.Show(this, message, Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        DialogResult = DialogResult.Cancel;
        Close();
    }

    // ---------------------------------------------------------------- trạng thái / đóng

    private void OnSelectionChanged(object? sender, EventArgs e) => UpdateControls();

    private void OnCancelClick(object? sender, EventArgs e)
    {
        // Hủy: không gọi Service, không ghi database.
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (isWriting) { e.Cancel = true; return; } // đang ghi: chờ có kết quả
        cts?.Cancel();                              // dừng việc tải dở
    }

    private void UpdateControls()
    {
        bool hasSelection = pane.SelectedTag is TechnicianOption;
        btnAssign.Enabled = loaded && !isBusy && hasSelection
            && AuthorizationService.HasPermission(Permission.ManageGreenhouses);
        btnReload.Enabled = !isBusy;
        btnCancel.Enabled = !isWriting;
        pane.Grid.Enabled = !isWriting;
        UseWaitCursor = isBusy;
    }

    private void SetStatus(string text, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextSecondary;
        lblStatus.Text = text;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            cts?.Cancel();
            pane.Grid.SelectionChanged -= OnSelectionChanged;
            pane.RetryClicked -= OnRetryClicked;
            btnAssign.Click -= OnAssignClick;
            btnReload.Click -= OnReloadClick;
            btnCancel.Click -= OnCancelClick;
            FormClosing -= OnFormClosing;
            Shown -= OnShown;
        }
        base.Dispose(disposing);
    }
}