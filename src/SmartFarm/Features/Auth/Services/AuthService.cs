using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Data;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Auth.Models;

namespace SmartFarm.Features.Auth.Services;

/// <summary>
/// Business logic đăng nhập, cập nhật hồ sơ và đổi mật khẩu. Không chứa code UI và không viết SQL.
/// LoginAsync thành công sẽ tự thiết lập AppSession; giao diện chỉ việc đọc Result rồi mở màn hình tiếp theo.
/// </summary>
public sealed class AuthService
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;

    public const string InvalidCredentialsMessage = "Tên đăng nhập hoặc mật khẩu không chính xác.";

    // Hash giả để đường "không tìm thấy user" tốn thời gian tương đương đường "sai mật khẩu".
    private static readonly Lazy<string> DummyHash =
        new(() => PasswordHasher.HashPassword("smartfarm-timing-equalizer"), LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly UserRepository users;

    public AuthService() : this(new UserRepository())
    {
    }

    public AuthService(UserRepository users)
    {
        this.users = users ?? throw new ArgumentNullException(nameof(users));
    }

    public async Task<Result<User>> LoginAsync(string? username, string? password, CancellationToken cancellationToken = default)
    {
        username = username?.Trim() ?? string.Empty;
        if (username.Length == 0)
            return Result<User>.Fail(ResultErrorKind.Validation, "Vui lòng nhập tài khoản.");
        if (string.IsNullOrEmpty(password))
            return Result<User>.Fail(ResultErrorKind.Validation, "Vui lòng nhập mật khẩu.");

        try
        {
            User? user = await users.FindByUsernameAsync(username, cancellationToken).ConfigureAwait(false);
            if (user is null)
            {
                await VerifyOffUiThreadAsync(password, DummyHash.Value, cancellationToken).ConfigureAwait(false);
                return InvalidCredentials();
            }

            if (!user.TrangThai)
                return Result<User>.Fail(ResultErrorKind.AccountLocked,
                    "Tài khoản đang bị khóa. Vui lòng liên hệ quản trị viên.");

            bool passwordOk = await VerifyOffUiThreadAsync(password, user.MatKhauHash, cancellationToken).ConfigureAwait(false);
            if (!passwordOk)
                return InvalidCredentials();

            if (PasswordHasher.NeedsRehash(user.MatKhauHash))
            {
                string upgradedHash = await Task.Run(
                    () => PasswordHasher.HashPassword(password), cancellationToken).ConfigureAwait(false);
                bool updated = await users.UpgradePasswordHashAsync(
                    user.NguoiDungID, user.MatKhauHash, upgradedHash, cancellationToken).ConfigureAwait(false);
                if (!updated)
                {
                    User? refreshed = await users.FindByIdAsync(user.NguoiDungID, cancellationToken).ConfigureAwait(false);
                    if (refreshed is null || !refreshed.TrangThai)
                        return InvalidCredentials();

                    bool currentPasswordOk = await VerifyOffUiThreadAsync(
                        password, refreshed.MatKhauHash, cancellationToken).ConfigureAwait(false);
                    if (!currentPasswordOk)
                        return InvalidCredentials();

                    user = refreshed;
                }
            }

            // Repository đã map vai trò; kiểm tra lại để chắc chắn không có vai trò lạ lọt qua.
            if (!Enum.IsDefined(user.VaiTro))
                return InvalidRoleResult();

            if (user.VaiTro == RoleEnum.Technician && user.NhaKinhID is null)
                return Result<User>.Fail(ResultErrorKind.GreenhouseNotAssigned,
                    "Tài khoản chưa được phân công nhà kính. Vui lòng liên hệ quản trị viên.");

            // Bỏ hash khỏi bản trả về, rồi thiết lập phiên đăng nhập (AppSession cũng không giữ hash).
            User safeUser = user.WithoutPasswordHash();
            AppSession.SignIn(safeUser);
            return Result<User>.Ok(safeUser);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidRoleException ex)
        {
            Log("Login", ex);
            return InvalidRoleResult();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedColumn)
        {
            Log("Login", ex);
            return Result<User>.Fail(ResultErrorKind.DatabaseError,
                "Bảng public.nguoi_dung đang thiếu cột " +
                (string.IsNullOrWhiteSpace(ex.ColumnName) ? "cần thiết" : "\"" + ex.ColumnName + "\"") +
                ". Hãy kiểm tra các cột đăng nhập theo ERD.");
        }
        catch (Exception ex) when (IsKnownInfrastructureError(ex))
        {
            Log("Login", ex);
            return MapInfrastructureError<User>(ex);
        }
        catch (Exception ex)
        {
            Log("Login", ex);
            return Result<User>.Fail(ResultErrorKind.Unexpected, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    /// <summary>
    /// Revalidates the signed-in account before protected dashboard access.
    /// </summary>
    public async Task<Result> ValidateCurrentSessionAsync(CancellationToken cancellationToken = default)
    {
        User? session = AppSession.CurrentUser;
        if (session is null)
            return Result.Failure(ResultErrorKind.Unauthorized, "Phiên đã kết thúc. Vui lòng đăng nhập lại.");

        try
        {
            User? current = await users.FindSessionUserByIdAsync(session.NguoiDungID, cancellationToken)
                .ConfigureAwait(false);
            if (!ReferenceEquals(AppSession.CurrentUser, session))
                return Result.Failure(ResultErrorKind.Unauthorized, "Phiên đăng nhập đã thay đổi.");

            Result? failure = current switch
            {
                null => Result.Failure(ResultErrorKind.Unauthorized,
                    "Tài khoản không còn tồn tại. Vui lòng đăng nhập lại."),
                { TrangThai: false } => Result.Failure(ResultErrorKind.AccountLocked,
                    "Tài khoản đã bị khóa. Vui lòng đăng nhập lại."),
                { VaiTro: RoleEnum.Technician, NhaKinhID: null } => Result.Failure(
                    ResultErrorKind.GreenhouseNotAssigned, "Phân công nhà kính đã thay đổi. Vui lòng đăng nhập lại."),
                _ when current.VaiTro != session.VaiTro || current.NhaKinhID != session.NhaKinhID =>
                    Result.Failure(ResultErrorKind.Unauthorized,
                        "Quyền hoặc phân công đã thay đổi. Vui lòng đăng nhập lại."),
                _ => null
            };

            if (failure is null) return Result.Success();
            AppSession.TrySignOut(session);
            return failure;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidRoleException ex)
        {
            AppSession.TrySignOut(session);
            Log("ValidateSession", ex);
            return Result.Failure(ResultErrorKind.InvalidRole, "Vai trò không hợp lệ. Vui lòng đăng nhập lại.");
        }
        catch (Exception ex) when (IsKnownInfrastructureError(ex))
        {
            Log("ValidateSession", ex);
            return MapInfrastructureError(ex);
        }
        catch (Exception ex)
        {
            Log("ValidateSession", ex);
            return Result.Failure(ResultErrorKind.Unexpected, "Không thể kiểm tra phiên. Vui lòng thử lại.");
        }
    }

    /// <summary>
    /// Đổi mật khẩu của CHÍNH người đang đăng nhập (lấy id từ AppSession, không nhận id từ bên ngoài).
    /// </summary>
    public async Task<Result> ChangeOwnPasswordAsync(string? currentPassword, string? newPassword,
        CancellationToken cancellationToken = default)
    {
        User? me = AppSession.CurrentUser;
        if (me is null || !AuthorizationService.HasPermission(me, Permission.ChangeOwnPassword))
            return Result.Failure(ResultErrorKind.Unauthorized, "Bạn cần đăng nhập để thực hiện chức năng này.");

        if (string.IsNullOrEmpty(currentPassword))
            return Result.Failure(ResultErrorKind.Validation, "Vui lòng nhập mật khẩu hiện tại.");
        if (string.IsNullOrEmpty(newPassword))
            return Result.Failure(ResultErrorKind.Validation, "Vui lòng nhập mật khẩu mới.");
        if (newPassword.Length < MinPasswordLength)
            return Result.Failure(ResultErrorKind.Validation,
                "Mật khẩu mới phải có ít nhất " + MinPasswordLength + " ký tự.");
        if (newPassword.Length > MaxPasswordLength)
            return Result.Failure(ResultErrorKind.Validation,
                "Mật khẩu mới không được dài quá " + MaxPasswordLength + " ký tự.");
        if (newPassword == currentPassword)
            return Result.Failure(ResultErrorKind.Validation, "Mật khẩu mới phải khác mật khẩu hiện tại.");

        try
        {
            User? stored = await users.FindByIdAsync(me.NguoiDungID, cancellationToken).ConfigureAwait(false);
            if (stored is null || !stored.TrangThai)
                return Result.Failure(ResultErrorKind.Unauthorized, "Tài khoản không còn hiệu lực. Vui lòng đăng nhập lại.");

            bool currentOk = await VerifyOffUiThreadAsync(currentPassword, stored.MatKhauHash, cancellationToken).ConfigureAwait(false);
            if (!currentOk)
                return Result.Failure(ResultErrorKind.InvalidCredentials, "Mật khẩu hiện tại không chính xác.");

            string newHash = await Task.Run(() => PasswordHasher.HashPassword(newPassword), cancellationToken).ConfigureAwait(false);
            bool updated = await users.UpdatePasswordHashAsync(me.NguoiDungID, newHash, cancellationToken).ConfigureAwait(false);

            return updated
                ? Result.Success()
                : Result.Failure(ResultErrorKind.DatabaseError, "Không thể cập nhật mật khẩu. Vui lòng thử lại.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidRoleException ex)
        {
            Log("ChangePassword", ex);
            return Result.Failure(ResultErrorKind.InvalidRole,
                "Vai trò tài khoản không hợp lệ. Vui lòng liên hệ quản trị viên.");
        }
        catch (Exception ex) when (IsKnownInfrastructureError(ex))
        {
            Log("ChangePassword", ex);
            return MapInfrastructureError(ex);
        }
        catch (Exception ex)
        {
            Log("ChangePassword", ex);
            return Result.Failure(ResultErrorKind.Unexpected, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    /// <summary>Cập nhật hồ sơ của chính người đang đăng nhập; không nhận ID tài khoản từ giao diện.</summary>
    public async Task<Result> UpdateOwnProfileAsync(string? fullName, string? email,
        CancellationToken cancellationToken = default)
    {
        User? me = AppSession.CurrentUser;
        if (me is null || !AuthorizationService.HasPermission(me, Permission.ChangeOwnPassword))
            return Result.Failure(ResultErrorKind.Unauthorized, "Bạn cần đăng nhập để thực hiện chức năng này.");

        fullName = fullName?.Trim() ?? string.Empty;
        email = email?.Trim() ?? string.Empty;

        if (fullName.Length == 0) return Result.Failure("Vui lòng nhập họ và tên.");
        if (fullName.Length > 100) return Result.Failure("Họ và tên không được dài quá 100 ký tự.");
        if (email.Length == 0) return Result.Failure("Vui lòng nhập email.");
        if (email.Length > 254 || !EmailRegex.IsMatch(email))
            return Result.Failure("Email không đúng định dạng.");

        try
        {
            User? updated = await users.UpdateProfileAsync(
                me.NguoiDungID, fullName, email, cancellationToken).ConfigureAwait(false);
            if (updated is null)
                return Result.Failure(ResultErrorKind.Unauthorized,
                    "Tài khoản không còn hoạt động. Vui lòng đăng nhập lại.");

            AppSession.SignIn(updated.WithoutPasswordHash());
            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            Log("UpdateProfile", ex);
            string message = ex.ConstraintName switch
            {
                "ux_nguoi_dung_ten_dang_nhap" => "Tên đăng nhập đã được sử dụng.",
                "ux_nguoi_dung_email" => "Email này đã được đăng ký.",
                _ => "Tên đăng nhập hoặc email đã được sử dụng."
            };
            return Result.Failure(message);
        }
        catch (InvalidRoleException ex)
        {
            Log("UpdateProfile", ex);
            return Result.Failure(ResultErrorKind.InvalidRole,
                "Vai trò tài khoản không hợp lệ. Vui lòng liên hệ quản trị viên.");
        }
        catch (Exception ex) when (IsKnownInfrastructureError(ex))
        {
            Log("UpdateProfile", ex);
            return MapInfrastructureError(ex);
        }
        catch (Exception ex)
        {
            Log("UpdateProfile", ex);
            return Result.Failure(ResultErrorKind.Unexpected,
                "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    // ------------------------------------------------------------------ Đăng ký

    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Đăng ký tài khoản mới. Vai trò luôn là Kỹ thuật viên (không nhận vai trò từ bên ngoài).
    /// Kỹ thuật viên chỉ đăng nhập được sau khi quản trị viên phân công nhà kính.
    /// </summary>
    public async Task<Result> RegisterAsync(string? fullName, string? username, string? email,
        string? password, CancellationToken cancellationToken = default)
    {
        fullName = fullName?.Trim() ?? string.Empty;
        username = username?.Trim() ?? string.Empty;
        email = email?.Trim() ?? string.Empty;

        if (fullName.Length == 0) return Result.Failure("Vui lòng nhập họ và tên.");
        if (fullName.Length > 100) return Result.Failure("Họ và tên không được dài quá 100 ký tự.");
        if (username.Length < 3 || username.Length > 50 || username.Any(char.IsWhiteSpace))
            return Result.Failure("Tên đăng nhập phải từ 3 đến 50 ký tự và không chứa khoảng trắng.");
        if (email.Length == 0) return Result.Failure("Vui lòng nhập email.");
        if (email.Length > 254 || !EmailRegex.IsMatch(email)) return Result.Failure("Email không đúng định dạng.");
        if (string.IsNullOrEmpty(password)) return Result.Failure("Vui lòng nhập mật khẩu.");
        if (password.Length < MinPasswordLength)
            return Result.Failure("Mật khẩu phải có ít nhất " + MinPasswordLength + " ký tự.");
        if (password.Length > MaxPasswordLength)
            return Result.Failure("Mật khẩu không được dài quá " + MaxPasswordLength + " ký tự.");

        const string duplicateMessage = "Tên đăng nhập hoặc email đã được sử dụng.";
        try
        {
            if (await users.UsernameExistsAsync(username, cancellationToken).ConfigureAwait(false))
                return Result.Failure("Tên đăng nhập đã tồn tại. Vui lòng chọn tên khác.");
            if (await users.EmailExistsAsync(email, cancellationToken).ConfigureAwait(false))
                return Result.Failure("Email này đã được đăng ký.");

            string hash = await Task.Run(() => PasswordHasher.HashPassword(password), cancellationToken).ConfigureAwait(false);
            await users.InsertTechnicianAsync(fullName, username, email, hash, cancellationToken).ConfigureAwait(false);

            return Result.Success("Đăng ký thành công. Bạn có thể đăng nhập sau khi quản trị viên " +
                                  "phân công nhà kính cho tài khoản.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (PostgresException ex) when (
            ex.SqlState == PostgresErrorCodes.CheckViolation &&
            ex.ConstraintName == "ck_user_tech_greenhouse")
        {
            Log("Register", ex);
            return Result.Failure(ResultErrorKind.DatabaseError,
                "Supabase đang chặn tài khoản kỹ thuật viên chưa được gán nhà kính. " +
                "Hãy kiểm tra ràng buộc của public.nguoi_dung trong dự án Supabase rồi thử lại.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedTable)
        {
            Log("Register", ex);
            return Result.Failure(ResultErrorKind.DatabaseError,
                "Không tìm thấy bảng public.nguoi_dung. Hãy kiểm tra ứng dụng đang kết nối đúng dự án Supabase " +
                "và tên bảng người dùng theo CSDL là nguoi_dung.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedColumn)
        {
            Log("Register", ex);
            return Result.Failure(ResultErrorKind.DatabaseError,
                "Các cột của public.nguoi_dung chưa khớp CSDL. Cần có: ma_nguoi_dung, ten_dang_nhap, " +
                "mat_khau_hash, ma_nha_kinh, ho_va_ten, email, vai_tro, trang_thai.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            Log("Register", ex);
            return Result.Failure(duplicateMessage);
        }
        catch (PostgresException ex)
        {
            Log("Register", ex);
            Debug.WriteLine("[AuthService.Register] SqlState=" + ex.SqlState + " Column=" + ex.ColumnName +
                            " Constraint=" + ex.ConstraintName + " Detail=" + ex.Detail);
#if DEBUG
            // Chỉ khi chạy Debug: hiện nguyên nhân thật từ PostgreSQL để dễ sửa schema. Bản Release vẫn dùng thông báo chung.
            return Result.Failure(ResultErrorKind.DatabaseError,
                "Lỗi CSDL [" + ex.SqlState + "]: " + ex.MessageText +
                (string.IsNullOrEmpty(ex.ColumnName) ? "" : " (cột " + ex.ColumnName + ")") +
                (string.IsNullOrEmpty(ex.ConstraintName) ? "" : " (ràng buộc " + ex.ConstraintName + ")"));
#else
            return MapInfrastructureError(ex);
#endif
        }
        catch (Exception ex) when (IsKnownInfrastructureError(ex))
        {
            Log("Register", ex);
            return MapInfrastructureError(ex);
        }
        catch (Exception ex)
        {
            Log("Register", ex);
            return Result.Failure(ResultErrorKind.Unexpected, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    // ------------------------------------------------------------------ Quên mật khẩu

    public const string ResetRequestedMessage =
        "Nếu email này đã đăng ký, mã xác nhận đã được gửi. Vui lòng kiểm tra hộp thư (kể cả mục Spam). Mã có hiệu lực 10 phút.";

    /// <summary>
    /// Bước 1: gửi mã OTP 6 chữ số tới email. Luôn trả về cùng một thông báo dù email có tồn tại hay không
    /// (không để lộ email nào đã đăng ký).
    /// </summary>
    public async Task<Result> RequestPasswordResetAsync(string? email, CancellationToken cancellationToken = default)
    {
        email = email?.Trim() ?? string.Empty;
        if (email.Length == 0) return Result.Failure("Vui lòng nhập email.");
        if (email.Length > 254 || !EmailRegex.IsMatch(email)) return Result.Failure("Email không đúng định dạng.");

        if (!EmailSender.IsConfigured)
            return Result.Failure(ResultErrorKind.Configuration,
                "Chưa cấu hình gửi email (SMTP) cho ứng dụng. Vui lòng liên hệ quản trị hệ thống.");

        if (!PasswordResetOtpStore.TryIssue(email, out string code, out TimeSpan wait))
            return Result.Failure("Vui lòng đợi " + (int)Math.Ceiling(wait.TotalSeconds) + " giây trước khi yêu cầu mã mới.");

        try
        {
            User? user = await users.FindByEmailAsync(email, cancellationToken).ConfigureAwait(false);
            if (user is { TrangThai: true })
            {
                string body = "Xin chào " + user.HoTen + ",\r\n\r\n" +
                              "Mã xác nhận đặt lại mật khẩu SmartFarm của bạn là: " + code + "\r\n" +
                              "Mã có hiệu lực trong 10 phút. Nếu bạn không yêu cầu, hãy bỏ qua email này.";
                await EmailSender.SendAsync(user.Email, "Mã xác nhận đặt lại mật khẩu SmartFarm", body, cancellationToken)
                    .ConfigureAwait(false);
            }
            return Result.Success(ResetRequestedMessage);
        }
        catch (OperationCanceledException)
        {
            PasswordResetOtpStore.Remove(email);
            throw;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            PasswordResetOtpStore.Remove(email);
            Log("RequestPasswordReset", ex);
#if DEBUG
            // Chỉ khi chạy Debug: hiện lý do thật từ máy chủ mail để dễ tìm lỗi.
            string detail = ex is SmtpException smtp ? smtp.StatusCode + ": " + smtp.Message : ex.Message;
            if (ex.InnerException is not null) detail += " | " + ex.InnerException.Message;
            return Result.Failure(ResultErrorKind.Unexpected, "Không gửi được email [" + detail + "]");
#else
            return Result.Failure(ResultErrorKind.Unexpected,
                "Không gửi được email. Vui lòng kiểm tra cấu hình SMTP hoặc thử lại sau.");
#endif
        }
        catch (Exception ex) when (IsKnownInfrastructureError(ex))
        {
            PasswordResetOtpStore.Remove(email);
            Log("RequestPasswordReset", ex);
            return MapInfrastructureError(ex);
        }
        catch (Exception ex)
        {
            PasswordResetOtpStore.Remove(email);
            Log("RequestPasswordReset", ex);
            return Result.Failure(ResultErrorKind.Unexpected, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    /// <summary>Bước 2: kiểm tra OTP và đặt mật khẩu mới.</summary>
    public async Task<Result> ResetPasswordAsync(string? email, string? otp, string? newPassword,
        CancellationToken cancellationToken = default)
    {
        email = email?.Trim() ?? string.Empty;
        otp = otp?.Trim() ?? string.Empty;
        if (email.Length == 0) return Result.Failure("Thiếu email. Vui lòng yêu cầu mã xác nhận lại.");
        if (otp.Length == 0) return Result.Failure("Vui lòng nhập mã xác nhận.");
        if (string.IsNullOrEmpty(newPassword)) return Result.Failure("Vui lòng nhập mật khẩu mới.");
        if (newPassword.Length < MinPasswordLength)
            return Result.Failure("Mật khẩu mới phải có ít nhất " + MinPasswordLength + " ký tự.");
        if (newPassword.Length > MaxPasswordLength)
            return Result.Failure("Mật khẩu mới không được dài quá " + MaxPasswordLength + " ký tự.");

        switch (PasswordResetOtpStore.Verify(email, otp))
        {
            case OtpCheckResult.Invalid:
                return Result.Failure("Mã xác nhận không đúng.");
            case OtpCheckResult.Expired:
                return Result.Failure("Mã xác nhận đã hết hạn hoặc chưa được gửi. Vui lòng yêu cầu mã mới.");
            case OtpCheckResult.TooManyAttempts:
                return Result.Failure("Bạn đã nhập sai quá nhiều lần. Vui lòng yêu cầu mã mới.");
        }

        try
        {
            User? user = await users.FindByEmailAsync(email, cancellationToken).ConfigureAwait(false);
            if (user is null || !user.TrangThai)
                return Result.Failure(ResultErrorKind.Unauthorized, "Tài khoản không còn hiệu lực. Vui lòng liên hệ quản trị viên.");

            string newHash = await Task.Run(() => PasswordHasher.HashPassword(newPassword), cancellationToken).ConfigureAwait(false);
            if (!await users.UpdatePasswordHashAsync(user.NguoiDungID, newHash, cancellationToken).ConfigureAwait(false))
                return Result.Failure(ResultErrorKind.DatabaseError, "Không thể cập nhật mật khẩu. Vui lòng thử lại.");

            PasswordResetOtpStore.Remove(email); // mã chỉ dùng một lần
            return Result.Success("Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidRoleException ex)
        {
            Log("ResetPassword", ex);
            return Result.Failure(ResultErrorKind.InvalidRole, "Vai trò tài khoản không hợp lệ. Vui lòng liên hệ quản trị viên.");
        }
        catch (Exception ex) when (IsKnownInfrastructureError(ex))
        {
            Log("ResetPassword", ex);
            return MapInfrastructureError(ex);
        }
        catch (Exception ex)
        {
            Log("ResetPassword", ex);
            return Result.Failure(ResultErrorKind.Unexpected, "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.");
        }
    }

    // PBKDF2 tốn vài trăm ms: chạy ở thread pool để không làm đơ giao diện.
    private static Task<bool> VerifyOffUiThreadAsync(string password, string storedHash, CancellationToken cancellationToken) =>
        Task.Run(() => PasswordHasher.VerifyPassword(password, storedHash), cancellationToken);

    private static Result<User> InvalidCredentials() =>
        Result<User>.Fail(ResultErrorKind.InvalidCredentials, InvalidCredentialsMessage);

    private static Result<User> InvalidRoleResult() =>
        Result<User>.Fail(ResultErrorKind.InvalidRole,
            "Vai trò tài khoản không hợp lệ. Vui lòng liên hệ quản trị viên.");

    private static bool IsKnownInfrastructureError(Exception ex) =>
        ex is NpgsqlException or SocketException or IOException or TimeoutException or DatabaseConfigurationException;

    private static Result<T> MapInfrastructureError<T>(Exception ex)
    {
        Result mapped = MapInfrastructureError(ex);
        return Result<T>.Fail(mapped.ErrorKind, mapped.Error);
    }

    private static Result MapInfrastructureError(Exception ex) => ex switch
    {
        DatabaseConfigurationException => Result.Failure(ResultErrorKind.Configuration,
            "Chưa cấu hình kết nối Supabase. Hãy lấy thông tin tại Supabase Dashboard > Connect, " +
            "đặt SMARTFARM_DB_PASSWORD hoặc SMARTFARM_DB_CONNECTION rồi khởi động lại ứng dụng."),
        PostgresException => Result.Failure(ResultErrorKind.DatabaseError,
            "Máy chủ dữ liệu trả về lỗi. Vui lòng thử lại sau hoặc liên hệ quản trị hệ thống."),
        _ => Result.Failure(ResultErrorKind.DatabaseUnavailable,
            "Không thể kết nối đến máy chủ dữ liệu. Vui lòng kiểm tra kết nối và thử lại.")
    };

    // Chỉ ghi loại lỗi và thông điệp (không ghi mật khẩu/connection string) ra cửa sổ Debug.
    private static void Log(string operation, Exception ex) =>
        Debug.WriteLine("[AuthService." + operation + "] " + ex.GetType().Name + ": " + ex.Message);
}