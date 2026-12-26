using System;
using System.Collections.Generic;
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
/// Truy cập public."NguoiDung", bao gồm phân công kỹ thuật viên qua NhaKinhID.
/// Chỉ đọc quan hệ nhà kính để kiểm tra khóa ngoại/hiển thị tên; không xử lý UI hay đăng nhập.
/// </summary>
public class UserRepository
{
    // VaiTro là USER-DEFINED enum của PostgreSQL => ép sang text để nhận chuỗi rồi map an toàn trong C#.
    private const string SelectColumns = @"
        ma_nguoi_dung::integer AS ""NguoiDungID"",
        ho_va_ten AS ""HoTen"",
        ten_dang_nhap AS ""TenDangNhap"",
        mat_khau_hash AS ""MatKhauHash"",
        email AS ""Email"",
        vai_tro::text AS ""VaiTro"",
        ma_nha_kinh::integer AS ""NhaKinhID"",
        (trang_thai = 'hoat_dong') AS ""TrangThai""";

    /// <exception cref="InvalidRoleException">VaiTro trong database không phải Admin/Technician.</exception>
    public async Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT " + SelectColumns + @"
            FROM public.nguoi_dung
            WHERE LOWER(ten_dang_nhap) = LOWER(@username)
            ORDER BY (ten_dang_nhap = @username) DESC
            LIMIT 1;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("username", NpgsqlDbType.Varchar) { Value = username });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <exception cref="InvalidRoleException">VaiTro trong database không phải Admin/Technician.</exception>
    public async Task<User?> FindByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT " + SelectColumns + @"
            FROM public.nguoi_dung
            WHERE ma_nguoi_dung = @id
            LIMIT 1;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = userId });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Đọc hồ sơ/đặc quyền cho phiên; không SELECT mật khẩu/hash.</summary>
    public async Task<User?> FindSessionUserByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT ma_nguoi_dung::integer AS ""NguoiDungID"", ho_va_ten AS ""HoTen"",
                   ten_dang_nhap AS ""TenDangNhap"", email AS ""Email"",
                   vai_tro::text AS ""VaiTro"", ma_nha_kinh::integer AS ""NhaKinhID"",
                   (trang_thai = 'hoat_dong') AS ""TrangThai""
            FROM public.nguoi_dung WHERE ma_nguoi_dung = @id;";
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = userId });
        return await ReadSingleAsync(command, cancellationToken, includePasswordHash: false).ConfigureAwait(false);
    }

    /// <summary>Cập nhật hash mật khẩu của đúng một người dùng. Trả về true nếu có đúng 1 dòng được cập nhật.</summary>
    public async Task<bool> UpdatePasswordHashAsync(int userId, string newPasswordHash, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            UPDATE public.nguoi_dung
            SET mat_khau_hash = @hash
            WHERE ma_nguoi_dung = @id AND trang_thai = 'hoat_dong';";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Varchar) { Value = newPasswordHash });
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = userId });

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected == 1;
    }

    public async Task<User?> UpdateProfileAsync(int userId, string fullName, string email,
        CancellationToken cancellationToken = default)
    {
        string sql = @"
            UPDATE public.nguoi_dung
            SET ho_va_ten = @fullName,
                email = @email
            WHERE ma_nguoi_dung = @id AND trang_thai = 'hoat_dong'
            RETURNING " + SelectColumns + ";";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("fullName", NpgsqlDbType.Varchar) { Value = fullName });
        command.Parameters.Add(new NpgsqlParameter("email", NpgsqlDbType.Varchar) { Value = email });
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = userId });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> UpgradePasswordHashAsync(int userId, string expectedPasswordHash, string newPasswordHash,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
            UPDATE public.nguoi_dung
            SET mat_khau_hash = @newHash
            WHERE ma_nguoi_dung = @id AND mat_khau_hash = @expectedHash;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("newHash", NpgsqlDbType.Varchar) { Value = newPasswordHash });
        command.Parameters.Add(new NpgsqlParameter("expectedHash", NpgsqlDbType.Varchar) { Value = expectedPasswordHash });
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = userId });

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected == 1;
    }

    public async Task<bool> UsernameExistsAsync(string username, CancellationToken cancellationToken = default)
    {
        const string sql = @"SELECT EXISTS (SELECT 1 FROM public.nguoi_dung WHERE LOWER(ten_dang_nhap) = LOWER(@v));";
        return await ExistsAsync(sql, username, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        const string sql = @"SELECT EXISTS (SELECT 1 FROM public.nguoi_dung WHERE LOWER(email) = LOWER(@v));";
        return await ExistsAsync(sql, email, cancellationToken).ConfigureAwait(false);
    }

    /// <exception cref="InvalidRoleException">VaiTro trong database không phải Admin/Technician.</exception>
    public async Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT " + SelectColumns + @"
            FROM public.nguoi_dung
            WHERE LOWER(email) = LOWER(@email)
            ORDER BY ma_nguoi_dung
            LIMIT 1;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("email", NpgsqlDbType.Varchar) { Value = email });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Thêm tài khoản Kỹ thuật viên mới (đang hoạt động, NhaKinhID = NULL cho tới khi admin gán nhà kính).
    /// Trả ID mới; 0 nếu trùng username/email sau khi lấy khóa transaction.
    /// Nhãn enum của VaiTro được dò từ database nên không phụ thuộc cách đặt tên cụ thể.
    /// </summary>
    /// <exception cref="PostgresException">SqlState 23505 khi trùng tên đăng nhập/email (nếu DB có ràng buộc UNIQUE).</exception>
    public async Task<int> InsertTechnicianAsync(string fullName, string username, string email,
        string passwordHash, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        // Đăng ký hiện có và màn hình Nhân viên phải cùng khóa/recheck LOWER sau khi chờ.
        // UNIQUE phân biệt hoa/thường không đủ để bảo vệ danh tính dùng trong Login.
        await LockAccountWritesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        await using (var duplicate = new NpgsqlCommand(@"
            SELECT EXISTS (SELECT 1 FROM public.nguoi_dung
                WHERE LOWER(ten_dang_nhap) = LOWER(@username) OR LOWER(email) = LOWER(@email));", connection, transaction))
        {
            duplicate.Parameters.Add(new NpgsqlParameter("username", NpgsqlDbType.Varchar) { Value = username });
            duplicate.Parameters.Add(new NpgsqlParameter("email", NpgsqlDbType.Varchar) { Value = email });
            if (await duplicate.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is true) return 0;
        }

        string roleLabel = await ResolveTechnicianRoleLabelAsync(connection, cancellationToken, transaction).ConfigureAwait(false);

        string sql = @"
            INSERT INTO public.nguoi_dung
                (ho_va_ten, ten_dang_nhap, mat_khau_hash, email, vai_tro, trang_thai)
            VALUES
                (@fullName, @username, @hash, @email, @role, 'hoat_dong')
            RETURNING ma_nguoi_dung::integer;";

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("fullName", NpgsqlDbType.Varchar) { Value = fullName });
        command.Parameters.Add(new NpgsqlParameter("username", NpgsqlDbType.Varchar) { Value = username });
        command.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Varchar) { Value = passwordHash });
        command.Parameters.Add(new NpgsqlParameter("email", NpgsqlDbType.Varchar) { Value = email });
        // Unknown: để PostgreSQL tự suy ra kiểu (enum hoặc varchar) từ cột đích.
        command.Parameters.Add(new NpgsqlParameter("role", NpgsqlDbType.Unknown) { Value = roleLabel });

        object? id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        int createdId = Convert.ToInt32(id);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return createdId;
    }

    /// <summary>Khóa transaction chung cho ghi danh tính/quyền ở Nhân viên và đăng ký Auth; không đổi schema.</summary>
    internal static async Task LockAccountWritesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            @"LOCK TABLE public.nguoi_dung IN EXCLUSIVE MODE;", connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Lấy kỹ thuật viên thuộc nhà kính, gồm cả tài khoản ngừng hoạt động để Admin có thể gỡ.
    /// Danh sách rỗng nghĩa là không có kỹ thuật viên phù hợp; không kết luận nhà kính có tồn tại.
    /// Không trả mật khẩu, email hay số điện thoại. Kiểm tra lại quyền người gọi trong transaction.
    /// </summary>
    public async Task<IReadOnlyList<TechnicianAssignmentItem>> GetAssignedTechniciansAsync(
        int actingUserId, int greenhouseId, CancellationToken cancellationToken = default)
    {
        if (greenhouseId <= 0)
            throw new ArgumentOutOfRangeException(nameof(greenhouseId));

        string sql = TechnicianAssignmentSelect + @"
            WHERE u.ma_nha_kinh = @greenhouseId
            ORDER BY u.ho_va_ten, u.ma_nguoi_dung;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ViewGreenhouses,
            greenhouseId, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Integer) { Value = greenhouseId });
        IReadOnlyList<TechnicianAssignmentItem> items = await ReadTechnicianAssignmentsAsync(command, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return items;
    }

    /// <summary>
    /// Lấy mọi kỹ thuật viên đang hoạt động, kèm ID/tên nhà kính hiện tại nếu có.
    /// Bao gồm người đã được phân công để Service có thể đề xuất chuyển nhà kính.
    /// Dùng NhaKinhID trả về làm expectedGreenhouseId khi chuyển; không tự chuyển khi gán.
    /// Service kiểm tra quyền người gọi và có thể lọc người đã thuộc nhà kính đích.
    /// </summary>
    public async Task<IReadOnlyList<TechnicianAssignmentItem>> GetAssignableTechniciansAsync(
        int actingUserId, CancellationToken cancellationToken = default)
    {
        string sql = TechnicianAssignmentSelect + @"
            WHERE u.trang_thai = 'hoat_dong'
            ORDER BY u.ho_va_ten, u.ma_nguoi_dung;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await RequireAccessAsync(connection, transaction, actingUserId, Permission.ManageGreenhouses,
            null, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        IReadOnlyList<TechnicianAssignmentItem> items = await ReadTechnicianAssignmentsAsync(command, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return items;
    }

    /// <summary>
    /// Gán người chưa có nhà kính. Nếu đã thuộc nhà kính đích, trả AlreadyAssigned, không ghi lại.
    /// Nếu đã thuộc nhà kính khác, trả AssignmentConflict; phải dùng TransferTechnicianAsync.
    /// Service kiểm tra quyền Admin; Repository cũng kiểm tra lại trong cùng transaction ghi.
    /// </summary>
    public Task<TechnicianAssignmentResult> AssignTechnicianAsync(
        int actingAdminId, int technicianId, int greenhouseId, CancellationToken cancellationToken = default)
    {
        ValidateAssignmentIds(technicianId, greenhouseId);
        return ChangeTechnicianAssignmentAsync(
            actingAdminId, technicianId, null, greenhouseId, TechnicianAssignmentChange.Assigned, cancellationToken);
    }

    /// <summary>
    /// Chỉ gỡ khi người dùng vẫn thuộc expectedGreenhouseId; cho phép gỡ tài khoản ngừng hoạt động.
    /// Chỉ đặt NULL khi NguoiDung.NhaKinhID nullable theo metadata thực tế của database.
    /// Không sửa NhaKinh.AdminID, người nhận công việc hay người thực hiện nhật ký.
    /// </summary>
    public Task<TechnicianAssignmentResult> UnassignTechnicianAsync(
        int actingAdminId, int technicianId, int expectedGreenhouseId, CancellationToken cancellationToken = default)
    {
        ValidateAssignmentIds(technicianId, expectedGreenhouseId);
        return ChangeTechnicianAssignmentAsync(
            actingAdminId, technicianId, expectedGreenhouseId, null, TechnicianAssignmentChange.Unassigned, cancellationToken);
    }

    /// <summary>
    /// Chuyển từ nhà kính đã đọc trước đó sang nhà kính đích trong một transaction.
    /// expectedGreenhouseId phải lấy từ dữ liệu phân công mà người dùng đã xem, không đọc lại
    /// rồi thay thế giá trị này trước khi gọi, vì như vậy sẽ mất kiểm tra xung đột.
    /// Chỉ cập nhật NguoiDung.NhaKinhID; giữ nguyên toàn bộ lịch sử công việc/nhật ký.
    /// </summary>
    public Task<TechnicianAssignmentResult> TransferTechnicianAsync(
        int actingAdminId, int technicianId, int expectedGreenhouseId, int newGreenhouseId,
        CancellationToken cancellationToken = default)
    {
        ValidateAssignmentIds(technicianId, expectedGreenhouseId);
        if (newGreenhouseId <= 0)
            throw new ArgumentOutOfRangeException(nameof(newGreenhouseId));

        return ChangeTechnicianAssignmentAsync(
            actingAdminId, technicianId, expectedGreenhouseId, newGreenhouseId,
            TechnicianAssignmentChange.Transferred, cancellationToken);
    }

    // DTO/kết quả riêng của Repository; Service ánh xạ sang hợp đồng GardenDtos, Auth không đổi.
    public sealed record TechnicianAssignmentItem
    {
        public int NguoiDungID { get; init; }
        public string HoTen { get; init; } = string.Empty;
        public string TenDangNhap { get; init; } = string.Empty;
        public RoleEnum VaiTro { get; init; }
        public bool TrangThai { get; init; }
        public int? NhaKinhID { get; init; }
        public string? TenNhaKinh { get; init; }
    }

    /// <summary>Lỗi kết nối/SQL không phải lỗi nghiệp vụ vẫn được ném về Service.</summary>
    public enum TechnicianAssignmentStatus
    {
        Success = 1,
        TechnicianNotFound = 2,
        GreenhouseNotFound = 3,
        InvalidTechnician = 4,
        TechnicianInactive = 5,
        AssignmentConflict = 6,
        UnassignmentNotSupported = 7,
        OpenTasksPending = 8
    }

    public enum TechnicianAssignmentChange
    {
        Assigned = 1,
        Unassigned = 2,
        Transferred = 3,
        AlreadyAssigned = 4
    }

    /// <summary>
    /// Change chỉ có giá trị khi Success. PreviousGreenhouseId là phân công khi khóa người dùng;
    /// CurrentGreenhouseId là phân công sau thành công hoặc tại thời điểm phát hiện lỗi nghiệp vụ.
    /// Hai ID có thể NULL khi chưa phân công hoặc không tìm được người dùng.
    /// </summary>
    public sealed record TechnicianAssignmentResult(
        TechnicianAssignmentStatus Status,
        TechnicianAssignmentChange? Change = null,
        int? PreviousGreenhouseId = null,
        int? CurrentGreenhouseId = null,
        int OpenTaskCount = 0)
    {
        public bool IsSuccess => Status == TechnicianAssignmentStatus.Success;
        public bool Changed => IsSuccess && (Change is TechnicianAssignmentChange.Assigned
            or TechnicianAssignmentChange.Unassigned or TechnicianAssignmentChange.Transferred);
    }

    private const string TechnicianAssignmentSelect = @"
        SELECT u.ma_nguoi_dung::integer AS ""NguoiDungID"", u.ho_va_ten AS ""HoTen"", u.ten_dang_nhap AS ""TenDangNhap"",
               u.vai_tro::text AS ""VaiTro"", (u.trang_thai = 'hoat_dong') AS ""TrangThai"", u.ma_nha_kinh::integer AS ""NhaKinhID"",
               g.ten_nha_kinh AS ""TenNhaKinh""
        FROM public.nguoi_dung AS u
        LEFT JOIN public.nha_kinh AS g ON g.ma_nha_kinh = u.ma_nha_kinh";

    private static async Task<IReadOnlyList<TechnicianAssignmentItem>> ReadTechnicianAssignmentsAsync(
        NpgsqlCommand command, CancellationToken cancellationToken)
    {
        var items = new List<TechnicianAssignmentItem>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            // Dùng cùng RoleMapper với Auth: hỗ trợ KTV/Technician/Kỹ thuật viên,
            // không mặc định vai trò lạ thành Technician và không trả Admin.
            string rawRole = reader.GetString(reader.GetOrdinal("VaiTro"));
            if (!RoleMapper.TryParse(rawRole, out RoleEnum role) || role != RoleEnum.Technician)
                continue;

            int greenhouseOrdinal = reader.GetOrdinal("NhaKinhID");
            int greenhouseNameOrdinal = reader.GetOrdinal("TenNhaKinh");
            items.Add(new TechnicianAssignmentItem
            {
                NguoiDungID = reader.GetInt32(reader.GetOrdinal("NguoiDungID")),
                HoTen = reader.GetString(reader.GetOrdinal("HoTen")),
                TenDangNhap = reader.GetString(reader.GetOrdinal("TenDangNhap")),
                VaiTro = role,
                TrangThai = reader.GetBoolean(reader.GetOrdinal("TrangThai")),
                NhaKinhID = reader.IsDBNull(greenhouseOrdinal) ? null : reader.GetInt32(greenhouseOrdinal),
                TenNhaKinh = reader.IsDBNull(greenhouseNameOrdinal) ? null : reader.GetString(greenhouseNameOrdinal)
            });
        }
        return items.AsReadOnly();
    }

    private static void ValidateAssignmentIds(int technicianId, int greenhouseId)
    {
        if (technicianId <= 0)
            throw new ArgumentOutOfRangeException(nameof(technicianId));
        if (greenhouseId <= 0)
            throw new ArgumentOutOfRangeException(nameof(greenhouseId));
    }

    private sealed record LockedTechnicianAssignment(string RawRole, bool IsActive, int? GreenhouseId);

    private static async Task<TechnicianAssignmentResult> ChangeTechnicianAssignmentAsync(
        int actingAdminId, int technicianId, int? expectedGreenhouseId, int? newGreenhouseId,
        TechnicianAssignmentChange change, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);

        // TaskRepository hiện là lớp rỗng, chưa có quy tắc khóa chung khi giao/sửa công việc.
        // Khóa bảng trước khi khóa người dùng: ngăn INSERT/UPDATE/DELETE công việc trong khoảng
        // kiểm tra -> thay đổi phân công, kể cả người ghi không tuân thủ khóa dòng người nhận.
        // Khi triển khai giao việc, phải kiểm tra phân công mới sau khi chờ khóa; không dùng
        // nhà kính cũ của UI để giao việc sau khi transaction chuyển đã commit.
        if (change != TechnicianAssignmentChange.Assigned)
        {
            await using var taskLock = new NpgsqlCommand(
                @"LOCK TABLE public.cong_viec IN SHARE MODE;", connection, transaction);
            await taskLock.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        await RequireAccessAsync(connection, transaction, actingAdminId, Permission.ManageGreenhouses,
            null, cancellationToken).ConfigureAwait(false);

        // FOR UPDATE bảo vệ vai trò, trạng thái và phân công trong suốt transaction.
        // Khi phải chờ thao tác khác, ReadCommitted đọc lại dòng đã commit trước khi so sánh expected.
        LockedTechnicianAssignment? current = await LockTechnicianAssignmentAsync(
            connection, transaction, technicianId, cancellationToken).ConfigureAwait(false);
        if (current is null)
            return new(TechnicianAssignmentStatus.TechnicianNotFound);

        TechnicianAssignmentResult Failure(TechnicianAssignmentStatus status) =>
            new(status, PreviousGreenhouseId: current.GreenhouseId, CurrentGreenhouseId: current.GreenhouseId);

        if (!RoleMapper.TryParse(current.RawRole, out RoleEnum role) || role != RoleEnum.Technician)
            return Failure(TechnicianAssignmentStatus.InvalidTechnician);
        if (newGreenhouseId.HasValue && !current.IsActive)
            return Failure(TechnicianAssignmentStatus.TechnicianInactive);

        // Gán lặp vào cùng nhà kính là thành công không ghi; gỡ/chuyển vẫn phải khớp expected.
        bool alreadyAssigned = change == TechnicianAssignmentChange.Assigned
            && current.GreenhouseId == newGreenhouseId;
        if (!alreadyAssigned && current.GreenhouseId != expectedGreenhouseId)
            return Failure(TechnicianAssignmentStatus.AssignmentConflict);

        if (newGreenhouseId is int targetId)
        {
            // Giữ khóa khóa chính nhà kính đích để không bị xóa/đổi ID sau khi kiểm tra tồn tại.
            if (!await LockAssignmentGreenhouseAsync(
                    connection, transaction, targetId, cancellationToken).ConfigureAwait(false))
                return Failure(TechnicianAssignmentStatus.GreenhouseNotFound);
        }
        else if (!await AssignmentAllowsNullAsync(connection, transaction, cancellationToken).ConfigureAwait(false))
        {
            return Failure(TechnicianAssignmentStatus.UnassignmentNotSupported);
        }

        if (alreadyAssigned || current.GreenhouseId == newGreenhouseId)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new(TechnicianAssignmentStatus.Success, TechnicianAssignmentChange.AlreadyAssigned,
                current.GreenhouseId, current.GreenhouseId);
        }

        if (current.GreenhouseId is int oldGreenhouseId)
        {
            int openTaskCount = await CountOpenTasksAsync(connection, transaction, technicianId,
                oldGreenhouseId, cancellationToken).ConfigureAwait(false);
            if (openTaskCount > 0)
                return new(TechnicianAssignmentStatus.OpenTasksPending,
                    PreviousGreenhouseId: current.GreenhouseId, CurrentGreenhouseId: current.GreenhouseId,
                    OpenTaskCount: openTaskCount);
        }

        int affected = await WriteTechnicianAssignmentAsync(connection, transaction, technicianId,
            current.RawRole, expectedGreenhouseId, newGreenhouseId, cancellationToken).ConfigureAwait(false);
        if (affected != 1)
            return Failure(TechnicianAssignmentStatus.AssignmentConflict);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new(TechnicianAssignmentStatus.Success, change, current.GreenhouseId, newGreenhouseId);
        // Mọi nhánh trả lỗi/exception trước Commit được DisposeAsync rollback tự động.
    }

    /// <summary>Đọc mới quyền/phân công, không lấy hash; Service chỉ truyền ID từ phiên đăng nhập.</summary>
    public async Task<UserAssignmentInfo?> GetUserAssignmentInfoAsync(
        int userId, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(UserAssignmentSelect +
            @" WHERE ma_nguoi_dung = @userId;", connection);
        command.Parameters.Add(new NpgsqlParameter("userId", NpgsqlDbType.Integer) { Value = userId });
        return await ReadUserAssignmentInfoAsync(command, cancellationToken).ConfigureAwait(false);
    }

    private const string UserAssignmentSelect = @"
        SELECT ma_nguoi_dung::integer AS ""NguoiDungID"", vai_tro::text AS ""VaiTro"", (trang_thai = 'hoat_dong') AS ""TrangThai"", ma_nha_kinh::integer AS ""NhaKinhID""
        FROM public.nguoi_dung";

    /// <summary>
    /// Guard dùng chung bởi hai Repository. FOR SHARE giữ quyền/trạng thái/phân công của actor
    /// ổn định đến cuối transaction; không sử dụng NhaKinhID hoặc vai trò do UI gửi lên.
    /// </summary>
    internal static async Task<UserAssignmentInfo> RequireAccessAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int userId,
        Permission permission, int? greenhouseId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(UserAssignmentSelect +
            @" WHERE ma_nguoi_dung = @userId FOR SHARE;", connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("userId", NpgsqlDbType.Integer) { Value = userId });
        UserAssignmentInfo? actor = await ReadUserAssignmentInfoAsync(command, cancellationToken).ConfigureAwait(false);
        if (actor is null || !actor.TrangThai)
            throw new UnauthorizedAccessException("Tài khoản không còn tồn tại hoặc đã bị khóa.");
        var safeUser = new User
        {
            NguoiDungID = actor.NguoiDungID,
            VaiTro = actor.VaiTro,
            TrangThai = actor.TrangThai,
            NhaKinhID = actor.NhaKinhID
        };
        if (!AuthorizationService.HasPermission(safeUser, permission))
            throw new UnauthorizedAccessException("Bạn không có quyền thực hiện thao tác này.");
        if (actor.VaiTro == RoleEnum.Technician && !actor.NhaKinhID.HasValue)
            throw new UnauthorizedAccessException("Tài khoản không có nhà kính được phân công.");
        if (greenhouseId.HasValue && !AuthorizationService.CanAccessGreenhouse(safeUser, greenhouseId.Value))
            throw new UnauthorizedAccessException("Nhà kính nằm ngoài phạm vi được giao của bạn.");
        return actor;
    }

    private static async Task<UserAssignmentInfo?> ReadUserAssignmentInfoAsync(
        NpgsqlCommand command, CancellationToken cancellationToken)
    {
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;
        string rawRole = reader.GetString(reader.GetOrdinal("VaiTro"));
        if (!RoleMapper.TryParse(rawRole, out RoleEnum role))
            throw new InvalidRoleException(rawRole);
        int greenhouseOrdinal = reader.GetOrdinal("NhaKinhID");
        return new UserAssignmentInfo
        {
            NguoiDungID = reader.GetInt32(reader.GetOrdinal("NguoiDungID")),
            VaiTro = role,
            TrangThai = reader.GetBoolean(reader.GetOrdinal("TrangThai")),
            NhaKinhID = reader.IsDBNull(greenhouseOrdinal) ? null : reader.GetInt32(greenhouseOrdinal)
        };
    }

    private static async Task<int> CountOpenTasksAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int technicianId, int greenhouseId,
        CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT trang_thai::text AS ""TrangThai"", COUNT(*)::integer AS ""SoLuong""
            FROM public.cong_viec
            WHERE ma_nguoi_thuc_hien = @technicianId AND ma_nha_kinh = @greenhouseId
            GROUP BY trang_thai;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("technicianId", NpgsqlDbType.Integer) { Value = technicianId });
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Integer) { Value = greenhouseId });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        int count = 0;
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string? status = reader.IsDBNull(0) ? null : reader.GetString(0);
            // Nhãn lạ/NULL được coi là còn việc để không vô tình bỏ qua công việc chưa xong.
            // task_status trong database: moi_tao, dang_thuc_hien, hoan_thanh (hoặc Done).
            bool finished = string.Equals(status, "hoan_thanh", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "Done", StringComparison.OrdinalIgnoreCase);
            if (!finished) count = checked(count + reader.GetInt32(1));
        }
        return count;
    }

    private static async Task<LockedTechnicianAssignment?> LockTechnicianAssignmentAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int technicianId,
        CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT vai_tro::text AS ""VaiTro"", (trang_thai = 'hoat_dong') AS ""TrangThai"", ma_nha_kinh::integer AS ""NhaKinhID""
            FROM public.nguoi_dung
            WHERE ma_nguoi_dung = @technicianId
            FOR UPDATE;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("technicianId", NpgsqlDbType.Integer) { Value = technicianId });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            return null;

        int greenhouseOrdinal = reader.GetOrdinal("NhaKinhID");
        return new(reader.GetString(reader.GetOrdinal("VaiTro")),
            reader.GetBoolean(reader.GetOrdinal("TrangThai")),
            reader.IsDBNull(greenhouseOrdinal) ? null : reader.GetInt32(greenhouseOrdinal));
    }

    private static async Task<bool> LockAssignmentGreenhouseAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int greenhouseId,
        CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT ma_nha_kinh::integer FROM public.nha_kinh
            WHERE ma_nha_kinh = @greenhouseId FOR KEY SHARE;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Integer) { Value = greenhouseId });
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is int;
    }

    private static async Task<bool> AssignmentAllowsNullAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT NOT a.attnotnull
            FROM pg_attribute AS a
            WHERE a.attrelid = 'public.nguoi_dung'::regclass
              AND a.attname = 'ma_nha_kinh' AND NOT a.attisdropped;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is bool allowsNull
            ? allowsNull
            : throw new InvalidOperationException("Không tìm thấy cột NguoiDung.NhaKinhID trong schema.");
    }

    private static async Task<int> WriteTechnicianAssignmentAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int technicianId, string rawTechnicianRole,
        int? expectedGreenhouseId, int? newGreenhouseId, CancellationToken cancellationToken)
    {
        const string sql = @"
            UPDATE public.nguoi_dung
            SET ma_nha_kinh = @newGreenhouseId
            WHERE ma_nguoi_dung = @technicianId
              AND vai_tro::text = @technicianRole
              AND (@newGreenhouseId IS NULL OR trang_thai = 'hoat_dong')
              AND ma_nha_kinh IS NOT DISTINCT FROM @expectedGreenhouseId;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("technicianId", NpgsqlDbType.Integer) { Value = technicianId });
        // Nhãn gốc vừa được xác nhận là Technician qua RoleMapper, không hardcode KTV.
        command.Parameters.Add(new NpgsqlParameter("technicianRole", NpgsqlDbType.Text) { Value = rawTechnicianRole });
        command.Parameters.Add(new NpgsqlParameter("expectedGreenhouseId", NpgsqlDbType.Integer)
        { Value = (object?)expectedGreenhouseId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("newGreenhouseId", NpgsqlDbType.Integer)
        { Value = (object?)newGreenhouseId ?? DBNull.Value });
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> ExistsAsync(string sql, string value, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("v", NpgsqlDbType.Varchar) { Value = value });
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is true;
    }

    // Lấy nhãn enum thực tế của cột VaiTro mà RoleMapper hiểu là Technician (Technician / KTV / KyThuatVien...).
    private static async Task<string> ResolveTechnicianRoleLabelAsync(NpgsqlConnection connection, CancellationToken cancellationToken,
        NpgsqlTransaction? transaction = null)
    {
        const string sql = @"
            SELECT e.enumlabel
            FROM pg_attribute a
            JOIN pg_enum e ON e.enumtypid = a.atttypid
            WHERE a.attrelid = 'public.nguoi_dung'::regclass
              AND a.attname = 'vai_tro' AND NOT a.attisdropped
            ORDER BY e.enumsortorder;";

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string label = reader.GetString(0);
            if (RoleMapper.TryParse(label, out RoleEnum role) && role == RoleEnum.Technician)
                return label;
        }
        // Cột không phải enum (varchar) hoặc không có nhãn khớp: dùng chuẩn "ktv" của Supabase.
        return "ktv";
    }

    private static async Task<User?> ReadSingleAsync(NpgsqlCommand command, CancellationToken cancellationToken,
        bool includePasswordHash = true)
    {
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;

        int nhaKinhOrdinal = reader.GetOrdinal("NhaKinhID");
        string? rawRole = reader.GetString(reader.GetOrdinal("VaiTro"));
        if (!RoleMapper.TryParse(rawRole, out RoleEnum role))
            throw new InvalidRoleException(rawRole);

        return new User
        {
            NguoiDungID = reader.GetInt32(reader.GetOrdinal("NguoiDungID")),
            HoTen = reader.GetString(reader.GetOrdinal("HoTen")),
            TenDangNhap = reader.GetString(reader.GetOrdinal("TenDangNhap")),
            MatKhauHash = includePasswordHash ? reader.GetString(reader.GetOrdinal("MatKhauHash")) : string.Empty,
            Email = reader.GetString(reader.GetOrdinal("Email")),
            VaiTro = role,
            NhaKinhID = reader.IsDBNull(nhaKinhOrdinal) ? null : reader.GetInt32(nhaKinhOrdinal),
            TrangThai = reader.GetBoolean(reader.GetOrdinal("TrangThai"))
        };
    }
}
