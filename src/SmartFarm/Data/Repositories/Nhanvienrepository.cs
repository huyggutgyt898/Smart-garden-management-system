using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Garden.Models;

namespace SmartFarm.Data.Repositories;

/// <summary>
/// Dữ liệu quản trị nhân viên trên public."NguoiDung"; không thay thế UserRepository của Auth.
/// Service truyền actingUserId lấy từ phiên đăng nhập, không lấy vai trò/quyền từ UI.
/// Không đọc hash ra DTO, không đổi mật khẩu hoặc viết lại nghiệp vụ phân công.
/// Lỗi kết nối/SQL được ném về Service; chỉ lỗi nghiệp vụ ghi trả EmployeeWriteResult.
/// </summary>
public sealed class NhanVienRepository
{
    private readonly UserRepository users;

    private const string EmployeeColumns = @"
        u.ma_nguoi_dung::integer AS ""NguoiDungID"", u.ho_va_ten AS ""HoTen"", u.ten_dang_nhap AS ""TenDangNhap"", u.email AS ""Email"",
        u.so_dien_thoai AS ""SoDienThoai"", u.vai_tro::text AS ""VaiTro"", (u.trang_thai = 'hoat_dong') AS ""TrangThai"",
        u.ma_nha_kinh::integer AS ""NhaKinhID"", g.ten_nha_kinh AS ""TenNhaKinh""";

    private const string EmployeeFrom = @"
        FROM public.nguoi_dung AS u
        LEFT JOIN public.nha_kinh AS g ON g.ma_nha_kinh = u.ma_nha_kinh";

    private const string EmployeeFilter = @"
        WHERE (@keyword IS NULL
               OR u.ho_va_ten ILIKE @keyword OR u.ten_dang_nhap ILIKE @keyword
               OR u.email ILIKE @keyword OR u.so_dien_thoai ILIKE @keyword
               OR g.ten_nha_kinh ILIKE @keyword)
          AND (@roles IS NULL OR u.vai_tro::text = ANY(@roles))
          AND (@active IS NULL OR (u.trang_thai = 'hoat_dong') = @active)
          AND (@greenhouseId IS NULL OR u.ma_nha_kinh = @greenhouseId
               OR EXISTS (SELECT 1 FROM public.nha_kinh AS managed
                          WHERE managed.ma_nha_kinh = @greenhouseId
                            AND managed.ma_quan_tri_vien = u.ma_nguoi_dung))
          AND (@assigned IS NULL
               OR (u.vai_tro::text = ANY(@technicianRoles)
                   AND (u.ma_nha_kinh IS NOT NULL) = @assigned))
          AND (
                (@onlyUnassignedTechnicians
                 AND u.vai_tro::text = ANY(@technicianRoles)
                 AND u.ma_nha_kinh IS NULL)
                OR
                (NOT @onlyUnassignedTechnicians
                 AND (NOT @managerScope OR (
                     u.vai_tro::text = ANY(@technicianRoles)
                     AND u.ma_nha_kinh = @managerGreenhouseId)))
              )";

    public NhanVienRepository() : this(new UserRepository()) { }

    public NhanVienRepository(UserRepository users)
    {
        this.users = users ?? throw new ArgumentNullException(nameof(users));
    }

    /// <summary>
    /// Danh sách và tổng số dùng cùng snapshot. Admin được gắn nhà kính chỉ thấy KTV
    /// có NguoiDung.NhaKinhID trùng nhà kính trong hồ sơ Admin.
    /// </summary>
    public async Task<EmployeePage> GetEmployeePageAsync(
        int actingUserId, EmployeeQuery query, CancellationToken cancellationToken = default)
    {
        ValidateId(actingUserId, nameof(actingUserId));
        ValidateQuery(query);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await RequireAccessAsync(
            connection, transaction, actingUserId, Permission.ManageMembers, cancellationToken).ConfigureAwait(false);

        string[]? roles = query.VaiTro.HasValue
            ? await GetRoleLabelsAsync(connection, transaction, query.VaiTro.Value, cancellationToken).ConfigureAwait(false)
            : null;
        bool managerScope = actor.NhaKinhID.HasValue && !query.OnlyUnassignedTechnicians;
        string[] technicianRoles = query.DaPhanCong.HasValue || managerScope || query.OnlyUnassignedTechnicians
            ? await GetRoleLabelsAsync(connection, transaction, RoleEnum.Technician, cancellationToken).ConfigureAwait(false)
            : Array.Empty<string>();
        long total;
        await using (var count = new NpgsqlCommand("SELECT COUNT(*)" + EmployeeFrom + EmployeeFilter + ";", connection, transaction))
        {
            AddFilterParameters(count, query, roles, technicianRoles, actor.NhaKinhID, managerScope);
            object? value = await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            total = value is long number ? number : throw new InvalidOperationException("Database không trả về tổng số nhân viên hợp lệ.");
        }

        var items = new List<EmployeeListItem>();
        string sql = "SELECT " + EmployeeColumns + EmployeeFrom + EmployeeFilter + @"
            ORDER BY u.ho_va_ten, u.ma_nguoi_dung
            LIMIT @limit OFFSET @offset;";
        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            AddFilterParameters(command, query, roles, technicianRoles, actor.NhaKinhID, managerScope);
            AddParameter(command, "limit", NpgsqlDbType.Integer, query.PageSize);
            AddParameter(command, "offset", NpgsqlDbType.Bigint, ((long)query.PageNumber - 1) * query.PageSize);
            await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) items.Add(ReadEmployee(reader));
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new EmployeePage
        {
            Items = items.AsReadOnly(),
            TotalCount = total,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize
        };
    }

    /// <summary>NULL chỉ có nghĩa nhân viên không tồn tại; lỗi truy vấn không bị đổi thành NULL.</summary>
    public async Task<EmployeeDetail?> GetEmployeeDetailAsync(
        int actingUserId, int employeeId, CancellationToken cancellationToken = default)
    {
        ValidateIds(actingUserId, employeeId);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await RequireAccessAsync(
            connection, transaction, actingUserId, Permission.ManageMembers, cancellationToken).ConfigureAwait(false);
        EmployeeListItem? employee = await ReadEmployeeAsync(connection, transaction, employeeId, false, cancellationToken).ConfigureAwait(false);
        if (employee is null)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        if (!AuthorizationService.CanManageEmployeeInScope(
            actor.VaiTro, actor.TrangThai, actor.NhaKinhID, employee.VaiTro, employee.NhaKinhID))
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        IReadOnlyList<GardenDto> managed = await ReadManagedGreenhousesAsync(connection, transaction, employeeId, cancellationToken).ConfigureAwait(false);
        var detail = new EmployeeDetail
        {
            NguoiDungID = employee.NguoiDungID,
            HoTen = employee.HoTen,
            TenDangNhap = employee.TenDangNhap,
            Email = employee.Email,
            SoDienThoai = employee.SoDienThoai,
            VaiTro = employee.VaiTro,
            TrangThai = employee.TrangThai,
            NhaKinhID = employee.NhaKinhID,
            TenNhaKinh = employee.TenNhaKinh,
            PhanCongNhaKinh = employee.VaiTro == RoleEnum.Technician && employee.NhaKinhID.HasValue
                ? new TechnicianOption
                {
                    NguoiDungID = employee.NguoiDungID,
                    HoTen = employee.HoTen,
                    VaiTro = employee.VaiTro,
                    TrangThai = employee.TrangThai,
                    NhaKinhID = employee.NhaKinhID,
                    TenNhaKinh = employee.TenNhaKinh
                }
                : null,
            NhaKinhQuanLy = managed
        };
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return detail;
    }

    /// <summary>Kiểm tra sơ bộ dùng đúng truy vấn LOWER của Auth; Service kiểm tra quyền trước khi gọi.</summary>
    public Task<bool> UsernameExistsAsync(string username, CancellationToken cancellationToken = default) =>
        users.UsernameExistsAsync(RequiredText(username, nameof(username)), cancellationToken);

    /// <summary>
    /// Không loại trừ ID: dùng UserRepository. Khi sửa: truy vấn riêng loại trừ đúng nhân viên;
    /// kết quả kiểm tra sơ bộ không thay thế kiểm tra lại bên trong transaction ghi.
    /// </summary>
    public async Task<bool> EmailExistsAsync(
        string email, int? excludeEmployeeId = null, CancellationToken cancellationToken = default)
    {
        email = RequiredText(email, nameof(email));
        if (!excludeEmployeeId.HasValue)
            return await users.EmailExistsAsync(email, cancellationToken).ConfigureAwait(false);
        ValidateId(excludeEmployeeId.Value, nameof(excludeEmployeeId));
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        EmployeeWriteStatus status = await GetDuplicateStatusAsync(
            connection, null, null, email, excludeEmployeeId, cancellationToken).ConfigureAwait(false);
        return status == EmployeeWriteStatus.DuplicateEmail;
    }

    /// <summary>
    /// Nhận hash đã được Service tạo bằng PasswordHasher, không nhận EmployeeCreateRequest chứa mật khẩu rõ.
    /// Luôn tạo KTV (không có tham số vai trò). Không dùng InsertTechnicianAsync vì phương thức Auth đó
    /// thiếu điện thoại/trạng thái và không nhận transaction bên ngoài.
    /// NhaKinhID luôn NULL; gán sau bằng GardenService.
    /// </summary>
    public async Task<EmployeeWriteResult> CreateEmployeeAsync(
        int actingUserId, string fullName, string username, string email, string? phone,
        bool isActive, string passwordHash, CancellationToken cancellationToken = default)
    {
        ValidateId(actingUserId, nameof(actingUserId));
        fullName = RequiredText(fullName, nameof(fullName));
        username = RequiredText(username, nameof(username));
        email = RequiredText(email, nameof(email));
        phone = OptionalText(phone);
        ValidatePasswordHash(passwordHash);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await LockEmployeeWritesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ManageMembers, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ManageAccounts, cancellationToken).ConfigureAwait(false);
        EmployeeWriteStatus duplicate = await GetDuplicateStatusAsync(
            connection, transaction, username, email, null, cancellationToken).ConfigureAwait(false);
        if (duplicate != EmployeeWriteStatus.None) return new(duplicate);
        string roleLabel = (await GetRoleLabelsAsync(connection, transaction, RoleEnum.Technician, cancellationToken).ConfigureAwait(false))[0];
        const string sql = @"
            INSERT INTO public.nguoi_dung
                (ho_va_ten, ten_dang_nhap, email, so_dien_thoai, vai_tro,
                 trang_thai, mat_khau_hash, ma_nha_kinh)
            VALUES (@name, @username, @email, @phone, @role, @activeStatus, @hash, NULL)
            RETURNING ma_nguoi_dung::integer;";
        try
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            AddParameter(command, "name", NpgsqlDbType.Varchar, fullName);
            AddParameter(command, "username", NpgsqlDbType.Varchar, username);
            AddParameter(command, "email", NpgsqlDbType.Varchar, email);
            AddParameter(command, "phone", NpgsqlDbType.Varchar, phone);
            AddParameter(command, "role", NpgsqlDbType.Unknown, roleLabel);
            AddParameter(command, "activeStatus", NpgsqlDbType.Varchar, isActive ? "hoat_dong" : "tam_khoa");
            AddParameter(command, "hash", NpgsqlDbType.Varchar, passwordHash);
            object? value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            int id = value is int generatedId && generatedId > 0
                ? generatedId : throw new InvalidOperationException("Database không trả về mã nhân viên mới.");
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new(EmployeeWriteStatus.Success, id);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            EmployeeWriteStatus? status = await ClassifyUniqueViolationAsync(connection, exception, cancellationToken).ConfigureAwait(false);
            if (status.HasValue) return new(status.Value);
            throw;
        }
    }

    /// <summary>Chỉ sửa HoTen, Email, SoDienThoai; snapshot cũ trả Conflict, không ghi đè.</summary>
    public async Task<EmployeeWriteResult> UpdateEmployeeAsync(
        int actingUserId, int employeeId, EmployeeUpdateRequest input, EmployeeSnapshot expected,
        CancellationToken cancellationToken = default)
    {
        ValidateIds(actingUserId, employeeId);
        ArgumentNullException.ThrowIfNull(input);
        ValidateSnapshot(expected, employeeId);
        string name = RequiredText(input.HoTen, nameof(input.HoTen));
        string email = RequiredText(input.Email, nameof(input.Email));
        string? phone = OptionalText(input.SoDienThoai);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await LockEmployeeWritesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await RequireAccessAsync(
            connection, transaction, actingUserId, Permission.ManageMembers, cancellationToken).ConfigureAwait(false);
        EmployeeListItem? current = await ReadEmployeeAsync(connection, transaction, employeeId, true, cancellationToken).ConfigureAwait(false);
        if (current is null) return new(EmployeeWriteStatus.NotFound, employeeId);
        if (!AuthorizationService.CanManageEmployeeInScope(
            actor.VaiTro, actor.TrangThai, actor.NhaKinhID, current.VaiTro, current.NhaKinhID))
            return new(EmployeeWriteStatus.NotFound, employeeId);
        if (!MatchesSnapshot(current, expected)) return new(EmployeeWriteStatus.Conflict, employeeId);
        EmployeeWriteStatus duplicate = await GetDuplicateStatusAsync(
            connection, transaction, null, email, employeeId, cancellationToken).ConfigureAwait(false);
        if (duplicate != EmployeeWriteStatus.None) return new(duplicate, employeeId);
        const string sql = @"
            UPDATE public.nguoi_dung
            SET ho_va_ten = @name, email = @email, so_dien_thoai = @phone
            WHERE ma_nguoi_dung = @id;";
        try
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            AddParameter(command, "id", NpgsqlDbType.Integer, employeeId);
            AddParameter(command, "name", NpgsqlDbType.Varchar, name);
            AddParameter(command, "email", NpgsqlDbType.Varchar, email);
            AddParameter(command, "phone", NpgsqlDbType.Varchar, phone);
            int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            if (affected != 1) return new(EmployeeWriteStatus.Conflict, employeeId);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new(EmployeeWriteStatus.Success, employeeId);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            EmployeeWriteStatus? status = await ClassifyUniqueViolationAsync(connection, exception, cancellationToken).ConfigureAwait(false);
            if (status.HasValue) return new(status.Value, employeeId);
            throw;
        }
    }

    /// <summary>Khóa/mở tài khoản; không gỡ phân công, không sửa lịch sử hay mật khẩu.</summary>
    public async Task<EmployeeWriteResult> SetEmployeeActiveAsync(
        int actingUserId, int employeeId, bool isActive, EmployeeSnapshot expected,
        CancellationToken cancellationToken = default)
    {
        ValidateIds(actingUserId, employeeId);
        ValidateSnapshot(expected, employeeId);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await LockEmployeeWritesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await RequireAccessAsync(
            connection, transaction, actingUserId, Permission.ManageAccounts, cancellationToken).ConfigureAwait(false);
        EmployeeListItem? current = await ReadEmployeeAsync(connection, transaction, employeeId, true, cancellationToken).ConfigureAwait(false);
        if (current is null) return new(EmployeeWriteStatus.NotFound, employeeId);
        if (!AuthorizationService.CanManageEmployeeInScope(
            actor.VaiTro, actor.TrangThai, actor.NhaKinhID, current.VaiTro, current.NhaKinhID))
            return new(EmployeeWriteStatus.NotFound, employeeId);
        if (!MatchesSnapshot(current, expected)) return new(EmployeeWriteStatus.Conflict, employeeId);
        if (current.TrangThai == isActive)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new(EmployeeWriteStatus.Success, employeeId);
        }
        if (!isActive)
        {
            if (employeeId == actingUserId) return new(EmployeeWriteStatus.ProtectedAdmin, employeeId);
            if (current.VaiTro == RoleEnum.Admin)
            {
                if (current.TrangThai &&
                    await CountActiveAdminsAsync(connection, transaction, employeeId, cancellationToken).ConfigureAwait(false) == 0)
                    return new(EmployeeWriteStatus.ProtectedAdmin, employeeId);
                if ((await ReadManagedGreenhousesAsync(connection, transaction, employeeId, cancellationToken).ConfigureAwait(false)).Count > 0)
                    return new(EmployeeWriteStatus.ManagerHandoverRequired, employeeId);
            }
        }
        const string sql = @"UPDATE public.nguoi_dung SET trang_thai = @activeStatus WHERE ma_nguoi_dung = @id;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddParameter(command, "activeStatus", NpgsqlDbType.Varchar, isActive ? "hoat_dong" : "tam_khoa");
        AddParameter(command, "id", NpgsqlDbType.Integer, employeeId);
        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (affected != 1) return new(EmployeeWriteStatus.Conflict, employeeId);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new(EmployeeWriteStatus.Success, employeeId);
    }

    /// <summary>Đổi vai trò dưới cùng khóa với khóa tài khoản; không sửa phân công/lịch sử/mật khẩu.</summary>
    public async Task<EmployeeWriteResult> ChangeEmployeeRoleAsync(
        int actingUserId, int employeeId, RoleEnum newRole, EmployeeSnapshot expected,
        CancellationToken cancellationToken = default)
    {
        ValidateIds(actingUserId, employeeId);
        ValidateRole(newRole);
        ValidateSnapshot(expected, employeeId);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await LockEmployeeWritesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.AssignRoles, cancellationToken).ConfigureAwait(false);
        EmployeeListItem? current = await ReadEmployeeAsync(connection, transaction, employeeId, true, cancellationToken).ConfigureAwait(false);
        if (current is null) return new(EmployeeWriteStatus.NotFound, employeeId);
        if (!MatchesSnapshot(current, expected)) return new(EmployeeWriteStatus.Conflict, employeeId);
        if (current.VaiTro == newRole)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new(EmployeeWriteStatus.Success, employeeId);
        }
        if (current.VaiTro == RoleEnum.Admin)
        {
            if (employeeId == actingUserId || (current.TrangThai &&
                await CountActiveAdminsAsync(connection, transaction, employeeId, cancellationToken).ConfigureAwait(false) == 0))
                return new(EmployeeWriteStatus.ProtectedAdmin, employeeId);
            if ((await ReadManagedGreenhousesAsync(connection, transaction, employeeId, cancellationToken).ConfigureAwait(false)).Count > 0)
                return new(EmployeeWriteStatus.ManagerHandoverRequired, employeeId);
        }
        // Không âm thầm xóa quan hệ phân công. Gỡ qua GardenService để kiểm tra việc dở và giữ lịch sử.
        if (current.NhaKinhID.HasValue)
            return new(EmployeeWriteStatus.AssignmentHandoverRequired, employeeId);
        string roleLabel = (await GetRoleLabelsAsync(connection, transaction, newRole, cancellationToken).ConfigureAwait(false))[0];
        await using var command = new NpgsqlCommand(
            @"UPDATE public.nguoi_dung SET vai_tro = @role WHERE ma_nguoi_dung = @id;", connection, transaction);
        AddParameter(command, "role", NpgsqlDbType.Unknown, roleLabel);
        AddParameter(command, "id", NpgsqlDbType.Integer, employeeId);
        if (await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) != 1)
            return new(EmployeeWriteStatus.Conflict, employeeId);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new(EmployeeWriteStatus.Success, employeeId);
    }

    /// <summary>
    /// Chỉ xóa KTV đã gỡ phân công và không còn bản ghi nào tham chiếu (công việc, nhật ký,
    /// cảnh báo, yêu cầu AI, quản lý nhà kính). Có tham chiếu thì trả ReferencedData: khi đó chỉ khóa tài khoản.
    /// Không xóa dây chuyền. Khóa ngoại của database là lớp chặn cuối cùng.
    /// </summary>
    public async Task<EmployeeWriteResult> DeleteEmployeeAsync(
        int actingUserId, int employeeId, EmployeeSnapshot expected,
        CancellationToken cancellationToken = default)
    {
        ValidateIds(actingUserId, employeeId);
        ValidateSnapshot(expected, employeeId);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await LockEmployeeWritesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ManageMembers, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ManageAccounts, cancellationToken).ConfigureAwait(false);
        EmployeeListItem? current = await ReadEmployeeAsync(connection, transaction, employeeId, true, cancellationToken).ConfigureAwait(false);
        if (current is null) return new(EmployeeWriteStatus.NotFound, employeeId);
        if (!MatchesSnapshot(current, expected)) return new(EmployeeWriteStatus.Conflict, employeeId);
        if (employeeId == actingUserId || current.VaiTro != RoleEnum.Technician)
            return new(EmployeeWriteStatus.ProtectedAdmin, employeeId);
        if (current.NhaKinhID.HasValue)
            return new(EmployeeWriteStatus.AssignmentHandoverRequired, employeeId);
        if (await HasReferencesAsync(connection, transaction, employeeId, cancellationToken).ConfigureAwait(false))
            return new(EmployeeWriteStatus.ReferencedData, employeeId);
        const string sql = @"DELETE FROM public.nguoi_dung WHERE ma_nguoi_dung = @id;";
        try
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            AddParameter(command, "id", NpgsqlDbType.Integer, employeeId);
            int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            if (affected != 1) return new(EmployeeWriteStatus.Conflict, employeeId);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new(EmployeeWriteStatus.Success, employeeId);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            // Bản ghi tham chiếu vừa được thêm ở bảng khác sau lần kiểm tra: không xóa, chỉ báo còn dữ liệu liên quan.
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return new(EmployeeWriteStatus.ReferencedData, employeeId);
        }
    }

    /// <summary>
    /// Số Admin đang hoạt động để Service xem trước. Không dùng kết quả đọc này rồi cập nhật riêng;
    /// SetEmployeeActiveAsync tự kiểm tra lại dưới khóa trong transaction ghi.
    /// </summary>
    public async Task<long> CountActiveAdminsAsync(
        int actingUserId, int? excludeEmployeeId = null, CancellationToken cancellationToken = default)
    {
        ValidateId(actingUserId, nameof(actingUserId));
        if (excludeEmployeeId.HasValue) ValidateId(excludeEmployeeId.Value, nameof(excludeEmployeeId));
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ManageAccounts, cancellationToken).ConfigureAwait(false);
        long count = await CountActiveAdminsAsync(connection, transaction, excludeEmployeeId, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <summary>Nhân viên không tồn tại ném KeyNotFoundException; danh sách rỗng nghĩa chưa quản lý nhà kính.</summary>
    public async Task<IReadOnlyList<GardenDto>> GetManagedGreenhousesAsync(
        int actingUserId, int employeeId, CancellationToken cancellationToken = default)
    {
        ValidateIds(actingUserId, employeeId);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ManageMembers, cancellationToken).ConfigureAwait(false);
        await using (var exists = new NpgsqlCommand(
            @"SELECT 1 FROM public.nguoi_dung WHERE ma_nguoi_dung = @id;", connection, transaction))
        {
            AddParameter(exists, "id", NpgsqlDbType.Integer, employeeId);
            if (await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is null)
                throw new KeyNotFoundException("Nhân viên không còn tồn tại.");
        }
        IReadOnlyList<GardenDto> items = await ReadManagedGreenhousesAsync(connection, transaction, employeeId, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return items;
    }

    private static Task<UserAssignmentInfo> RequireAccessAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int actingUserId,
        Permission permission, CancellationToken cancellationToken) =>
        UserRepository.RequireAccessAsync(connection, transaction, actingUserId, permission, null, cancellationToken);

    private static async Task LockEmployeeWritesAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        // ReadCommitted + lấy khóa TRƯỚC guard/FOR UPDATE: mỗi lệnh sau khi chờ khóa đọc dữ liệu mới.
        // EXCLUSIVE tự xung đột, chặn INSERT/UPDATE/DELETE và FOR SHARE/UPDATE từ UserRepository/Garden.
        // Không dùng SHARE ROW EXCLUSIVE: mode đó vẫn cho FOR SHARE/UPDATE lấy khóa dòng trước,
        // rồi chờ khóa UPDATE, dễ tạo vòng chờ khi transaction này tiếp tục khóa dòng nhân viên.
        // SELECT thường (Login) vẫn đọc được. Khóa bảng chỉ tồn tại đến Commit/Rollback, không đổi schema.
        await UserRepository.LockAccountWritesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<EmployeeListItem?> ReadEmployeeAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int employeeId,
        bool forUpdate, CancellationToken cancellationToken)
    {
        // Chỉ khóa u, không khóa phía nullable của LEFT JOIN.
        string sql = "SELECT " + EmployeeColumns + EmployeeFrom + @" WHERE u.ma_nguoi_dung = @id"
            + (forUpdate ? " FOR UPDATE OF u;" : ";");
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddParameter(command, "id", NpgsqlDbType.Integer, employeeId);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? ReadEmployee(reader) : null;
    }

    private static EmployeeListItem ReadEmployee(NpgsqlDataReader reader)
    {
        string rawRole = reader.GetString(reader.GetOrdinal("VaiTro"));
        if (!RoleMapper.TryParse(rawRole, out RoleEnum role)) throw new InvalidRoleException(rawRole);
        return new EmployeeListItem
        {
            NguoiDungID = reader.GetInt32(reader.GetOrdinal("NguoiDungID")),
            HoTen = reader.GetString(reader.GetOrdinal("HoTen")),
            TenDangNhap = reader.GetString(reader.GetOrdinal("TenDangNhap")),
            Email = reader.GetString(reader.GetOrdinal("Email")),
            SoDienThoai = ReadOptionalString(reader, "SoDienThoai"),
            VaiTro = role,
            TrangThai = reader.GetBoolean(reader.GetOrdinal("TrangThai")),
            NhaKinhID = reader.IsDBNull(reader.GetOrdinal("NhaKinhID")) ? null : reader.GetInt32(reader.GetOrdinal("NhaKinhID")),
            TenNhaKinh = ReadOptionalString(reader, "TenNhaKinh")
        };
    }

    private static async Task<IReadOnlyList<GardenDto>> ReadManagedGreenhousesAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int employeeId, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT g.ma_nha_kinh::integer AS ""NhaKinhID"", g.ten_nha_kinh AS ""TenNhaKinh"", g.vi_tri AS ""ViTri"",
                   g.ma_quan_tri_vien::integer AS ""AdminID"", u.ho_va_ten AS ""TenNguoiQuanLy""
            FROM public.nha_kinh AS g
            JOIN public.nguoi_dung AS u ON u.ma_nguoi_dung = g.ma_quan_tri_vien
            WHERE g.ma_quan_tri_vien = @id ORDER BY g.ten_nha_kinh, g.ma_nha_kinh;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddParameter(command, "id", NpgsqlDbType.Integer, employeeId);
        var items = new List<GardenDto>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            items.Add(new GardenDto
            {
                NhaKinhID = reader.GetInt32(reader.GetOrdinal("NhaKinhID")),
                TenNhaKinh = reader.GetString(reader.GetOrdinal("TenNhaKinh")),
                ViTri = ReadOptionalString(reader, "ViTri"),
                AdminID = reader.GetInt32(reader.GetOrdinal("AdminID")),
                TenNguoiQuanLy = reader.GetString(reader.GetOrdinal("TenNguoiQuanLy"))
            });
        }
        return items.AsReadOnly();
    }

    private static async Task<bool> HasReferencesAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int employeeId, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT EXISTS (SELECT 1 FROM public.cong_viec
                           WHERE ma_nguoi_tao = @id OR ma_nguoi_thuc_hien = @id)
                OR EXISTS (SELECT 1 FROM public.nhat_ky_sinh_truong WHERE ma_nguoi_ghi = @id)
                OR EXISTS (SELECT 1 FROM public.canh_bao WHERE ma_nguoi_xu_ly = @id)
                OR EXISTS (SELECT 1 FROM public.yeu_cau_ai WHERE ma_nguoi_dung = @id)
                OR EXISTS (SELECT 1 FROM public.nha_kinh WHERE ma_quan_tri_vien = @id);";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddParameter(command, "id", NpgsqlDbType.Integer, employeeId);
        object? value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is bool exists ? exists : throw new InvalidOperationException("Database không trả về kết quả kiểm tra tham chiếu.");
    }

    private static async Task<long> CountActiveAdminsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int? excludeEmployeeId, CancellationToken cancellationToken)
    {
        // RoleMapper dùng chung với Auth; không hardcode một nhãn enum duy nhất trong WHERE.
        const string sql = @"
            SELECT vai_tro::text AS ""VaiTro"", COUNT(*) AS ""SoLuong""
            FROM public.nguoi_dung
            WHERE trang_thai = 'hoat_dong' AND (@excludeId IS NULL OR ma_nguoi_dung <> @excludeId)
            GROUP BY vai_tro;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddParameter(command, "excludeId", NpgsqlDbType.Integer, excludeEmployeeId);
        long count = 0;
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string rawRole = reader.GetString(0);
            if (!RoleMapper.TryParse(rawRole, out RoleEnum role)) throw new InvalidRoleException(rawRole);
            if (role == RoleEnum.Admin) count = checked(count + reader.GetInt64(1));
        }
        return count;
    }

    private static async Task<EmployeeWriteStatus> GetDuplicateStatusAsync(
        NpgsqlConnection connection, NpgsqlTransaction? transaction, string? username,
        string email, int? excludeEmployeeId, CancellationToken cancellationToken)
    {
        // Truy vấn dành cho ghi nguyên tử: cùng transaction, kiểm tra cả hai unique và loại trừ ID khi sửa.
        // Không dùng FindByUsername/FindByEmail vì các hàm Auth đó chọn cả hash không cần thiết ở đây.
        const string sql = @"
            SELECT
                EXISTS (SELECT 1 FROM public.nguoi_dung
                        WHERE @username IS NOT NULL AND LOWER(ten_dang_nhap) = LOWER(@username)
                          AND (@excludeId IS NULL OR ma_nguoi_dung <> @excludeId)),
                EXISTS (SELECT 1 FROM public.nguoi_dung
                        WHERE LOWER(email) = LOWER(@email)
                          AND (@excludeId IS NULL OR ma_nguoi_dung <> @excludeId));";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddParameter(command, "username", NpgsqlDbType.Varchar, username);
        AddParameter(command, "email", NpgsqlDbType.Varchar, email);
        AddParameter(command, "excludeId", NpgsqlDbType.Integer, excludeEmployeeId);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            throw new InvalidOperationException("Database không trả về kết quả kiểm tra trùng.");
        return reader.GetBoolean(0) ? EmployeeWriteStatus.DuplicateUsername
            : reader.GetBoolean(1) ? EmployeeWriteStatus.DuplicateEmail : EmployeeWriteStatus.None;
    }

    private static async Task<EmployeeWriteStatus?> ClassifyUniqueViolationAsync(
        NpgsqlConnection connection, PostgresException exception, CancellationToken cancellationToken)
    {
        // Gọi SAU Rollback: không chạy truy vấn trên transaction đang aborted, không đọc/log Detail.
        // Lấy tên cột từ catalog thay vì đoán tên constraint hoặc phân tích thông báo có dữ liệu nhập.
        if (exception.SchemaName != "public" || exception.TableName != "nguoi_dung"
            || string.IsNullOrEmpty(exception.ConstraintName)) return null;
        const string sql = @"
            SELECT a.attname
            FROM pg_catalog.pg_constraint AS c
            CROSS JOIN LATERAL unnest(c.conkey) AS key_column(attnum)
            JOIN pg_catalog.pg_attribute AS a ON a.attrelid = c.conrelid AND a.attnum = key_column.attnum
            WHERE c.conrelid = 'public.nguoi_dung'::regclass AND c.contype = 'u' AND c.conname = @constraint;";
        await using var command = new NpgsqlCommand(sql, connection);
        AddParameter(command, "constraint", NpgsqlDbType.Text, exception.ConstraintName);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;
        string column = reader.GetString(0);
        if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;
        return column switch
        {
            "ten_dang_nhap" => EmployeeWriteStatus.DuplicateUsername,
            "email" => EmployeeWriteStatus.DuplicateEmail,
            _ => null
        };
    }

    private static async Task<string[]> GetRoleLabelsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, RoleEnum role, CancellationToken cancellationToken)
    {
        // VaiTro USER-DEFINED hoặc varchar: dò nhãn enum nếu có; nếu không có thì dùng nhãn chuẩn Supabase.
        const string sql = @"
            SELECT e.enumlabel
            FROM pg_catalog.pg_attribute AS a
            JOIN pg_catalog.pg_enum AS e ON e.enumtypid = a.atttypid
            WHERE a.attrelid = 'public.nguoi_dung'::regclass
              AND a.attname = 'vai_tro' AND NOT a.attisdropped
            ORDER BY e.enumsortorder;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        var labels = new List<string>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string label = reader.GetString(0);
            if (RoleMapper.TryParse(label, out RoleEnum mapped) && mapped == role) labels.Add(label);
        }
        if (labels.Count == 0)
            return role == RoleEnum.Admin ? new[] { "admin", "Admin" } : new[] { "ktv", "Technician" };
        return labels.ToArray();
    }

    private static void AddFilterParameters(
        NpgsqlCommand command, EmployeeQuery query, string[]? roles, string[] technicianRoles,
        int? managerGreenhouseId, bool managerScope)
    {
        string? keyword = OptionalText(query.Keyword);
        AddParameter(command, "keyword", NpgsqlDbType.Text, keyword is null ? null : "%" + EscapeLike(keyword) + "%");
        AddParameter(command, "roles", NpgsqlDbType.Array | NpgsqlDbType.Text, roles);
        AddParameter(command, "technicianRoles", NpgsqlDbType.Array | NpgsqlDbType.Text, technicianRoles);
        AddParameter(command, "active", NpgsqlDbType.Boolean, query.TrangThai);
        AddParameter(command, "greenhouseId", NpgsqlDbType.Integer, query.NhaKinhID);
        AddParameter(command, "assigned", NpgsqlDbType.Boolean, query.DaPhanCong);
        AddParameter(command, "onlyUnassignedTechnicians", NpgsqlDbType.Boolean, query.OnlyUnassignedTechnicians);
        AddParameter(command, "managerGreenhouseId", NpgsqlDbType.Integer, managerGreenhouseId);
        AddParameter(command, "managerScope", NpgsqlDbType.Boolean, managerScope);
    }

    private static void AddParameter(NpgsqlCommand command, string name, NpgsqlDbType type, object? value) =>
        command.Parameters.Add(new NpgsqlParameter(name, type) { Value = value ?? DBNull.Value });

    private static string? ReadOptionalString(NpgsqlDataReader reader, string column)
    {
        int index = reader.GetOrdinal(column);
        return reader.IsDBNull(index) ? null : reader.GetString(index);
    }

    private static bool MatchesSnapshot(EmployeeListItem current, EmployeeSnapshot expected) =>
        current.NguoiDungID == expected.TaiKhoan.NguoiDungID
        && current.VaiTro == expected.TaiKhoan.VaiTro
        && current.TrangThai == expected.TaiKhoan.TrangThai
        && current.NhaKinhID == expected.TaiKhoan.NhaKinhID
        && string.Equals(current.HoTen, expected.HoTen, StringComparison.Ordinal)
        && string.Equals(current.TenDangNhap, expected.TenDangNhap, StringComparison.Ordinal)
        && string.Equals(current.Email, expected.Email, StringComparison.Ordinal)
        && string.Equals(current.SoDienThoai, expected.SoDienThoai, StringComparison.Ordinal);

    private static void ValidateSnapshot(EmployeeSnapshot expected, int employeeId)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (expected.TaiKhoan is null || expected.TaiKhoan.NguoiDungID != employeeId)
            throw new ArgumentException("Snapshot phải thuộc đúng nhân viên đang cập nhật.", nameof(expected));
        ValidateRole(expected.TaiKhoan.VaiTro);
    }

    private static void ValidateQuery(EmployeeQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.PageNumber <= 0 || query.PageSize <= 0 || query.PageSize > 200)
            throw new ArgumentOutOfRangeException(nameof(query), "Số trang phải dương, cỡ trang từ 1 đến 200.");
        if (query.VaiTro.HasValue) ValidateRole(query.VaiTro.Value);
        if (query.OnlyUnassignedTechnicians && query.VaiTro is not null and not RoleEnum.Technician)
            throw new ArgumentException("Chỉ có thể lọc KTV chưa được phân công.", nameof(query));
        if (query.NhaKinhID.HasValue) ValidateId(query.NhaKinhID.Value, nameof(query.NhaKinhID));
        if (query.DaPhanCong == false && query.NhaKinhID.HasValue)
            throw new ArgumentException("Không kết hợp chưa phân công với một nhà kính cụ thể.", nameof(query));
        if (query.VaiTro == RoleEnum.Admin && query.DaPhanCong.HasValue)
            throw new ArgumentException("Bộ lọc phân công KTV không áp dụng cho vai trò Admin.", nameof(query));
    }

    private static void ValidateRole(RoleEnum role)
    {
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role), "Vai trò không hợp lệ.");
    }

    private static void ValidateIds(int actingUserId, int employeeId)
    {
        ValidateId(actingUserId, nameof(actingUserId));
        ValidateId(employeeId, nameof(employeeId));
    }

    private static void ValidateId(int id, string name)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(name, "ID phải lớn hơn 0.");
    }

    private static string RequiredText(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Trường bắt buộc không được rỗng.", name);
        return value.Trim();
    }

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private static void ValidatePasswordHash(string? passwordHash)
    {
        // Kiểm tra định dạng đầu vào do PasswordHasher hiện có tạo ra; không tự băm/verify hoặc log giá trị.
        if (string.IsNullOrEmpty(passwordHash)) throw new ArgumentException("Thiếu hash mật khẩu.", nameof(passwordHash));
        string[] parts = passwordHash.Split('$');
        if (parts.Length != 4 || parts[0] != "PBKDF2"
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int iterations)
            || iterations < 10_000 || iterations > 10_000_000)
            throw new ArgumentException("Hash phải được tạo bằng PasswordHasher hiện có.", nameof(passwordHash));
        try
        {
            if (Convert.FromBase64String(parts[2]).Length != 16 || Convert.FromBase64String(parts[3]).Length != 32)
                throw new ArgumentException("Hash phải được tạo bằng PasswordHasher hiện có.", nameof(passwordHash));
        }
        catch (FormatException)
        {
            throw new ArgumentException("Hash phải được tạo bằng PasswordHasher hiện có.", nameof(passwordHash));
        }
    }
}
