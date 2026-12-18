using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Services;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Views;

/// <summary>
/// Hộp thoại "Chi tiết nhân viên" (chỉ đọc): hồ sơ, vai trò, trạng thái và nhà kính (KTV được giao, Admin quản lý).
/// Dữ liệu lấy qua <see cref="NhanVienService"/> và không chứa hash mật khẩu.
/// Không hiển thị thống kê công việc/nhật ký vì hợp đồng dữ liệu hiện chưa cung cấp.
/// </summary>
public class EmployeeDetailDialog : Form
{
    private readonly NhanVienService service;
    private readonly int employeeId;

    private readonly Label lblStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 42,
        Font = AppFonts.Small,
        ForeColor = AppColors.TextSecondary,
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly Label lblId = CreateValueLabel();
    private readonly Label lblName = CreateValueLabel();
    private readonly Label lblUsername = CreateValueLabel();
    private readonly Label lblEmail = CreateValueLabel();
    private readonly Label lblPhone = CreateValueLabel();
    private readonly Label lblRole = CreateValueLabel();
    private readonly Label lblActive = CreateValueLabel();
    private readonly Label lblGreenhouseCaption = CreateCaptionLabel("Nhà kính");
    private readonly Label lblGreenhouse = CreateValueLabel();
    private readonly AppButton btnClose = new() { Text = "Đóng", Kind = ButtonKind.Secondary, Width = 110 };
    private readonly AppButton btnReload = new() { Text = "Tải lại", Kind = ButtonKind.Secondary, Width = 110, Visible = false };

    private CancellationTokenSource? loadCts;
    private bool isLoading;

    public EmployeeDetailDialog(int employeeId) : this(employeeId, new NhanVienService()) { }

    public EmployeeDetailDialog(int employeeId, NhanVienService service)
    {
        // Lớp bảo vệ thứ nhất; NhanVienService vẫn đọc lại quyền từ database khi tải.
        FeaturePage.Demand(Permission.ManageMembers);
        if (employeeId <= 0) throw new ArgumentOutOfRangeException(nameof(employeeId));
        this.employeeId = employeeId;
        this.service = service ?? throw new ArgumentNullException(nameof(service));

        Text = "Chi tiết nhân viên";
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
        ClientSize = new Size(500, Math.Min(560, maxHeight));

        var title = new Label
        {
            Text = "Chi tiết nhân viên",
            Dock = DockStyle.Top,
            Height = 44,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            ColumnCount = 2,
            BackColor = AppColors.Card,
            Padding = new Padding(3, 2, 8, 2)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(table, CreateCaptionLabel("Mã nhân viên"), lblId);
        AddRow(table, CreateCaptionLabel("Họ và tên"), lblName);
        AddRow(table, CreateCaptionLabel("Tên đăng nhập"), lblUsername);
        AddRow(table, CreateCaptionLabel("Email"), lblEmail);
        AddRow(table, CreateCaptionLabel("Số điện thoại"), lblPhone);
        AddRow(table, CreateCaptionLabel("Vai trò"), lblRole);
        AddRow(table, CreateCaptionLabel("Trạng thái"), lblActive);
        AddRow(table, lblGreenhouseCaption, lblGreenhouse);

        FlowLayoutPanel actions = ViewLayout.Actions(btnClose, btnReload);
        Controls.Add(table);     // Fill
        Controls.Add(title);     // Top
        Controls.Add(lblStatus); // Bottom
        Controls.Add(actions);   // Bottom (sát đáy)
        CancelButton = btnClose;
        AcceptButton = btnClose;

        btnClose.Click += OnCloseClick;
        btnReload.Click += OnReloadClick;
        FormClosing += OnFormClosing;
        Shown += OnShown;
        ResetValues();
    }

    private async void OnShown(object? sender, EventArgs e) => await LoadAsync();
    private async void OnReloadClick(object? sender, EventArgs e) => await LoadAsync();

    private void OnCloseClick(object? sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        loadCts?.Cancel(); // dừng việc tải dở khi đóng
        btnClose.Click -= OnCloseClick;
        btnReload.Click -= OnReloadClick;
        Shown -= OnShown;
    }

    private async Task LoadAsync()
    {
        if (isLoading) return;
        isLoading = true;
        btnReload.Visible = false;
        SetStatus("Đang tải dữ liệu...", isError: false);

        using var cts = new CancellationTokenSource();
        loadCts = cts;
        try
        {
            Result<EmployeeDetail> result = await service.GetEmployeeDetailAsync(employeeId, cts.Token);
            if (IsDisposed || cts.IsCancellationRequested) return;
            if (result.IsFailure || result.Data is null)
            {
                ResetValues();
                if (IsFatal(result.ErrorKind))
                {
                    MessageBox.Show(this, result.Message, Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return;
                }
                btnReload.Visible = true;
                SetStatus(result.Message, isError: true);
                return;
            }
            Populate(result.Data);
            SetStatus(string.Empty, isError: false);
        }
        catch (OperationCanceledException)
        {
            // Hộp thoại đang đóng.
        }
        catch (Exception)
        {
            if (!IsDisposed)
            {
                ResetValues();
                btnReload.Visible = true;
                SetStatus("Không thể tải dữ liệu nhân viên. Vui lòng thử lại.", isError: true);
            }
        }
        finally
        {
            loadCts = null;
            isLoading = false;
            if (!IsDisposed) btnReload.Enabled = true;
        }
    }

    private static bool IsFatal(ResultErrorKind kind) =>
        kind is ResultErrorKind.Unauthorized or ResultErrorKind.AccountLocked
            or ResultErrorKind.InvalidRole or ResultErrorKind.GreenhouseNotAssigned;

    private void Populate(EmployeeDetail detail)
    {
        lblId.Text = "#" + detail.NguoiDungID;
        lblName.Text = detail.HoTen;
        lblUsername.Text = detail.TenDangNhap;
        lblEmail.Text = detail.Email;
        lblPhone.Text = string.IsNullOrWhiteSpace(detail.SoDienThoai) ? "—" : detail.SoDienThoai!;
        lblRole.Text = detail.VaiTro.ToDisplayName();
        lblActive.Text = detail.TrangThai ? "Đang hoạt động" : "Đã bị khóa";
        lblActive.ForeColor = detail.TrangThai ? AppColors.TextPrimary : AppColors.Error;

        if (detail.VaiTro == RoleEnum.Admin)
        {
            lblGreenhouseCaption.Text = "Nhà kính quản lý";
            lblGreenhouse.Text = detail.NhaKinhQuanLy.Count == 0
                ? "Chưa quản lý nhà kính nào"
                : string.Join(Environment.NewLine, detail.NhaKinhQuanLy.Select(garden =>
                    string.IsNullOrWhiteSpace(garden.ViTri) ? garden.TenNhaKinh : garden.TenNhaKinh + " — " + garden.ViTri));
        }
        else
        {
            lblGreenhouseCaption.Text = "Nhà kính được giao";
            lblGreenhouse.Text = detail.PhanCongNhaKinh is null
                ? "Chưa được phân công"
                : (string.IsNullOrWhiteSpace(detail.PhanCongNhaKinh.TenNhaKinh)
                    ? "Nhà kính #" + detail.PhanCongNhaKinh.NhaKinhID
                    : detail.PhanCongNhaKinh.TenNhaKinh!);
        }
    }

    private void ResetValues()
    {
        foreach (Label label in new[] { lblId, lblName, lblUsername, lblEmail, lblPhone, lblRole, lblActive, lblGreenhouse })
        {
            label.Text = "—";
            label.ForeColor = AppColors.TextPrimary;
        }
        lblGreenhouseCaption.Text = "Nhà kính";
    }

    private void SetStatus(string text, bool isError)
    {
        lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextSecondary;
        lblStatus.Text = text;
    }

    private static Label CreateCaptionLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = AppFonts.Small,
        ForeColor = AppColors.TextMuted,
        Margin = new Padding(0, 8, 8, 8)
    };

    private static Label CreateValueLabel() => new()
    {
        AutoSize = true,
        MaximumSize = new Size(300, 0),
        Font = AppFonts.Body,
        ForeColor = AppColors.TextPrimary,
        Margin = new Padding(0, 6, 0, 8)
    };

    private static void AddRow(TableLayoutPanel table, Label caption, Label value)
    {
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        int row = table.RowStyles.Count - 1;
        table.Controls.Add(caption, 0, row);
        table.Controls.Add(value, 1, row);
        table.RowCount = table.RowStyles.Count;
    }
}