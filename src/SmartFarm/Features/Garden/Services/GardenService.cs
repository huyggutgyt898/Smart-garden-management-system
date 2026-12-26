using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Data;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Garden.Models;

namespace SmartFarm.Features.Garden.Services;

/// <summary>
/// UI chỉ gọi Service này, không truyền actor ID/vai trò/scope.
/// Mỗi thao tác đọc lại tài khoản và phân công từ DB; Repository kiểm tra lại trong transaction.
/// Không thay đổi AppSession hoặc Auth, không xử lý MessageBox và không mở Form.
/// </summary>
public class GardenService
{
    private readonly GardenRepository gardens;
    private readonly UserRepository users;

    public GardenService() : this(new GardenRepository(), new UserRepository()) { }

    public GardenService(GardenRepository gardens, UserRepository users)
    {
        this.gardens = gardens ?? throw new ArgumentNullException(nameof(gardens));
        this.users = users ?? throw new ArgumentNullException(nameof(users));
    }

    public Task<Result<IReadOnlyList<GardenDto>>> GetGardensAsync(
        string? keyword = null, CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ViewGreenhouses, async (actorId, ct) =>
        {
            IReadOnlyList<GardenDto> data = await gardens.GetListAsync(actorId, NormalizeOptionalText(keyword), ct).ConfigureAwait(false);
            return Result<IReadOnlyList<GardenDto>>.Success(data);
        }, cancellationToken);

    public Task<Result<GardenDto>> GetGardenAsync(
        int greenhouseId, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(Permission.ViewGreenhouses, async (actorId, ct) =>
        {
            GardenDto? data = await gardens.GetByIdAsync(actorId, greenhouseId, ct).ConfigureAwait(false);
            return data is null
                ? Result<GardenDto>.Failure(ResultErrorKind.Validation, "Nhà kính không còn tồn tại. Hãy làm mới danh sách.")
                : Result<GardenDto>.Success(data);
        }, cancellationToken);
    }

    public Task<Result<IReadOnlyList<GardenStaffItem>>> GetEmployeesAsync(
        int greenhouseId, int pageNumber = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        ReadRelatedAsync<GardenStaffItem>(greenhouseId, pageNumber, pageSize,
            (actorId, ct) => gardens.GetEmployeesAsync(actorId, greenhouseId, pageNumber, pageSize, ct), cancellationToken);

    public Task<Result<IReadOnlyList<GardenStaffItem>>> GetTechnicianColleaguesAsync(
        int greenhouseId, int pageNumber = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        ReadRelatedAsync<GardenStaffItem>(greenhouseId, pageNumber, pageSize,
            (actorId, ct) => gardens.GetTechnicianColleaguesAsync(actorId, greenhouseId, pageNumber, pageSize, ct),
            cancellationToken);

    public Task<Result<IReadOnlyList<GardenSeasonItem>>> GetSeasonsAsync(
        int greenhouseId, int pageNumber = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        ReadRelatedAsync<GardenSeasonItem>(greenhouseId, pageNumber, pageSize,
            (actorId, ct) => gardens.GetSeasonsAsync(actorId, greenhouseId, pageNumber, pageSize, ct), cancellationToken);

    public Task<Result<IReadOnlyList<GardenDeviceItem>>> GetDevicesAsync(
        int greenhouseId, int pageNumber = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        ReadRelatedAsync<GardenDeviceItem>(greenhouseId, pageNumber, pageSize,
            (actorId, ct) => gardens.GetDevicesAsync(actorId, greenhouseId, pageNumber, pageSize, ct), cancellationToken);

    public Task<Result<IReadOnlyList<GardenTaskItem>>> GetTasksAsync(
        int greenhouseId, int pageNumber = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
        ReadRelatedAsync<GardenTaskItem>(greenhouseId, pageNumber, pageSize,
            (actorId, ct) => gardens.GetTasksAsync(actorId, greenhouseId, pageNumber, pageSize, ct), cancellationToken);

    private Task<Result<IReadOnlyList<T>>> ReadRelatedAsync<T>(
        int greenhouseId, int pageNumber, int pageSize,
        Func<int, CancellationToken, Task<IReadOnlyList<T>>> read, CancellationToken cancellationToken) =>
        ExecuteAsync(Permission.ViewGreenhouses, async (actorId, ct) =>
        {
            if (pageNumber <= 0 || pageSize <= 0 || pageSize > 200)
                return Result<IReadOnlyList<T>>.Failure(ResultErrorKind.Validation,
                    "Số trang phải lớn hơn 0; cỡ trang phải từ 1 đến 200.");
            // ExecuteAsync đã kiểm tra scope bằng quyền/phân công đọc mới trước khi gọi read.
            // Repository kiểm tra lại quyền và tồn tại nhà kính trong transaction của truy vấn.
            IReadOnlyList<T> data = await read(actorId, ct).ConfigureAwait(false);
            return Result<IReadOnlyList<T>>.Success(data);
        }, cancellationToken, greenhouseId);

    public Task<Result<IReadOnlyList<ManagerOption>>> GetManagerOptionsAsync(
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageGreenhouses, async (actorId, ct) =>
        {
            IReadOnlyList<ManagerOption> data = await gardens.GetManagerOptionsAsync(actorId, ct).ConfigureAwait(false);
            return Result<IReadOnlyList<ManagerOption>>.Success(data);
        }, cancellationToken);

    public Task<Result<int>> CreateGardenAsync(
        GardenInput input, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(Permission.ManageGreenhouses, async (actorId, ct) =>
        {
            if (!TryNormalizeInput(input, out GardenInput normalized, out string error))
                return Result<int>.Failure(ResultErrorKind.Validation, error);
            Result? managerError = await ValidateManagerAsync(normalized.AdminID, ct).ConfigureAwait(false);
            if (managerError is not null) return Result<int>.Failure(managerError.ErrorKind, managerError.Message);
            // Chưa có hợp đồng metadata độ dài cột. Không tự đặt giới hạn; DB vẫn kiểm tra
            // độ dài, UNIQUE và NULL. ExecuteAsync ánh xạ lỗi mà không lộ SQL/giá trị nhập.
            GardenRepository.GardenWriteResult result = await gardens.CreateAsync(actorId, normalized, ct).ConfigureAwait(false);
            return MapGardenWrite(result, "Đã thêm nhà kính.");
        }, cancellationToken);
    }

    public Task<Result<int>> UpdateGardenAsync(
        int greenhouseId, GardenInput input, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(Permission.ManageGreenhouses, async (actorId, ct) =>
        {
            if (!TryNormalizeInput(input, out GardenInput normalized, out string error))
                return Result<int>.Failure(ResultErrorKind.Validation, error);
            GardenDto? current = await gardens.GetByIdAsync(actorId, greenhouseId, ct).ConfigureAwait(false);
            if (current is null)
                return GardenNotFound<int>();
            if (normalized.AdminID != current.AdminID)
            {
                Result? managerError = await ValidateManagerAsync(normalized.AdminID, ct).ConfigureAwait(false);
                if (managerError is not null) return Result<int>.Failure(managerError.ErrorKind, managerError.Message);
            }
            // UpdateAsync hiện chỉ kiểm tra quản lý mới trong transaction; khi giữ nguyên
            // AdminID, bước kiểm tra Service này chưa thể khóa vai trò/trạng thái đến lúc ghi.
            GardenRepository.GardenWriteResult result = await gardens.UpdateAsync(actorId, greenhouseId, normalized, ct).ConfigureAwait(false);
            return MapGardenWrite(result, "Đã cập nhật nhà kính.");
        }, cancellationToken, greenhouseId);
    }

    public Task<Result<IReadOnlyList<TechnicianOption>>> GetAssignedTechniciansAsync(
        int greenhouseId, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(Permission.ViewGreenhouses, async (actorId, ct) =>
        {
            if (await gardens.GetByIdAsync(actorId, greenhouseId, ct).ConfigureAwait(false) is null)
                return GardenNotFound<IReadOnlyList<TechnicianOption>>();
            IReadOnlyList<UserRepository.TechnicianAssignmentItem> data =
                await users.GetAssignedTechniciansAsync(actorId, greenhouseId, ct).ConfigureAwait(false);
            return Result<IReadOnlyList<TechnicianOption>>.Success(ToTechnicianOptions(data));
        }, cancellationToken, greenhouseId);
    }

    public Task<Result<IReadOnlyList<TechnicianOption>>> GetAssignableTechniciansAsync(
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(Permission.ManageGreenhouses, async (actorId, ct) =>
        {
            IReadOnlyList<UserRepository.TechnicianAssignmentItem> data =
                await users.GetAssignableTechniciansAsync(actorId, ct).ConfigureAwait(false);
            return Result<IReadOnlyList<TechnicianOption>>.Success(ToTechnicianOptions(data));
        }, cancellationToken);

    /// <summary>
    /// Yêu cầu gán ban đầu; không bao giờ gọi TransferTechnicianAsync.
    /// expectedCurrentGreenhouseId nếu có chỉ là snapshot để phát hiện dữ liệu cũ.
    /// RequiresConfirmation là kết quả thành công có dữ liệu nhưng CHƯA ghi phân công.
    /// Repository chưa có hàm đọc số việc đang dở; OpenTaskCount ở bước xác nhận chưa được đo.
    /// </summary>
    public Task<Result<AssignmentOutcome>> AssignTechnicianAsync(
        int greenhouseId, int technicianId, int? expectedCurrentGreenhouseId = null,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(Permission.ManageGreenhouses, async (actorId, ct) =>
        {
            if (technicianId <= 0 || expectedCurrentGreenhouseId is <= 0)
                return Result<AssignmentOutcome>.Failure(ResultErrorKind.Validation, "Mã kỹ thuật viên hoặc phân công hiện tại không hợp lệ.");
            if (await gardens.GetByIdAsync(actorId, greenhouseId, ct).ConfigureAwait(false) is null)
                return GardenNotFound<AssignmentOutcome>();
            UserAssignmentInfo? technician = await users.GetUserAssignmentInfoAsync(technicianId, ct).ConfigureAwait(false);
            Result? technicianError = ValidateTechnician(technician, requireActive: true);
            if (technicianError is not null)
                return Result<AssignmentOutcome>.Failure(technicianError.ErrorKind, technicianError.Message);
            if (expectedCurrentGreenhouseId.HasValue && technician!.NhaKinhID != expectedCurrentGreenhouseId)
                return AssignmentConflict();
            if (technician!.NhaKinhID is int currentHouse && currentHouse != greenhouseId)
                return TransferConfirmation(currentHouse);

            UserRepository.TechnicianAssignmentResult result =
                await users.AssignTechnicianAsync(actorId, technicianId, greenhouseId, ct).ConfigureAwait(false);
            // Một Admin khác có thể đã gán người này sau bước đọc. Chỉ đề nghị xác nhận;
            // tuyệt đối không đọc phân công mới rồi tự chuyển hoặc thay snapshot của lệnh chuyển.
            if (result.Status == UserRepository.TechnicianAssignmentStatus.AssignmentConflict
                && result.CurrentGreenhouseId is int otherHouse && otherHouse != greenhouseId)
            {
                if (expectedCurrentGreenhouseId.HasValue && otherHouse != expectedCurrentGreenhouseId)
                    return AssignmentConflict();
                return TransferConfirmation(otherHouse);
            }
            return MapAssignment(result);
        }, cancellationToken, greenhouseId);
    }

    /// <summary>
    /// Lệnh chuyển rõ ràng, chỉ gọi sau khi người dùng xác nhận RequiresConfirmation.
    /// Truyền nguyên PreviousGreenhouseId đã hiển thị; Repository so sánh lại dưới khóa.
    /// Không chấp nhận expected NULL và không thay expected bằng giá trị vừa đọc từ DB.
    /// </summary>
    public Task<Result<AssignmentOutcome>> TransferTechnicianAsync(
        int technicianId, int expectedGreenhouseId, int newGreenhouseId,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(Permission.ManageGreenhouses, async (actorId, ct) =>
        {
            if (technicianId <= 0 || expectedGreenhouseId <= 0)
                return Result<AssignmentOutcome>.Failure(ResultErrorKind.Validation, "Mã kỹ thuật viên hoặc nhà kính nguồn không hợp lệ.");
            if (await gardens.GetByIdAsync(actorId, newGreenhouseId, ct).ConfigureAwait(false) is null)
                return GardenNotFound<AssignmentOutcome>();
            if (await gardens.GetByIdAsync(actorId, expectedGreenhouseId, ct).ConfigureAwait(false) is null)
                return GardenNotFound<AssignmentOutcome>();
            UserAssignmentInfo? technician = await users.GetUserAssignmentInfoAsync(technicianId, ct).ConfigureAwait(false);
            Result? technicianError = ValidateTechnician(technician, requireActive: true);
            if (technicianError is not null)
                return Result<AssignmentOutcome>.Failure(technicianError.ErrorKind, technicianError.Message);
            if (technician!.NhaKinhID != expectedGreenhouseId) return AssignmentConflict();
            UserRepository.TechnicianAssignmentResult result = await users.TransferTechnicianAsync(
                actorId, technicianId, expectedGreenhouseId, newGreenhouseId, ct).ConfigureAwait(false);
            return MapAssignment(result);
        }, cancellationToken, newGreenhouseId);
    }

    public Task<Result<AssignmentOutcome>> UnassignTechnicianAsync(
        int greenhouseId, int technicianId, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(Permission.ManageGreenhouses, async (actorId, ct) =>
        {
            if (technicianId <= 0)
                return Result<AssignmentOutcome>.Failure(ResultErrorKind.Validation, "Mã kỹ thuật viên không hợp lệ.");
            if (await gardens.GetByIdAsync(actorId, greenhouseId, ct).ConfigureAwait(false) is null)
                return GardenNotFound<AssignmentOutcome>();
            UserAssignmentInfo? technician = await users.GetUserAssignmentInfoAsync(technicianId, ct).ConfigureAwait(false);
            // Repository cho phép dọn phân công của KTV ngừng hoạt động; Service giữ đúng quy tắc đó.
            Result? technicianError = ValidateTechnician(technician, requireActive: false);
            if (technicianError is not null)
                return Result<AssignmentOutcome>.Failure(technicianError.ErrorKind, technicianError.Message);
            if (technician!.NhaKinhID != greenhouseId) return AssignmentConflict();
            UserRepository.TechnicianAssignmentResult result = await users.UnassignTechnicianAsync(
                actorId, technicianId, greenhouseId, ct).ConfigureAwait(false);
            return MapAssignment(result);
        }, cancellationToken, greenhouseId);
    }

    private async Task<Result<T>> ExecuteAsync<T>(Permission permission,
        Func<int, CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken,
        int? greenhouseId = null)
    {
        User? sessionUser = AppSession.CurrentUser;
        if (sessionUser is null) return Result<T>.Failure(ResultErrorKind.Unauthorized, "Bạn chưa đăng nhập.");
        if (sessionUser.NguoiDungID <= 0)
            return Result<T>.Failure(ResultErrorKind.Unauthorized, "Phiên đăng nhập không hợp lệ. Vui lòng đăng nhập lại.");
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            UserAssignmentInfo? current = await users.GetUserAssignmentInfoAsync(
                sessionUser.NguoiDungID, cancellationToken).ConfigureAwait(false);
            if (!ReferenceEquals(AppSession.CurrentUser, sessionUser)) return SessionChanged<T>();
            if (current is null)
                return Result<T>.Failure(ResultErrorKind.Unauthorized, "Tài khoản không còn tồn tại. Vui lòng đăng nhập lại.");
            if (!current.TrangThai)
                return Result<T>.Failure(ResultErrorKind.AccountLocked, "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.");
            var freshUser = new User
            {
                NguoiDungID = current.NguoiDungID,
                VaiTro = current.VaiTro,
                TrangThai = current.TrangThai,
                NhaKinhID = current.NhaKinhID
            };
            if (!AuthorizationService.HasPermission(freshUser, permission))
                return Result<T>.Failure(ResultErrorKind.Unauthorized, "Bạn không có quyền thực hiện thao tác này.");
            if (current.VaiTro == RoleEnum.Technician && !current.NhaKinhID.HasValue)
                return Result<T>.Failure(ResultErrorKind.GreenhouseNotAssigned, "Bạn chưa được phân công nhà kính.");
            if (greenhouseId.HasValue)
            {
                if (greenhouseId.Value <= 0)
                    return Result<T>.Failure(ResultErrorKind.Validation, "Mã nhà kính không hợp lệ.");
                if (!AuthorizationService.CanAccessGreenhouse(freshUser, greenhouseId.Value))
                    return Result<T>.Failure(ResultErrorKind.Unauthorized,
                        "Bạn không có quyền truy cập nhà kính này.");
            }

            // Repository lấy/khóa dữ liệu actor lần nữa, tránh phân công đổi giữa kiểm tra và truy vấn.
            Result<T> result = await operation(current.NguoiDungID, cancellationToken).ConfigureAwait(false);
            return ReferenceEquals(AppSession.CurrentUser, sessionUser) ? result : SessionChanged<T>();
        }
        catch (OperationCanceledException) { throw; }
        catch (UnauthorizedAccessException)
        {
            return Result<T>.Failure(ResultErrorKind.Unauthorized,
                "Quyền hoặc phân công đã thay đổi. Hãy làm mới dữ liệu hoặc đăng nhập lại.");
        }
        catch (InvalidRoleException)
        {
            return Result<T>.Failure(ResultErrorKind.InvalidRole, "Vai trò tài khoản không hợp lệ.");
        }
        catch (KeyNotFoundException)
        {
            return GardenNotFound<T>();
        }
        catch (DatabaseConfigurationException ex)
        {
            LogSafe(ex);
            return Result<T>.Failure(ResultErrorKind.Configuration, "Cấu hình kết nối database không hợp lệ.");
        }
        catch (PostgresException ex)
        {
            LogSafe(ex);
            return ex.SqlState switch
            {
                "23505" => Result<T>.Failure(ResultErrorKind.Validation, "Dữ liệu trùng với bản ghi đã có. Hãy kiểm tra lại thông tin."),
                "23503" => Result<T>.Failure(ResultErrorKind.Validation, "Dữ liệu liên quan đã thay đổi. Hãy làm mới danh sách."),
                "23502" when ex.TableName == "NhaKinh" && ex.ColumnName == "AdminID" =>
                    Result<T>.Failure(ResultErrorKind.Validation, "Schema hiện tại yêu cầu chọn người quản lý nhà kính."),
                "23502" or "23514" => Result<T>.Failure(ResultErrorKind.Validation, "Dữ liệu không đáp ứng ràng buộc của database."),
                "22001" => Result<T>.Failure(ResultErrorKind.Validation,
                    "Một trường văn bản vượt quá độ dài cho phép của database. Vui lòng rút ngắn nội dung."),
                "42P01" or "42703" or "0A000" => Result<T>.Failure(ResultErrorKind.DatabaseError, DescribeSchemaError(ex)),
                "40P01" or "40001" => Result<T>.Failure(ResultErrorKind.DatabaseUnavailable,
                    "Có thao tác đồng thời. Hãy làm mới dữ liệu và thử lại."),
                _ => Result<T>.Failure(ResultErrorKind.DatabaseError, "Không thể xử lý dữ liệu nhà kính. Vui lòng kiểm tra database.")
            };
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException or IOException)
        {
            LogSafe(ex);
            return Result<T>.Failure(ResultErrorKind.DatabaseUnavailable, "Không kết nối được database. Vui lòng thử lại.");
        }
        catch (ArgumentException)
        {
            return Result<T>.Failure(ResultErrorKind.Validation, "Dữ liệu nhập không hợp lệ.");
        }
        catch (Exception ex)
        {
            LogSafe(ex);
            return Result<T>.Failure(ResultErrorKind.Unexpected, "Không thể hoàn tất thao tác. Hãy làm mới để kiểm tra kết quả.");
        }
    }

    private static Result<T> SessionChanged<T>() => Result<T>.Failure(ResultErrorKind.Unauthorized,
        "Phiên đăng nhập đã thay đổi. Hãy đăng nhập lại và làm mới để kiểm tra kết quả thao tác.");

    private static Result<T> GardenNotFound<T>() => Result<T>.Failure(ResultErrorKind.Validation,
        "Nhà kính không còn tồn tại. Hãy làm mới danh sách.");

    private static Result<AssignmentOutcome> AssignmentConflict() =>
        Result<AssignmentOutcome>.Failure(ResultErrorKind.Validation,
            "Phân công đã thay đổi. Hãy tải lại danh sách trước khi thao tác.");

    private static Result<AssignmentOutcome> TransferConfirmation(int currentGreenhouseId) =>
        Result<AssignmentOutcome>.Success(
            // 0 là giá trị mặc định của DTO, chưa có API để đo số việc tại bước xem trước.
            // Không dùng giá trị này để kết luận có thể chuyển; Repository kiểm tra khi xác nhận.
            new AssignmentOutcome(AssignmentOutcomeKind.RequiresConfirmation, currentGreenhouseId, 0),
            "Kỹ thuật viên đang thuộc nhà kính khác. Cần xác nhận chuyển; phân công chưa thay đổi. " +
            "Công việc đang dở sẽ được kiểm tra khi thực hiện lệnh chuyển.");

    private async Task<Result?> ValidateManagerAsync(int? managerId, CancellationToken cancellationToken)
    {
        // GardenInput/NhaKinh cho phép NULL. Không tự chọn một Admin khác thay cho NULL.
        // Repository chưa cung cấp metadata nullable; nếu DB khác hợp đồng, lỗi NOT NULL được ánh xạ ở ExecuteAsync.
        if (!managerId.HasValue) return null;
        UserAssignmentInfo? manager = await users.GetUserAssignmentInfoAsync(managerId.Value, cancellationToken).ConfigureAwait(false);
        if (manager is null) return Result.Failure("Người quản lý được chọn không còn tồn tại.");
        if (manager.VaiTro != RoleEnum.Admin) return Result.Failure("Người quản lý phải là tài khoản Admin.");
        if (!manager.TrangThai) return Result.Failure("Người quản lý đang bị khóa hoặc ngừng hoạt động.");
        return null;
    }

    private static Result? ValidateTechnician(UserAssignmentInfo? technician, bool requireActive)
    {
        if (technician is null) return Result.Failure("Kỹ thuật viên không còn tồn tại.");
        if (technician.VaiTro != RoleEnum.Technician) return Result.Failure("Tài khoản được chọn không phải kỹ thuật viên.");
        if (requireActive && !technician.TrangThai)
            return Result.Failure("Kỹ thuật viên đang bị khóa hoặc ngừng hoạt động.");
        return null;
    }

    private static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool TryNormalizeInput(GardenInput? input, out GardenInput normalized, out string error)
    {
        normalized = new GardenInput();
        error = string.Empty;
        if (input is null || string.IsNullOrWhiteSpace(input.TenNhaKinh))
        {
            error = "Vui lòng nhập tên nhà kính.";
            return false;
        }
        if (input.AdminID is <= 0)
        {
            error = "Mã người quản lý không hợp lệ.";
            return false;
        }
        normalized = new GardenInput
        {
            TenNhaKinh = input.TenNhaKinh.Trim(),
            ViTri = NormalizeOptionalText(input.ViTri),
            AdminID = input.AdminID
        };
        return true;
    }

    private static Result<int> MapGardenWrite(GardenRepository.GardenWriteResult result, string successMessage) =>
        result.Status switch
        {
            GardenRepository.GardenWriteStatus.Success when result.GreenhouseId is int id && id > 0 => Result<int>.Success(id, successMessage),
            GardenRepository.GardenWriteStatus.NotFound => Result<int>.Failure(ResultErrorKind.Validation, "Nhà kính không còn tồn tại."),
            GardenRepository.GardenWriteStatus.DuplicateName => Result<int>.Failure(ResultErrorKind.Validation, "Tên nhà kính đã tồn tại."),
            GardenRepository.GardenWriteStatus.InvalidManager => Result<int>.Failure(ResultErrorKind.Validation,
                "Người quản lý mới phải là tài khoản Admin đang hoạt động."),
            _ => Result<int>.Failure(ResultErrorKind.DatabaseError, "Database không trả về kết quả lưu hợp lệ.")
        };

    private static Result<AssignmentOutcome> MapAssignment(UserRepository.TechnicianAssignmentResult result)
    {
        if (!result.IsSuccess)
        {
            string message = result.Status switch
            {
                UserRepository.TechnicianAssignmentStatus.TechnicianNotFound => "Kỹ thuật viên không còn tồn tại.",
                UserRepository.TechnicianAssignmentStatus.GreenhouseNotFound => "Nhà kính đích không còn tồn tại.",
                UserRepository.TechnicianAssignmentStatus.InvalidTechnician => "Tài khoản được chọn không phải kỹ thuật viên.",
                UserRepository.TechnicianAssignmentStatus.TechnicianInactive => "Kỹ thuật viên đang bị khóa hoặc ngừng hoạt động.",
                UserRepository.TechnicianAssignmentStatus.AssignmentConflict => "Phân công đã thay đổi. Hãy tải lại danh sách trước khi thao tác.",
                UserRepository.TechnicianAssignmentStatus.UnassignmentNotSupported => "Schema hiện tại không cho phép kỹ thuật viên chưa có nhà kính.",
                UserRepository.TechnicianAssignmentStatus.OpenTasksPending => "Kỹ thuật viên còn " + result.OpenTaskCount
                    + " công việc chưa kết thúc ở nhà kính cũ. Hãy xử lý bàn giao trong chức năng công việc trước.",
                _ => "Không thể thay đổi phân công."
            };
            return Result<AssignmentOutcome>.Failure(ResultErrorKind.Validation, message);
        }
        AssignmentOutcomeKind kind;
        string successMessage;
        switch (result.Change)
        {
            case UserRepository.TechnicianAssignmentChange.Assigned:
                kind = AssignmentOutcomeKind.Assigned; successMessage = "Đã phân công kỹ thuật viên."; break;
            case UserRepository.TechnicianAssignmentChange.Transferred:
                kind = AssignmentOutcomeKind.Transferred; successMessage = "Đã chuyển kỹ thuật viên sang nhà kính mới."; break;
            case UserRepository.TechnicianAssignmentChange.Unassigned:
                kind = AssignmentOutcomeKind.Unassigned; successMessage = "Đã gỡ phân công kỹ thuật viên."; break;
            case UserRepository.TechnicianAssignmentChange.AlreadyAssigned:
                kind = AssignmentOutcomeKind.AlreadyAssigned; successMessage = "Kỹ thuật viên đã thuộc nhà kính này."; break;
            default:
                return Result<AssignmentOutcome>.Failure(ResultErrorKind.DatabaseError, "Kết quả phân công không hợp lệ.");
        }
        return Result<AssignmentOutcome>.Success(new AssignmentOutcome(kind, result.PreviousGreenhouseId, result.OpenTaskCount), successMessage);
    }

    private static string DescribeSchemaError(PostgresException exception)
    {
        // Chỉ xuất tên bảng cố định đã biết; không chuyển MessageText/Detail/SQL ra UI.
        string[] knownTables = { "NhaKinh", "NguoiDung", "MuaVu", "CayTrong", "ThietBi", "CongViec", "CamBien" };
        var names = new List<string>();
        foreach (string table in knownTables)
        {
            if (exception.TableName == table
                || exception.MessageText.Contains("public.\"" + table + "\"", StringComparison.Ordinal)
                || exception.MessageText.Contains("public." + table + "\"", StringComparison.Ordinal)
                || exception.MessageText.Contains("public." + table + ".", StringComparison.Ordinal)
                || exception.MessageText.Contains("public." + table + " ", StringComparison.Ordinal))
                names.Add(table);
        }
        string subject = names.Count == 0 ? "thông tin nhà kính" : string.Join(", ", names);
        if (exception.SqlState == "42P01") return "Database thiếu bảng phục vụ " + subject + ". Chức năng chưa được triển khai đầy đủ.";
        if (exception.SqlState == "42703")
        {
            string[] knownColumns = { "NhaKinhID", "TenNhaKinh", "ViTri", "AdminID", "NguoiDungID", "HoTen", "VaiTro", "TrangThai",
                "MuaVuID", "CayTrongID", "TenCay", "NgayBatDau", "NgayKetThuc", "ThietBiID", "TenThietBi", "LoaiThietBi",
                "ViTriLapDat", "MaArduino", "TrangThaiKetNoi", "CongViecID", "TieuDe", "NguoiTaoID", "NguoiNhanID",
                "NgayGiao", "HanHoanThanh", "TrangThaiDuyet" };
            var columns = new List<string>();
            foreach (string column in knownColumns)
            {
                if (exception.ColumnName == column
                    || exception.MessageText.Contains("\"" + column + "\"", StringComparison.Ordinal)
                    || (exception.MessageText.StartsWith("Thiếu cột trong public.", StringComparison.Ordinal)
                        && exception.MessageText.Contains(column, StringComparison.Ordinal)))
                    columns.Add(column);
            }
            string detail = columns.Count == 0 ? "cột bắt buộc" : "cột " + string.Join(", ", columns);
            return "Database thiếu " + detail + " cho " + subject + ". Vui lòng kiểm tra schema.";
        }
        if (exception.MessageText.StartsWith("Có bảng public.CamBien riêng", StringComparison.Ordinal))
            return "Chưa có DTO và hợp đồng đọc cảm biến từ bảng CamBien riêng.";
        return "Quan hệ hoặc kiểu dữ liệu của " + subject + " chưa đáp ứng hợp đồng Repository/DTO. Vui lòng kiểm tra schema.";
    }

    private static IReadOnlyList<TechnicianOption> ToTechnicianOptions(
        IReadOnlyList<UserRepository.TechnicianAssignmentItem> data)
    {
        var items = new List<TechnicianOption>(data.Count);
        foreach (UserRepository.TechnicianAssignmentItem item in data)
            items.Add(new TechnicianOption
            {
                NguoiDungID = item.NguoiDungID,
                HoTen = item.HoTen,
                VaiTro = item.VaiTro,
                TrangThai = item.TrangThai,
                NhaKinhID = item.NhaKinhID,
                TenNhaKinh = item.TenNhaKinh
            });
        return items.AsReadOnly();
    }

    private static void LogSafe(Exception exception)
    {
        // Không log Message/SQL/connection string hoặc toàn bộ exception vì có thể chứa dữ liệu riêng.
        string code = exception is PostgresException postgres ? postgres.SqlState : "-";
        Trace.TraceError("GardenService: type={0}; SQLSTATE={1}", exception.GetType().Name, code);
    }
}
