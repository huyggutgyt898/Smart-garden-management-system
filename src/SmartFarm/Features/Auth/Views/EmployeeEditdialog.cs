using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Services;
using SmartFarm.Features.Garden.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.Auth.Views;

/// <summary>
/// Hộp thoại "Thêm nhân viên" / "Cập nhật nhân viên" (WinForms, dựng bằng code như GardenDialog, dùng control App* của project).
/// <list type="bullet">
/// <item>Thêm: <c>new EmployeeEditDialog()</c>. Sửa: <c>new EmployeeEditDialog(employeeId)</c>.</item>
/// <item>Chỉ gọi <see cref="NhanVienService"/>; không gọi Repository và không đụng database khi bấm Hủy.</item>
/// <item>Thêm: luôn tạo tài khoản KTV (không có lựa chọn vai trò), mật khẩu ban đầu + xác nhận, không điền sẵn.</item>
/// <item>Sửa: nạp dữ liệu thật qua Service, chỉ sửa họ tên, email, số điện thoại. Tên đăng nhập, vai trò, trạng thái
/// và nhà kính chỉ hiển thị; khóa/mở và phân công là thao tác riêng ở màn hình Nhân viên. Không có ô mật khẩu.</item>
/// <item>Trả <see cref="DialogResult.OK"/> khi lưu thành công (xem <see cref="SavedEmployeeId"/>,
/// <see cref="SuccessMessage"/>); màn hình danh sách chỉ cần tải lại khi nhận OK.</item>
/// </list>
/// Quyền được kiểm tra ở 3 lớp: constructor, ngay trước khi lưu, và NhanVienService (đọc lại từ database).
/// Lưu thất bại giữ nguyên dữ liệu đã nhập. Mật khẩu bị xóa khỏi control khi hộp thoại đóng.
/// </summary>
public class EmployeeEditDialog : Form
{
	// Cùng giới hạn nghiệp vụ với NhanVienService/AuthService; Service vẫn là nơi quyết định cuối cùng.
	private const int FullNameMaxLength = 100;
	private const int UsernameMinLength = 3;
	private const int UsernameMaxLength = 50;
	private const int EmailMaxLength = 254;
	private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$",
		RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private readonly NhanVienService service;
	private readonly int? employeeId;

	private readonly Label lblTitle = new()
	{
		Dock = DockStyle.Top,
		Height = 44,
		Font = new Font("Segoe UI", 14F, FontStyle.Bold),
		ForeColor = AppColors.TextPrimary,
		TextAlign = ContentAlignment.MiddleLeft
	};

	// Trường nhập được.
	private readonly AppTextBox txtName = new();
	private readonly AppTextBox txtUsername = new();
	private readonly AppTextBox txtEmail = new();
	private readonly AppTextBox txtPhone = new();
	private readonly AppComboBox cboActive = new();
	private readonly AppTextBox txtPassword = new() { UseSystemPasswordChar = true, MaxLength = Constants.PasswordMaxLength };
	private readonly AppTextBox txtConfirm = new() { UseSystemPasswordChar = true, MaxLength = Constants.PasswordMaxLength };

	// Trường chỉ đọc (chế độ sửa, và vai trò ở chế độ thêm).
	private readonly AppTextBox txtUsernameReadOnly = CreateReadOnlyBox();
	private readonly AppTextBox txtRole = CreateReadOnlyBox();
	private readonly AppTextBox txtActiveReadOnly = CreateReadOnlyBox();
	private readonly AppTextBox txtGreenhouse = CreateReadOnlyBox();

	private readonly Label lblNameError = CreateErrorLabel();
	private readonly Label lblUsernameError = CreateErrorLabel();
	private readonly Label lblEmailError = CreateErrorLabel();
	private readonly Label lblPhoneError = CreateErrorLabel();
	private readonly Label lblPasswordError = CreateErrorLabel();
	private readonly Label lblConfirmError = CreateErrorLabel();
	private readonly Label lblStatus = new()
	{
		Dock = DockStyle.Bottom,
		Height = 56,
		Font = AppFonts.Small,
		ForeColor = AppColors.Error,
		TextAlign = ContentAlignment.MiddleLeft
	};
	private readonly AppButton btnSave = new() { Text = "Lưu", Width = 120 };
	private readonly AppButton btnCancel = new() { Text = "Hủy", Kind = ButtonKind.Secondary, Width = 110 };
	private readonly AppButton btnReload = new() { Text = "Tải lại", Kind = ButtonKind.Secondary, Width = 110, Visible = false };

	private CancellationTokenSource? loadCts;
	private EmployeeSnapshot? snapshot;   // dữ liệu đã hiển thị, dùng để Service phát hiện thay đổi đồng thời
	private bool isBusy;                  // đang tải hoặc đang lưu: khóa mọi thao tác gửi trùng
	private bool isSaving;                // đang lưu: không cho đóng để chắc chắn nhận được kết quả
	private bool canEdit;                 // đã có đủ dữ liệu để nhập/lưu
	private bool loadFailed;
	private bool offerReload;             // lưu thất bại ở chế độ sửa: cho phép tải lại dữ liệu mới nhất

	/// <summary>true khi cập nhật nhân viên có sẵn; false khi thêm mới.</summary>
	public bool IsEditMode => employeeId.HasValue;

	/// <summary>NguoiDungID vừa được thêm/cập nhật. Chỉ có giá trị khi DialogResult = OK.</summary>
	public int? SavedEmployeeId { get; private set; }

	/// <summary>Thông báo thành công do Service trả về. Rỗng nếu chưa lưu.</summary>
	public string SuccessMessage { get; private set; } = string.Empty;

	/// <summary>Chế độ "Thêm nhân viên".</summary>
	public EmployeeEditDialog() : this(null, new NhanVienService()) { }

	/// <summary>Chế độ "Cập nhật nhân viên" cho nhân viên có mã <paramref name="employeeId"/>.</summary>
	public EmployeeEditDialog(int employeeId) : this(employeeId, new NhanVienService()) { }

	public EmployeeEditDialog(int? employeeId, NhanVienService service)
	{
		// Lớp bảo vệ thứ nhất: KTV không thể mở hộp thoại này dù gọi từ đường khác.
		FeaturePage.Demand(Permission.ManageMembers);
		if (employeeId is <= 0) throw new ArgumentOutOfRangeException(nameof(employeeId));
		if (employeeId is null) FeaturePage.Demand(Permission.ManageAccounts);
		this.service = service ?? throw new ArgumentNullException(nameof(service));
		this.employeeId = employeeId;

		string title = IsEditMode ? "Cập nhật kỹ thuật viên" : "Thêm kỹ thuật viên";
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
		// Chiều cao mong muốn; bị giới hạn theo màn hình, phần dư cuộn trong vùng nhập liệu.
		int maxHeight = (Screen.PrimaryScreen?.WorkingArea.Height ?? 800) - 80;
		ClientSize = new Size(480, Math.Min(IsEditMode ? 680 : 780, maxHeight));

		// Trạng thái ban đầu chỉ chọn trong danh sách.
		cboActive.DropDownStyle = ComboBoxStyle.DropDownList;
		cboActive.AutoCompleteMode = AutoCompleteMode.None;
		cboActive.Items.AddRange(new object[] { "Hoạt động", "Khóa" });
		cboActive.SelectedIndex = 0;

		txtName.MaxLength = FullNameMaxLength;
		txtUsername.MaxLength = UsernameMaxLength;
		txtEmail.MaxLength = EmailMaxLength;
		txtPhone.MaxLength = 32; // chỉ chặn dán chuỗi quá dài; số chữ số do bước kiểm tra quyết định

		var fields = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			AutoScroll = true,
			ColumnCount = 1,
			BackColor = AppColors.Card,
			Padding = new Padding(3, 2, 8, 2)
		};
		fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		BuildFields(fields);

		FlowLayoutPanel actions = ViewLayout.Actions(btnSave, btnCancel, btnReload);

		// Thứ tự Add quyết định vị trí dock: Fill trước, rồi Top, rồi hai vùng Bottom.
		Controls.Add(fields);
		Controls.Add(lblTitle);
		Controls.Add(lblStatus);
		Controls.Add(actions);

		AcceptButton = btnSave;
		CancelButton = btnCancel;

		txtName.TextChanged += (_, _) => lblNameError.Text = string.Empty;
		txtUsername.TextChanged += (_, _) => lblUsernameError.Text = string.Empty;
		txtEmail.TextChanged += (_, _) => lblEmailError.Text = string.Empty;
		txtPhone.TextChanged += (_, _) => lblPhoneError.Text = string.Empty;
		txtPassword.TextChanged += (_, _) => lblPasswordError.Text = string.Empty;
		txtConfirm.TextChanged += (_, _) => lblConfirmError.Text = string.Empty;

		btnSave.Click += async (_, _) => await SaveAsync();
		btnReload.Click += async (_, _) => await LoadAsync();
		btnCancel.Click += (_, _) =>
		{
			// Hủy: không gọi Service, không ghi database.
			DialogResult = DialogResult.Cancel;
			Close();
		};
		FormClosing += OnFormClosing;
		FormClosed += (_, _) => ClearPasswords();

		if (IsEditMode)
			Shown += async (_, _) => await LoadAsync();
		else
		{
			txtRole.Text = RoleEnum.Technician.ToDisplayName();
			canEdit = true;
			Shown += (_, _) => txtName.Focus();
		}

		UpdateControls();
	}

	private void BuildFields(TableLayoutPanel fields)
	{
		int tab = 0;
		AddField(fields, "Họ và tên *", txtName, lblNameError, tab++);
		if (IsEditMode)
		{
			AddField(fields, "Tên đăng nhập (không thể đổi)", txtUsernameReadOnly, null, -1);
			AddField(fields, "Email *", txtEmail, lblEmailError, tab++);
			AddField(fields, "Số điện thoại", txtPhone, lblPhoneError, tab++);
			AddField(fields, "Vai trò", txtRole, null, -1);
			AddField(fields, "Trạng thái tài khoản", txtActiveReadOnly, null, -1);
			AddField(fields, "Nhà kính", txtGreenhouse, null, -1);
			AddHint(fields, "Khóa/mở tài khoản và phân công nhà kính được thực hiện bằng thao tác riêng " +
				"trong màn hình kỹ thuật viên, không thay đổi khi lưu hồ sơ.");
		}
		else
		{
			AddField(fields, "Tên đăng nhập * (3-50 ký tự, không có khoảng trắng)", txtUsername, lblUsernameError, tab++);
			AddField(fields, "Email *", txtEmail, lblEmailError, tab++);
			AddField(fields, "Số điện thoại (" + Constants.PhoneNumberLength + " chữ số, có thể để trống)", txtPhone, lblPhoneError, tab++);
			AddField(fields, "Vai trò", txtRole, null, -1);
			AddField(fields, "Trạng thái ban đầu", cboActive, null, tab++);
			AddField(fields, "Mật khẩu ban đầu * (" + Constants.PasswordMinLength + "-" + Constants.PasswordMaxLength + " ký tự)",
				txtPassword, lblPasswordError, tab++);
			AddField(fields, "Xác nhận mật khẩu *", txtConfirm, lblConfirmError, tab++);
			AddHint(fields, "Tài khoản mới là KTV và chưa có nhà kính. KTV chỉ đăng nhập được sau khi được phân công nhà kính.");
		}
		btnSave.TabIndex = tab++;
		btnCancel.TabIndex = tab++;
		btnReload.TabIndex = tab;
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

	// ---------------------------------------------------------------- tải dữ liệu (chế độ sửa)

	/// <summary>
	/// Nạp dữ liệu thật của nhân viên qua Service. Dữ liệu trả về không chứa hash mật khẩu.
	/// await tiếp tục trên luồng UI nên được phép chạm control.
	/// </summary>
	private async Task LoadAsync()
	{
		if (isBusy || employeeId is not int id) return;
		isBusy = true;
		canEdit = false;
		loadFailed = false;
		offerReload = false;
		ClearFieldErrors();
		SetStatus("Đang tải dữ liệu...", isError: false);
		UpdateControls();

		using var cts = new CancellationTokenSource();
		loadCts = cts;
		try
		{
			Result<EmployeeDetail> result = await service.GetEmployeeDetailAsync(id, cts.Token);
			if (IsDisposed || cts.IsCancellationRequested) return;

			if (result.IsFailure || result.Data is null)
			{
				loadFailed = true;
				HandleFailure(result, loading: true);
				return;
			}

			Populate(result.Data);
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
			if (!IsDisposed) SetStatus("Không thể tải dữ liệu  Vui lòng thử lại.", isError: true);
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

	private void Populate(EmployeeDetail detail)
	{
		// Snapshot đúng với dữ liệu đang hiển thị; Service/Repository so khớp lại dưới khóa khi lưu.
		snapshot = new EmployeeSnapshot
		{
			TaiKhoan = new UserAssignmentInfo
			{
				NguoiDungID = detail.NguoiDungID,
				VaiTro = detail.VaiTro,
				TrangThai = detail.TrangThai,
				NhaKinhID = detail.PhanCongNhaKinh?.NhaKinhID
			},
			HoTen = detail.HoTen,
			TenDangNhap = detail.TenDangNhap,
			Email = detail.Email,
			SoDienThoai = detail.SoDienThoai
		};

		txtName.Text = detail.HoTen;
		txtUsernameReadOnly.Text = detail.TenDangNhap;
		txtEmail.Text = detail.Email;
		txtPhone.Text = detail.SoDienThoai ?? string.Empty;
		txtRole.Text = detail.VaiTro.ToDisplayName();
		txtActiveReadOnly.Text = detail.TrangThai ? "Đang hoạt động" : "Đã bị khóa";
		txtGreenhouse.Text = DescribeGreenhouse(detail);
		ClearFieldErrors();
	}

	private static string DescribeGreenhouse(EmployeeDetail detail)
	{
		if (detail.VaiTro == RoleEnum.Admin)
		{
			if (detail.NhaKinhID is not int greenhouseId) return "Tất cả nhà kính";
			return string.IsNullOrWhiteSpace(detail.TenNhaKinh)
				? "Nhà kính #" + greenhouseId
				: detail.TenNhaKinh;
		}
		if (detail.PhanCongNhaKinh is null) return "Chưa được phân công";
		return string.IsNullOrWhiteSpace(detail.PhanCongNhaKinh.TenNhaKinh)
			? "Mã nhà kính " + detail.PhanCongNhaKinh.NhaKinhID
			: detail.PhanCongNhaKinh.TenNhaKinh;
	}

	// ---------------------------------------------------------------- lưu

	private async Task SaveAsync()
	{
		if (isBusy || !canEdit) return; // chặn gửi trùng (Enter, double click...)

		// Lớp bảo vệ thứ hai; NhanVienService vẫn đọc lại quyền từ database.
		if (!HasRequiredPermission())
		{
			CloseWithWarning("Bạn không có quyền thực hiện thao tác này.");
			return;
		}

		ClearFieldErrors();
		SetStatus(string.Empty, isError: false);
		if (!TryValidate()) return;

		EmployeeCreateRequest? createRequest = null;
		EmployeeUpdateRequest? updateRequest = null;
		string? phone = NormalizeOptional(txtPhone.Text);
		if (employeeId.HasValue)
		{
			if (snapshot is null)
			{
				SetStatus("Chưa có dữ liệu nhân viên để cập nhật. Hãy bấm Tải lại.", isError: true);
				return;
			}
			updateRequest = new EmployeeUpdateRequest
			{
				HoTen = txtName.Text.Trim(),
				Email = txtEmail.Text.Trim(),
				SoDienThoai = phone
			};
		}
		else
		{
			createRequest = new EmployeeCreateRequest
			{
				HoTen = txtName.Text.Trim(),
				TenDangNhap = txtUsername.Text.Trim(),
				Email = txtEmail.Text.Trim(),
				SoDienThoai = phone,
				TrangThai = cboActive.SelectedIndex == 0,
				MatKhauBanDau = txtPassword.Text,    // không Trim mật khẩu
				XacNhanMatKhau = txtConfirm.Text
			};
		}

		isBusy = true;
		isSaving = true;
		UpdateControls();
		SetStatus("Đang lưu...", isError: false);

		Result<int>? result = null;
		try
		{
			// Không truyền CancellationToken: đã gửi lệnh ghi thì phải chờ kết quả thật (đóng hộp thoại bị chặn khi đang lưu).
			result = createRequest is not null
				? await service.CreateEmployeeAsync(createRequest)
				: await service.UpdateEmployeeAsync(employeeId!.Value, updateRequest, snapshot);
		}
		catch (Exception)
		{
			// Service trả Result thay vì ném lỗi; đây chỉ là lưới an toàn để async void không làm sập app.
			if (!IsDisposed) SetStatus("Không thể lưu. Hãy kiểm tra lại dữ liệu rồi thử lại.", isError: true);
		}
		finally
		{
			createRequest = null;
			isSaving = false;
			isBusy = false;
			if (!IsDisposed) UpdateControls();
		}

		if (IsDisposed || result is null) return;
		if (result.IsFailure)
		{
			// Giữ nguyên dữ liệu người dùng đã nhập: không xóa, không nạp lại control.
			if (IsEditMode) offerReload = true;
			HandleFailure(result, loading: false);
			if (!IsDisposed) UpdateControls();
			return;
		}

		ClearPasswords();                  // xóa mật khẩu khỏi control ngay khi lưu thành công
		SavedEmployeeId = result.Data;
		SuccessMessage = result.Message;
		DialogResult = DialogResult.OK;    // tín hiệu cho màn hình danh sách tải lại
		Close();
	}

	private bool HasRequiredPermission() =>
		AuthorizationService.HasPermission(Permission.ManageMembers)
		&& (IsEditMode || AuthorizationService.HasPermission(Permission.ManageAccounts));

	/// <summary>Kiểm tra sớm để báo lỗi đúng ô; NhanVienService vẫn kiểm tra lại toàn bộ.</summary>
	private bool TryValidate()
	{
		string name = txtName.Text.Trim();
		if (name.Length == 0) return Fail(lblNameError, txtName, "Vui lòng nhập họ và tên.");
		if (name.Length > FullNameMaxLength)
			return Fail(lblNameError, txtName, "Họ và tên không được dài quá " + FullNameMaxLength + " ký tự.");

		if (!IsEditMode)
		{
			string username = txtUsername.Text.Trim();
			if (username.Length == 0) return Fail(lblUsernameError, txtUsername, "Vui lòng nhập tên đăng nhập.");
			if (username.Length < UsernameMinLength || username.Length > UsernameMaxLength || username.Any(char.IsWhiteSpace))
				return Fail(lblUsernameError, txtUsername,
					"Tên đăng nhập phải từ " + UsernameMinLength + " đến " + UsernameMaxLength + " ký tự và không chứa khoảng trắng.");
		}

		string email = txtEmail.Text.Trim();
		if (email.Length == 0) return Fail(lblEmailError, txtEmail, "Vui lòng nhập email.");
		if (email.Length > EmailMaxLength || !EmailRegex.IsMatch(email))
			return Fail(lblEmailError, txtEmail, "Email không đúng định dạng.");

		string? phone = NormalizeOptional(txtPhone.Text);
		if (phone is not null && (phone.Length != Constants.PhoneNumberLength || !phone.All(char.IsAsciiDigit)))
			return Fail(lblPhoneError, txtPhone, "Số điện thoại phải gồm đúng " + Constants.PhoneNumberLength + " chữ số.");

		if (IsEditMode) return true;

		string password = txtPassword.Text;
		if (password.Length == 0) return Fail(lblPasswordError, txtPassword, "Vui lòng nhập mật khẩu ban đầu.");
		if (password.Length < Constants.PasswordMinLength)
			return Fail(lblPasswordError, txtPassword, "Mật khẩu phải có ít nhất " + Constants.PasswordMinLength + " ký tự.");
		if (password.Length > Constants.PasswordMaxLength)
			return Fail(lblPasswordError, txtPassword, "Mật khẩu không được dài quá " + Constants.PasswordMaxLength + " ký tự.");
		if (txtConfirm.Text.Length == 0) return Fail(lblConfirmError, txtConfirm, "Vui lòng nhập lại mật khẩu.");
		if (!string.Equals(password, txtConfirm.Text, StringComparison.Ordinal))
			return Fail(lblConfirmError, txtConfirm, "Mật khẩu xác nhận không khớp.");
		return true;
	}

	private static bool Fail(Label error, Control input, string message)
	{
		error.Text = message;
		input.Focus();
		return false;
	}

	private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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
		// Chỉ dùng thông báo đã được Service làm an toàn; không hiển thị chi tiết kỹ thuật.
		if (!loading && result.ErrorKind == ResultErrorKind.Validation)
		{
			string message = result.Message;
			if (Has(message, "họ và tên")) { ShowFieldError(lblNameError, txtName, message); return; }
			if (Has(message, "tên đăng nhập")) { ShowFieldError(lblUsernameError, txtUsername, message); return; }
			if (Has(message, "email")) { ShowFieldError(lblEmailError, txtEmail, message); return; }
			if (Has(message, "số điện thoại")) { ShowFieldError(lblPhoneError, txtPhone, message); return; }
			if (Has(message, "xác nhận")) { ShowFieldError(lblConfirmError, txtConfirm, message); return; }
			if (Has(message, "mật khẩu")) { ShowFieldError(lblPasswordError, txtPassword, message); return; }
		}
		SetStatus(result.Message, isError: true);
	}

	private static bool Has(string message, string fragment) =>
		message.Contains(fragment, StringComparison.OrdinalIgnoreCase);

	/// <summary>Nếu ô không có trong chế độ hiện tại (không gắn vào form) thì đưa lỗi xuống dòng trạng thái.</summary>
	private void ShowFieldError(Label error, Control input, string message)
	{
		if (error.Parent is null)
		{
			SetStatus(message, isError: true);
			return;
		}
		error.Text = message;
		input.Focus();
	}

	private void CloseWithWarning(string message)
	{
		ClearPasswords();
		MessageBox.Show(this, message, Constants.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		DialogResult = DialogResult.Cancel;
		Close();
	}

	private void UpdateControls()
	{
		bool editable = canEdit && !isBusy;
		txtName.Enabled = editable;
		txtEmail.Enabled = editable;
		txtPhone.Enabled = editable;
		txtUsername.Enabled = editable;
		cboActive.Enabled = editable;
		txtPassword.Enabled = editable;
		txtConfirm.Enabled = editable;
		btnSave.Enabled = editable && HasRequiredPermission();
		btnCancel.Enabled = !isSaving;
		btnReload.Visible = IsEditMode && (loadFailed || offerReload);
		btnReload.Enabled = !isBusy;
		UseWaitCursor = isBusy;
	}

	private void SetStatus(string text, bool isError)
	{
		lblStatus.ForeColor = isError ? AppColors.Error : AppColors.TextSecondary;
		lblStatus.Text = text;
	}

	private void ClearFieldErrors()
	{
		lblNameError.Text = string.Empty;
		lblUsernameError.Text = string.Empty;
		lblEmailError.Text = string.Empty;
		lblPhoneError.Text = string.Empty;
		lblPasswordError.Text = string.Empty;
		lblConfirmError.Text = string.Empty;
	}

	/// <summary>Xóa mật khẩu khỏi control (mật khẩu không được giữ lại sau khi đóng hoặc lưu xong).</summary>
	private void ClearPasswords()
	{
		txtPassword.Clear();
		txtConfirm.Clear();
	}

	// ---------------------------------------------------------------- dựng giao diện

	private static AppTextBox CreateReadOnlyBox()
	{
		var box = new AppTextBox { ReadOnly = true, TabStop = false, BackColor = AppColors.Background, ForeColor = AppColors.TextSecondary };
		// AppTextBox đổi màu nền khi Enter/Leave; ô chỉ đọc giữ nguyên màu nền để phân biệt với ô nhập.
		box.Enter += (_, _) => box.BackColor = AppColors.Background;
		box.Leave += (_, _) => box.BackColor = AppColors.Background;
		return box;
	}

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
	private static void AddField(TableLayoutPanel table, string label, Control input, Label? error, int tabIndex)
	{
		table.RowStyles.Add(new RowStyle(SizeType.Absolute, error is null ? 68 : 90));
		var group = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
		input.Dock = DockStyle.Top;
		if (tabIndex >= 0) input.TabIndex = tabIndex;
		if (error is not null) group.Controls.Add(error);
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
		table.Controls.Add(group, 0, table.RowStyles.Count - 1);
		table.RowCount = table.RowStyles.Count;
	}

	private static void AddHint(TableLayoutPanel table, string text)
	{
		table.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
		table.Controls.Add(new Label
		{
			Text = text,
			Dock = DockStyle.Fill,
			Font = AppFonts.Small,
			ForeColor = AppColors.TextMuted,
			TextAlign = ContentAlignment.TopLeft
		}, 0, table.RowStyles.Count - 1);
		table.RowCount = table.RowStyles.Count;
	}
}