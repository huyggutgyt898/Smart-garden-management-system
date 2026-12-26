using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Data;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Garden.Models;
using SmartFarm.Features.Garden.Services;

namespace SmartFarm.Features.Auth.Services;

/// <summary>
/// Quản trị nhân viên: actor lấy từ AppSession và quyền/trạng thái được đọc lại từ database.
/// Repository kiểm tra lại dưới khóa; snapshot UI chỉ dùng phát hiện xung đột, không cấp quyền.
/// Tạo tài khoản và phân công là hai thao tác riêng theo DTO hiện có. Muốn gộp nguyên tử,
/// các Repository/GardenService cần thêm hợp đồng dùng chung transaction trước.
/// Các lệnh được kiểm tra lại khi gọi; Dashboard kiểm tra phiên định kỳ và yêu cầu đăng nhập lại khi đổi quyền.
/// Không tự thử lại lệnh ghi khi mất kết nối/hủy: cần tải lại để xác định kết quả đã lưu.
/// </summary>
public sealed class NhanVienService
{
    private readonly NhanVienRepository employees;
    private readonly UserRepository users;
    private readonly GardenService gardens;

    // Giới hạn nghiệp vụ của AuthService.RegisterAsync, không phải độ dài varchar của schema.
    private const int FullNameMaxLength = 100;
    private const int UsernameMinLength = 3;
    private const int UsernameMaxLength = 50;
    private const int EmailMaxLength = 254;
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public NhanVienService() : this(new UserRepository()) { }

    private NhanVienService(UserRepository users)
        : this(new NhanVienRepository(users), users, new GardenService(new GardenRepository(), users)) { }

    public NhanVienService(NhanVienRepository employees, UserRepository users, GardenService gardens)
    {
        this.employees = employees ?? throw new ArgumentNullException(nameof(employees));
        this.users = users ?? throw new ArgumentNullException(nameof(users));
        this.gardens = gardens ?? throw new ArgumentNullException(nameof(gardens));
    }

    public Task<Result<EmployeePage>> GetEmployeePageAsync(
        EmployeeQuery? query, CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageMembers, async (actorId, _, ct) =>
        {
            string? error = ValidateQuery(query);
            if (error is not null) return Result<EmployeePage>.Failure(error);
            EmployeeQuery validatedQuery = query!;
            if (validatedQuery.OnlyUnassignedTechnicians)
                return Result<EmployeePage>.Failure(ResultErrorKind.Unauthorized,
                    "Danh sách KTV chưa phân công chỉ được tải bằng chức năng thêm KTV.");
            EmployeeQuery normalized = validatedQuery with { Keyword = NormalizeOptionalText(validatedQuery.Keyword) };
            EmployeePage page = await employees.GetEmployeePageAsync(actorId, normalized, ct).ConfigureAwait(false);
            return Result<EmployeePage>.Success(page);
        }, cancellationToken);

    public Task<Result<EmployeePage>> GetAssignableTechniciansAsync(
        EmployeeQuery? query, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageMembers, async (actorId, _, actor, ct) =>
        {
            if (actor.NhaKinhID is null)
                return Result<EmployeePage>.Failure(ResultErrorKind.Unauthorized,
                    "Danh sách KTV này chỉ dành cho Admin quản lý nhà kính.");
            if (query is null) return Result<EmployeePage>.Failure("Yêu cầu tải danh sách KTV không hợp lệ.");

            var candidateQuery = query with
            {
                Keyword = NormalizeOptionalText(query.Keyword),
                VaiTro = RoleEnum.Technician,
                TrangThai = true,
                NhaKinhID = null,
                DaPhanCong = null,
                OnlyUnassignedTechnicians = true
            };
            string? error = ValidateQuery(candidateQuery);
            if (error is not null) return Result<EmployeePage>.Failure(error);

            EmployeePage page = await employees.GetEmployeePageAsync(actorId, candidateQuery, ct).ConfigureAwait(false);
            return Result<EmployeePage>.Success(page);
        }, cancellationToken);

    public Task<Result<EmployeeDetail>> GetEmployeeDetailAsync(
        int employeeId, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageMembers, async (actorId, _, actor, ct) =>
        {
            if (employeeId <= 0) return InvalidEmployeeId<EmployeeDetail>();
            EmployeeDetail? detail = await employees.GetEmployeeDetailAsync(actorId, employeeId, ct).ConfigureAwait(false);
            return detail is null || !CanManageEmployee(actor, detail)
                ? EmployeeNotFound<EmployeeDetail>()
                : Result<EmployeeDetail>.Success(detail);
        }, cancellationToken);

    public Task<Result<GardenDto>> GetCurrentManagedGreenhouseAsync(
        CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageGreenhouses, async (_, _, actor, ct) =>
        {
            if (actor.NhaKinhID is not int greenhouseId)
                return Result<GardenDto>.Failure(ResultErrorKind.Unauthorized,
                    "Tài khoản Admin này chưa được gắn với một nhà kính cụ thể.");
            return await gardens.GetGardenAsync(greenhouseId, ct).ConfigureAwait(false);
        }, cancellationToken);

    /// <summary>
    /// Luôn tạo KTV; không có lựa chọn vai trò. Email bắt buộc theo schema; username giữ cách Trim/LOWER của Login.
    /// Mật khẩu không Trim, dùng giới hạn công khai của AuthService và PasswordHasher hiện có.
    /// Chỉ trả ID đã tạo, không đọc lại sau commit để tránh báo thất bại khi tài khoản đã tồn tại.
    /// </summary>
    public Task<Result<int>> CreateEmployeeAsync(
        EmployeeCreateRequest? input, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageAccounts, async (actorId, session, actor, ct) =>
        {
            if (actor.NhaKinhID.HasValue)
                return Result<int>.Failure(ResultErrorKind.Unauthorized,
                    "Admin quản lý nhà kính chỉ được thêm KTV đã có tài khoản.");
            if (input is null) return Result<int>.Failure("Vui lòng nhập thông tin nhân viên.");
            if (!TryNormalizeProfile(input.HoTen, input.Email, input.SoDienThoai, out EmployeeUpdateRequest profile, out string error))
                return Result<int>.Failure(error);
            string username = input.TenDangNhap?.Trim() ?? string.Empty;
            error = ValidateUsername(username) ?? ValidatePassword(input) ?? string.Empty;
            if (error.Length != 0) return Result<int>.Failure(error);

            if (await employees.UsernameExistsAsync(username, ct).ConfigureAwait(false))
                return Result<int>.Failure("Tên đăng nhập đã tồn tại. Vui lòng chọn tên khác.");
            if (await employees.EmailExistsAsync(profile.Email, null, ct).ConfigureAwait(false))
                return Result<int>.Failure("Email này đã được sử dụng.");
            if (!IsSameSession(session, actorId)) return SessionChanged<int>();

            string passwordHash = await Task.Run(
                () => PasswordHasher.HashPassword(input.MatKhauBanDau), ct).ConfigureAwait(false);
            if (!IsSameSession(session, actorId)) return SessionChanged<int>();
            EmployeeWriteResult write = await employees.CreateEmployeeAsync(
                actorId, profile.HoTen, username, profile.Email, profile.SoDienThoai,
                input.TrangThai, passwordHash, ct).ConfigureAwait(false);
            return MapWrite(write,
                "Đã tạo tài khoản KTV. Hãy phân công nhà kính; KTV cần được phân công và tài khoản hoạt động để đăng nhập.");
        }, cancellationToken, writesData: true);

    /// <summary>Username giữ nguyên theo DTO đã chốt; email được kiểm tra trùng loại trừ chính nhân viên.</summary>
    public Task<Result<int>> UpdateEmployeeAsync(
        int employeeId, EmployeeUpdateRequest? input, EmployeeSnapshot? expected,
        CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageMembers, async (actorId, session, actor, ct) =>
        {
            string? error = ValidateEmployeeSnapshot(employeeId, expected);
            if (error is not null) return Result<int>.Failure(error);
            if (input is null) return Result<int>.Failure("Vui lòng nhập thông tin hồ sơ.");
            if (!TryNormalizeProfile(input.HoTen, input.Email, input.SoDienThoai, out EmployeeUpdateRequest profile, out string profileError))
                return Result<int>.Failure(profileError);
            EmployeeDetail? current = await employees.GetEmployeeDetailAsync(actorId, employeeId, ct).ConfigureAwait(false);
            if (current is null || !CanManageEmployee(actor, current))
                return EmployeeNotFound<int>();
            if (await employees.EmailExistsAsync(profile.Email, employeeId, ct).ConfigureAwait(false))
                return Result<int>.Failure("Email này đã được tài khoản khác sử dụng.");
            if (!IsSameSession(session, actorId)) return SessionChanged<int>();
            // Giữ nguyên snapshot đã hiển thị; không thay bằng dữ liệu vừa đọc để né xung đột.
            EmployeeWriteResult write = await employees.UpdateEmployeeAsync(
                actorId, employeeId, profile, expected!, ct).ConfigureAwait(false);
            return MapWrite(write, "Đã cập nhật hồ sơ nhân viên.", employeeId);
        }, cancellationToken, writesData: true);

    public Task<Result<int>> SetEmployeeActiveAsync(
        int employeeId, bool isActive, EmployeeSnapshot? expected, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageAccounts, async (actorId, session, actor, ct) =>
        {
            string? error = ValidateEmployeeSnapshot(employeeId, expected);
            if (error is not null) return Result<int>.Failure(error);
            if (employeeId == actorId && !isActive)
                return Result<int>.Failure("Bạn không thể tự khóa tài khoản trong chức năng quản trị nhân viên.");
            EmployeeDetail? current = await employees.GetEmployeeDetailAsync(actorId, employeeId, ct).ConfigureAwait(false);
            if (current is null || !CanManageEmployee(actor, current)) return EmployeeNotFound<int>();
            if (!IsSameSession(session, actorId)) return SessionChanged<int>();
            EmployeeWriteResult write = await employees.SetEmployeeActiveAsync(
                actorId, employeeId, isActive, expected!, ct).ConfigureAwait(false);
            // Không dùng lần đọc xem trước để kết luận no-op khi có yêu cầu đồng thời.
            string message = expected!.TaiKhoan.TrangThai == isActive
                ? (isActive ? "Tài khoản đang hoạt động; không có thay đổi." : "Tài khoản đã bị khóa; không có thay đổi.")
                : (isActive ? "Đã mở tài khoản nhân viên." : "Đã khóa tài khoản nhân viên.");
            return MapWrite(write, message, employeeId);
        }, cancellationToken, writesData: true);

    public Task<Result<int>> ChangeEmployeeRoleAsync(
        int employeeId, RoleEnum newRole, EmployeeSnapshot? expected, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.AssignRoles, async (actorId, session, actor, ct) =>
        {
            if (actor.NhaKinhID.HasValue)
                return Result<int>.Failure(ResultErrorKind.Unauthorized,
                    "Admin quản lý nhà kính không được đổi vai trò tài khoản.");
            string? error = ValidateEmployeeSnapshot(employeeId, expected) ?? ValidateRole(newRole);
            if (error is not null) return Result<int>.Failure(error);
            if (employeeId == actorId && newRole != RoleEnum.Admin)
                return Result<int>.Failure("Bạn không thể tự hạ vai trò tài khoản đang đăng nhập.");
            if (!IsSameSession(session, actorId)) return SessionChanged<int>();
            EmployeeWriteResult write = await employees.ChangeEmployeeRoleAsync(
                actorId, employeeId, newRole, expected!, ct).ConfigureAwait(false);
            return MapWrite(write, "Đã cập nhật vai trò. Nhân viên cần đăng nhập lại để sử dụng quyền mới.", employeeId);
        }, cancellationToken, writesData: true);

    /// <summary>
    /// Chỉ xóa KTV đã gỡ phân công và không còn dữ liệu liên quan. Có lịch sử thì Repository trả
    /// ReferencedData và UI nên gợi ý khóa tài khoản. Không tự gỡ phân công hay xóa dây chuyền.
    /// </summary>
    public Task<Result<int>> DeleteEmployeeAsync(
        int employeeId, EmployeeSnapshot? expected, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageAccounts, async (actorId, session, actor, ct) =>
        {
            if (actor.NhaKinhID.HasValue)
                return Result<int>.Failure(ResultErrorKind.Unauthorized,
                    "Admin quản lý nhà kính không được xóa tài khoản.");
            string? error = ValidateEmployeeSnapshot(employeeId, expected);
            if (error is not null) return Result<int>.Failure(error);
            if (employeeId == actorId)
                return Result<int>.Failure("Bạn không thể tự xóa tài khoản trong chức năng quản trị nhân viên.");
            if (expected!.TaiKhoan.VaiTro != RoleEnum.Technician)
                return Result<int>.Failure("Chỉ được xóa tài khoản KTV.");
            if (await employees.GetEmployeeDetailAsync(actorId, employeeId, ct).ConfigureAwait(false) is null)
                return EmployeeNotFound<int>();
            if (!IsSameSession(session, actorId)) return SessionChanged<int>();
            EmployeeWriteResult write = await employees.DeleteEmployeeAsync(
                actorId, employeeId, expected, ct).ConfigureAwait(false);
            return MapWrite(write, "Đã xóa nhân viên.", employeeId);
        }, cancellationToken, writesData: true);

    /// <summary>Số lượng xem trước; không dùng để thay thế kiểm tra nguyên tử khi khóa tài khoản.</summary>
    public Task<Result<long>> CountActiveAdminsAsync(
        int? excludeEmployeeId = null, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageAccounts, async (actorId, _, actor, ct) =>
        {
            if (actor.NhaKinhID.HasValue)
                return Result<long>.Failure(ResultErrorKind.Unauthorized,
                    "Admin quản lý nhà kính không được quản trị tài khoản Admin.");
            if (excludeEmployeeId is <= 0) return InvalidEmployeeId<long>();
            long count = await employees.CountActiveAdminsAsync(actorId, excludeEmployeeId, ct).ConfigureAwait(false);
            return Result<long>.Success(count);
        }, cancellationToken);

    public Task<Result<IReadOnlyList<GardenDto>>> GetManagedGreenhousesAsync(
        int employeeId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageMembers, async (actorId, _, ct) =>
        {
            if (employeeId <= 0) return InvalidEmployeeId<IReadOnlyList<GardenDto>>();
            IReadOnlyList<GardenDto> data = await employees.GetManagedGreenhousesAsync(actorId, employeeId, ct).ConfigureAwait(false);
            return Result<IReadOnlyList<GardenDto>>.Success(data);
        }, cancellationToken);

    public Task<Result<IReadOnlyList<GardenDto>>> GetGardensAsync(
        string? keyword = null, CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageGreenhouses, (_, _, ct) =>
        {
            if (ContainsNullCharacter(keyword))
                return Task.FromResult(Result<IReadOnlyList<GardenDto>>.Failure("Từ khóa chứa ký tự không hợp lệ."));
            return gardens.GetGardensAsync(NormalizeOptionalText(keyword), ct);
        }, cancellationToken);

    /// <summary>GardenService trả RequiresConfirmation khi KTV đang ở nhà kính khác; không tự chuyển.</summary>
    public Task<Result<AssignmentOutcome>> AssignTechnicianAsync(
        int greenhouseId, int technicianId, int? expectedCurrentGreenhouseId = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageGreenhouses, (_, _, ct) =>
            gardens.AssignTechnicianAsync(greenhouseId, technicianId, expectedCurrentGreenhouseId, ct),
            cancellationToken, writesData: true);

    public Task<Result<AssignmentOutcome>> AssignTechnicianToManagedGreenhouseAsync(
        int greenhouseId, int technicianId, int? expectedCurrentGreenhouseId,
        CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageGreenhouses, async (_, _, actor, ct) =>
        {
            if (actor.NhaKinhID is not int managedGreenhouseId)
                return Result<AssignmentOutcome>.Failure(ResultErrorKind.Unauthorized,
                    "Chức năng này chỉ dành cho Admin quản lý nhà kính.");
            if (greenhouseId <= 0 || technicianId <= 0
                || expectedCurrentGreenhouseId is <= 0
                || greenhouseId != managedGreenhouseId
                || expectedCurrentGreenhouseId.HasValue)
                return Result<AssignmentOutcome>.Failure("Thông tin phân công KTV không hợp lệ.");

            return await gardens.AssignTechnicianAsync(
                greenhouseId, technicianId, expectedCurrentGreenhouseId, ct).ConfigureAwait(false);
        }, cancellationToken, writesData: true);

    public Task<Result<AssignmentOutcome>> UnassignTechnicianFromManagedGreenhouseAsync(
        int greenhouseId, int technicianId, CancellationToken cancellationToken = default) =>
        ExecuteWithActorAsync(Permission.ManageGreenhouses, async (actorId, _, actor, ct) =>
        {
            if (actor.NhaKinhID is not int managedGreenhouseId)
                return Result<AssignmentOutcome>.Failure(ResultErrorKind.Unauthorized,
                    "Chức năng này chỉ dành cho Admin quản lý nhà kính.");
            if (greenhouseId <= 0 || technicianId <= 0 || greenhouseId != managedGreenhouseId)
                return Result<AssignmentOutcome>.Failure("Thông tin gỡ phân công KTV không hợp lệ.");

            EmployeeDetail? employee = await employees.GetEmployeeDetailAsync(actorId, technicianId, ct).ConfigureAwait(false);
            if (employee is null || !CanManageEmployee(actor, employee)
                || employee.PhanCongNhaKinh?.NhaKinhID != managedGreenhouseId)
                return EmployeeNotFound<AssignmentOutcome>();

            return await gardens.UnassignTechnicianAsync(greenhouseId, technicianId, ct).ConfigureAwait(false);
        }, cancellationToken, writesData: true);

    /// <summary>UI xác nhận trước, truyền nhà kính nguồn đã hiển thị; không thay snapshot bằng dữ liệu mới đọc.</summary>
    public Task<Result<AssignmentOutcome>> TransferTechnicianAsync(
        int technicianId, int expectedGreenhouseId, int newGreenhouseId, bool confirmed,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageGreenhouses, (_, _, ct) => confirmed
            ? gardens.TransferTechnicianAsync(technicianId, expectedGreenhouseId, newGreenhouseId, ct)
            : Task.FromResult(Result<AssignmentOutcome>.Failure("Vui lòng xác nhận trước khi chuyển KTV sang nhà kính khác.")),
            cancellationToken, writesData: true);

    public Task<Result<AssignmentOutcome>> UnassignTechnicianAsync(
        int greenhouseId, int technicianId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageGreenhouses, (_, _, ct) =>
            gardens.UnassignTechnicianAsync(greenhouseId, technicianId, ct), cancellationToken, writesData: true);

    private Task<Result<T>> ExecuteAsync<T>(Permission permission,
        Func<int, User, CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken,
        bool writesData = false) =>
        ExecuteWithActorAsync(permission,
            (actorId, session, _, ct) => operation(actorId, session, ct),
            cancellationToken, writesData);

    private async Task<Result<T>> ExecuteWithActorAsync<T>(Permission permission,
        Func<int, User, UserAssignmentInfo, CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken, bool writesData = false)
    {
        User? session = AppSession.CurrentUser;
        if (session is null) return Result<T>.Failure(ResultErrorKind.Unauthorized, "Bạn chưa đăng nhập.");
        int actorId = session.NguoiDungID;
        if (actorId <= 0)
            return Result<T>.Failure(ResultErrorKind.Unauthorized, "Phiên đăng nhập không hợp lệ. Vui lòng đăng nhập lại.");
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            UserAssignmentInfo? actor = await users.GetUserAssignmentInfoAsync(actorId, cancellationToken).ConfigureAwait(false);
            if (!IsSameSession(session, actorId)) return SessionChanged<T>();
            if (actor is null)
                return Result<T>.Failure(ResultErrorKind.Unauthorized, "Tài khoản không còn tồn tại. Vui lòng đăng nhập lại.");
            if (!actor.TrangThai)
                return Result<T>.Failure(ResultErrorKind.AccountLocked, "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.");
            if (!Enum.IsDefined(actor.VaiTro))
                return Result<T>.Failure(ResultErrorKind.InvalidRole, "Vai trò tài khoản không hợp lệ.");
            var freshUser = new User
            {
                NguoiDungID = actor.NguoiDungID,
                VaiTro = actor.VaiTro,
                TrangThai = actor.TrangThai,
                NhaKinhID = actor.NhaKinhID
            };
            if (actor.VaiTro != RoleEnum.Admin || !AuthorizationService.HasPermission(freshUser, permission))
                return Result<T>.Failure(ResultErrorKind.Unauthorized, "Chức năng quản trị nhân viên chỉ dành cho Admin đang hoạt động.");

            Result<T> result = await operation(actorId, session, actor, cancellationToken).ConfigureAwait(false);
            if (IsSameSession(session, actorId)) return result;
            // Thành công ghi có nghĩa Repository đã commit. Không đổi thành "thêm thất bại"
            // chỉ vì người dùng đăng xuất/đổi phiên trong lúc chờ; giữ ID/kết quả để đối chiếu.
            if (writesData && result.IsSuccess)
                return Result<T>.Success(result.Data!, result.Message +
                    " Phiên đăng nhập đã thay đổi. Thao tác đã được xử lý; hãy đăng nhập lại và làm mới để kiểm tra kết quả.");
            return SessionChanged<T>();
        }
        catch (OperationCanceledException) { throw; }
        catch (UnauthorizedAccessException)
        {
            return Result<T>.Failure(ResultErrorKind.Unauthorized,
                "Quyền hoặc trạng thái tài khoản đã thay đổi. Hãy đăng nhập lại và làm mới dữ liệu.");
        }
        catch (InvalidRoleException)
        {
            return Result<T>.Failure(ResultErrorKind.InvalidRole, "Vai trò tài khoản trong database không hợp lệ.");
        }
        catch (KeyNotFoundException) { return EmployeeNotFound<T>(); }
        catch (DatabaseConfigurationException)
        {
            return Result<T>.Failure(ResultErrorKind.Configuration, "Cấu hình kết nối database không hợp lệ.");
        }
        catch (PostgresException exception) { return MapDatabaseError<T>(exception, writesData); }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or IOException or SocketException)
        {
            return Result<T>.Failure(ResultErrorKind.DatabaseUnavailable,
                "Không kết nối được database. " + OutcomeAdvice(writesData));
        }
        catch (ArgumentException)
        {
            return Result<T>.Failure(ResultErrorKind.Validation, "Dữ liệu nhập không hợp lệ.");
        }
        catch (Exception)
        {
            return Result<T>.Failure(ResultErrorKind.Unexpected, "Không thể hoàn tất thao tác. " + OutcomeAdvice(writesData));
        }
    }

    private static bool CanManageEmployee(UserAssignmentInfo actor, EmployeeDetail employee) =>
        AuthorizationService.CanManageEmployeeInScope(
            actor.VaiTro,
            actor.TrangThai,
            actor.NhaKinhID,
            employee.VaiTro,
            employee.VaiTro == RoleEnum.Technician ? employee.PhanCongNhaKinh?.NhaKinhID : null);

    private static Result<int> MapWrite(EmployeeWriteResult result, string successMessage, int? expectedId = null) =>
        result.Status switch
        {
            EmployeeWriteStatus.Success when result.NguoiDungID is int id && id > 0
                && (!expectedId.HasValue || expectedId.Value == id) => Result<int>.Success(id, successMessage),
            EmployeeWriteStatus.NotFound => EmployeeNotFound<int>(),
            EmployeeWriteStatus.DuplicateUsername => Result<int>.Failure("Tên đăng nhập đã tồn tại. Vui lòng chọn tên khác."),
            EmployeeWriteStatus.DuplicateEmail => Result<int>.Failure("Email này đã được tài khoản khác sử dụng."),
            EmployeeWriteStatus.Conflict => Result<int>.Failure("Thông tin nhân viên đã thay đổi. Hãy tải lại dữ liệu trước khi cập nhật."),
            EmployeeWriteStatus.ProtectedAdmin => Result<int>.Failure("Không thể tự khóa/xóa/hạ vai trò, xóa tài khoản Admin hoặc làm mất Admin hoạt động cuối cùng."),
            EmployeeWriteStatus.ManagerHandoverRequired => Result<int>.Failure(
                "Tài khoản đang quản lý nhà kính. Hãy chuyển người quản lý trong chức năng Nhà kính trước khi khóa hoặc hạ vai trò."),
            EmployeeWriteStatus.AssignmentHandoverRequired => Result<int>.Failure(
                "Tài khoản đang được phân công nhà kính. Hãy gỡ phân công trước khi đổi vai trò hoặc xóa."),
            EmployeeWriteStatus.OpenTasksPending => Result<int>.Failure("Nhân viên còn công việc chưa kết thúc. Hãy xử lý bàn giao trước."),
            EmployeeWriteStatus.ReferencedData => Result<int>.Failure("Nhân viên còn dữ liệu liên quan (công việc, nhật ký, cảnh báo...) nên không thể xóa. Hãy khóa tài khoản để giữ lịch sử."),
            _ => Result<int>.Failure(ResultErrorKind.DatabaseError,
                "Database không trả về kết quả lưu hợp lệ. Hãy làm mới danh sách để kiểm tra thay đổi đã lưu.")
        };

    private static Result<T> MapDatabaseError<T>(PostgresException exception, bool writesData) =>
        exception.SqlState switch
        {
            "23505" => Result<T>.Failure("Thông tin tài khoản trùng với bản ghi đã có. Hãy tải lại dữ liệu và kiểm tra thông tin."),
            "23503" => Result<T>.Failure("Dữ liệu liên quan đã thay đổi. Hãy tải lại danh sách trước khi thao tác."),
            "23502" or "23514" => Result<T>.Failure("Dữ liệu không đáp ứng trường bắt buộc hoặc ràng buộc của database."),
            "22001" => Result<T>.Failure("Một trường văn bản vượt quá độ dài cho phép của database."),
            "40P01" or "40001" or "55P03" => Result<T>.Failure(ResultErrorKind.DatabaseUnavailable,
                "Có thao tác đồng thời. Hãy làm mới dữ liệu rồi thử lại."),
            "42P01" or "42703" or "42804" or "22P02" or "0A000" => Result<T>.Failure(ResultErrorKind.DatabaseError,
                "Schema hoặc kiểu dữ liệu tài khoản không phù hợp với ứng dụng. Vui lòng kiểm tra cấu hình database."),
            "42501" => Result<T>.Failure(ResultErrorKind.DatabaseError, "Tài khoản kết nối database không có quyền thực hiện thao tác."),
            _ => Result<T>.Failure(ResultErrorKind.DatabaseError, "Không thể xử lý dữ liệu nhân viên. " + OutcomeAdvice(writesData))
        };

    private static string OutcomeAdvice(bool writesData) => writesData
        ? "Chưa xác định thay đổi đã được lưu hay chưa. Hãy làm mới danh sách, tìm tài khoản trước khi thử lại."
        : "Vui lòng thử lại hoặc liên hệ quản trị hệ thống.";

    private static bool IsSameSession(User session, int actorId) =>
        ReferenceEquals(AppSession.CurrentUser, session) && session.NguoiDungID == actorId;

    private static Result<T> SessionChanged<T>() => Result<T>.Failure(ResultErrorKind.Unauthorized,
        "Phiên đăng nhập đã thay đổi. Hãy đăng nhập lại và làm mới để kiểm tra kết quả thao tác.");

    private static Result<T> InvalidEmployeeId<T>() => Result<T>.Failure("Mã nhân viên không hợp lệ.");

    private static Result<T> EmployeeNotFound<T>() => Result<T>.Failure("Nhân viên không còn tồn tại. Hãy làm mới danh sách.");

    private static string? ValidateQuery(EmployeeQuery? query)
    {
        if (query is null) return "Bộ lọc nhân viên không hợp lệ.";
        if (query.PageNumber <= 0 || query.PageSize <= 0 || query.PageSize > 200)
            return "Số trang phải lớn hơn 0; cỡ trang phải từ 1 đến 200.";
        if (query.VaiTro.HasValue && ValidateRole(query.VaiTro.Value) is string roleError) return roleError;
        if (query.NhaKinhID is <= 0) return "Mã nhà kính không hợp lệ.";
        if (query.DaPhanCong == false && query.NhaKinhID.HasValue)
            return "Không kết hợp chưa phân công với một nhà kính cụ thể.";
        if (query.VaiTro == RoleEnum.Admin && query.DaPhanCong.HasValue)
            return "Bộ lọc phân công KTV không áp dụng cho Admin.";
        return ContainsNullCharacter(query.Keyword) ? "Từ khóa chứa ký tự không hợp lệ." : null;
    }

    private static string? ValidateEmployeeSnapshot(int employeeId, EmployeeSnapshot? expected)
    {
        if (employeeId <= 0) return "Mã nhân viên không hợp lệ.";
        if (expected?.TaiKhoan is null || expected.TaiKhoan.NguoiDungID != employeeId)
            return "Hãy tải lại đúng hồ sơ nhân viên trước khi cập nhật.";
        if (expected.TaiKhoan.NhaKinhID is <= 0) return "Phân công trong dữ liệu đã hiển thị không hợp lệ.";
        return ValidateRole(expected.TaiKhoan.VaiTro);
    }

    private static bool TryNormalizeProfile(string? fullName, string? email, string? phone,
        out EmployeeUpdateRequest normalized, out string error)
    {
        normalized = new EmployeeUpdateRequest();
        fullName = fullName?.Trim() ?? string.Empty;
        email = email?.Trim() ?? string.Empty;
        phone = NormalizeOptionalText(phone);
        if (fullName.Length == 0) error = "Vui lòng nhập họ và tên.";
        else if (fullName.Length > FullNameMaxLength) error = "Họ và tên không được dài quá 100 ký tự.";
        else if (ContainsNullCharacter(fullName)) error = "Họ và tên chứa ký tự không hợp lệ.";
        else if (email.Length == 0) error = "Vui lòng nhập email.";
        else if (email.Length > EmailMaxLength || ContainsNullCharacter(email) || !EmailRegex.IsMatch(email))
            error = "Email không đúng định dạng.";
        else if (phone is not null && (phone.Length != 10 || phone.Any(character => character < '0' || character > '9')))
            error = "Số điện thoại phải gồm đúng 10 chữ số từ 0 đến 9.";
        else
        {
            normalized = new EmployeeUpdateRequest { HoTen = fullName, Email = email, SoDienThoai = phone };
            error = string.Empty;
            return true;
        }
        return false;
    }

    private static string? ValidateUsername(string username)
    {
        if (username.Length == 0) return "Vui lòng nhập tên đăng nhập.";
        if (username.Length < UsernameMinLength || username.Length > UsernameMaxLength
            || username.Any(char.IsWhiteSpace) || ContainsNullCharacter(username))
            return "Tên đăng nhập phải từ 3 đến 50 ký tự và không chứa khoảng trắng hoặc ký tự không hợp lệ.";
        return null;
    }

    private static string? ValidateRole(RoleEnum role) => role is RoleEnum.Admin or RoleEnum.Technician
        ? null : "Chỉ chấp nhận vai trò Admin hoặc KTV.";

    private static string? ValidatePassword(EmployeeCreateRequest input)
    {
        if (string.IsNullOrEmpty(input.MatKhauBanDau)) return "Vui lòng nhập mật khẩu ban đầu.";
        if (input.MatKhauBanDau.Length < AuthService.MinPasswordLength)
            return "Mật khẩu phải có ít nhất " + AuthService.MinPasswordLength + " ký tự.";
        if (input.MatKhauBanDau.Length > AuthService.MaxPasswordLength)
            return "Mật khẩu không được dài quá " + AuthService.MaxPasswordLength + " ký tự.";
        return string.Equals(input.MatKhauBanDau, input.XacNhanMatKhau, StringComparison.Ordinal)
            ? null : "Mật khẩu xác nhận không khớp.";
    }

    private static string? NormalizeOptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool ContainsNullCharacter(string? value) => value?.Contains('\0') == true;
}
