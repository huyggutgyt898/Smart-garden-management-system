using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Data;
using SmartFarm.Features.Garden.Models;

namespace SmartFarm.Data.Repositories;

/// <summary>
/// Đọc/thêm/sửa NhaKinh. Phân công kỹ thuật viên chỉ nằm trong UserRepository.
/// Mỗi thao tác đọc lại và giữ ổn định quyền/phân công của actor trong transaction.
/// Service truyền actor ID từ AppSession; UI không truyền scope hoặc cờ Admin.
/// </summary>
public class GardenRepository
{
    private const string GardenSelect = @"
        SELECT g.ma_nha_kinh::integer AS ""NhaKinhID"", g.ten_nha_kinh AS ""TenNhaKinh"", g.vi_tri AS ""ViTri"",
               COALESCE(assigned_admin.""AdminID"", g.ma_quan_tri_vien::integer) AS ""AdminID"",
               COALESCE(assigned_admin.""TenNguoiQuanLy"", m.ho_va_ten) AS ""TenNguoiQuanLy"",
               COALESCE(assigned_admin.""EmailNguoiQuanLy"", m.email) AS ""EmailNguoiQuanLy"",
               COALESCE(assigned_admin.""SoDienThoaiNguoiQuanLy"", m.so_dien_thoai) AS ""SoDienThoaiNguoiQuanLy"",
               assigned.""TenNhanVienDuocPhanCong""
        FROM public.nha_kinh AS g
        LEFT JOIN public.nguoi_dung AS m ON m.ma_nguoi_dung = g.ma_quan_tri_vien
        LEFT JOIN LATERAL (
            SELECT admin.ma_nguoi_dung::integer AS ""AdminID"", admin.ho_va_ten AS ""TenNguoiQuanLy"",
                   admin.email AS ""EmailNguoiQuanLy"", admin.so_dien_thoai AS ""SoDienThoaiNguoiQuanLy""
            FROM public.nguoi_dung AS admin
            WHERE admin.ma_nha_kinh = g.ma_nha_kinh AND admin.vai_tro::text = 'admin'
            ORDER BY (admin.ma_nguoi_dung = g.ma_quan_tri_vien) DESC, admin.ma_nguoi_dung
            LIMIT 1
        ) AS assigned_admin ON TRUE
        LEFT JOIN LATERAL (
            SELECT string_agg(employee.ho_va_ten, ', ' ORDER BY employee.ho_va_ten, employee.ma_nguoi_dung)
                AS ""TenNhanVienDuocPhanCong""
            FROM public.nguoi_dung AS employee
            WHERE employee.ma_nha_kinh = g.ma_nha_kinh
        ) AS assigned ON TRUE";

    public async Task<IReadOnlyList<GardenDto>> GetListAsync(
        int actingUserId, string? keyword = null, CancellationToken cancellationToken = default)
    {   
        const string sql = GardenSelect + @"
            WHERE (@canViewAll OR g.ma_nha_kinh = @scopeGid)
              AND (@keyword IS NULL OR g.ten_nha_kinh ILIKE @keyword OR g.vi_tri ILIKE @keyword)
            ORDER BY g.ten_nha_kinh, g.ma_nha_kinh;";
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(connection, transaction,
            actingUserId, Permission.ViewGreenhouses, null, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddDirectoryScopeParameters(command, actor);
        command.Parameters.Add(new NpgsqlParameter("keyword", NpgsqlDbType.Text)
        {
            Value = string.IsNullOrWhiteSpace(keyword)
                ? DBNull.Value : "%" + EscapeLikePattern(keyword.Trim()) + "%"
        });
        var items = new List<GardenDto>();
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) items.Add(ReadGarden(reader));
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return items.AsReadOnly();
    }

    public async Task<GardenDto?> GetByIdAsync(
        int actingUserId, int greenhouseId, CancellationToken cancellationToken = default)
    {
        if (greenhouseId <= 0) throw new ArgumentOutOfRangeException(nameof(greenhouseId));
        const string sql = GardenSelect + @"
            WHERE g.ma_nha_kinh = @id AND (@canViewAll OR g.ma_nha_kinh = @scopeGid);";
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(connection, transaction,
            actingUserId, Permission.ViewGreenhouses, null, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddDirectoryScopeParameters(command, actor);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = greenhouseId });
        GardenDto? item;
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            item = await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? ReadGarden(reader) : null;
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return item;
    }

    /// <summary>Chỉ Admin đang hoạt động được chọn làm quản lý; tên hiện tại vẫn lấy ở GardenDto.</summary>
    public async Task<IReadOnlyList<ManagerOption>> GetManagerOptionsAsync(
        int actingUserId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT ma_nguoi_dung::integer AS ""NguoiDungID"", ho_va_ten AS ""HoTen"",
                   vai_tro::text AS ""VaiTro"", (trang_thai = 'hoat_dong') AS ""TrangThai""
            FROM public.nguoi_dung WHERE trang_thai = 'hoat_dong'
            ORDER BY ho_va_ten, ma_nguoi_dung;";
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(connection, transaction, actingUserId,
            Permission.ManageGreenhouses, null, cancellationToken).ConfigureAwait(false);
        if (actor.VaiTro != RoleEnum.Admin || actor.NhaKinhID is not null)
            throw new UnauthorizedAccessException("Chỉ Admin tổng mới được chọn người quản lý nhà kính.");
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        var items = new List<ManagerOption>();
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                string rawRole = reader.GetString(reader.GetOrdinal("VaiTro"));
                if (!RoleMapper.TryParse(rawRole, out RoleEnum role) || role != RoleEnum.Admin) continue;
                items.Add(new ManagerOption
                {
                    NguoiDungID = reader.GetInt32(reader.GetOrdinal("NguoiDungID")),
                    HoTen = reader.GetString(reader.GetOrdinal("HoTen")),
                    VaiTro = role,
                    TrangThai = reader.GetBoolean(reader.GetOrdinal("TrangThai"))
                });
            }
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return items.AsReadOnly();
    }

    public async Task<GardenWriteResult> CreateAsync(
        int actingUserId, GardenInput input, CancellationToken cancellationToken = default)
    {
        ValidateInput(input);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(connection, transaction, actingUserId,
            Permission.ManageGreenhouses, null, cancellationToken).ConfigureAwait(false);
        if (actor.VaiTro != RoleEnum.Admin || actor.NhaKinhID.HasValue)
            throw new UnauthorizedAccessException("Chỉ Admin tổng mới được thêm nhà kính.");
        if (await NameExistsAsync(connection, transaction, input.TenNhaKinh, null, cancellationToken).ConfigureAwait(false))
            return new(GardenWriteStatus.DuplicateName);
        if (input.AdminID is int managerId &&
            !await IsActiveManagerAsync(connection, transaction, managerId, cancellationToken).ConfigureAwait(false))
            return new(GardenWriteStatus.InvalidManager);
        const string sql = @"
            INSERT INTO public.nha_kinh (ten_nha_kinh, vi_tri, ma_quan_tri_vien)
            VALUES (@name, @location, @managerId) RETURNING ma_nha_kinh::integer;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddInputParameters(command, input);
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (result is not int id) throw new InvalidOperationException("Database không trả về mã nhà kính mới.");
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new(GardenWriteStatus.Success, id);
    }

    public async Task<GardenWriteResult> UpdateAsync(
        int actingUserId, int greenhouseId, GardenInput input, CancellationToken cancellationToken = default)
    {
        if (greenhouseId <= 0) throw new ArgumentOutOfRangeException(nameof(greenhouseId));
        ValidateInput(input);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await UserRepository.RequireAccessAsync(connection, transaction, actingUserId,
            Permission.ManageGreenhouses, greenhouseId, cancellationToken).ConfigureAwait(false);
        // NULL AdminID trả DBNull; ExecuteScalar=null nghĩa là bản ghi không tồn tại.
        object? oldManager;
        await using (var lookup = new NpgsqlCommand(@"
            SELECT ma_quan_tri_vien::integer FROM public.nha_kinh WHERE ma_nha_kinh = @id FOR UPDATE;",
            connection, transaction))
        {
            lookup.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = greenhouseId });
            oldManager = await lookup.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        }
        if (oldManager is null) return new(GardenWriteStatus.NotFound);
        int? previousManagerId = oldManager is int oldId ? oldId : null;
        if (await NameExistsAsync(connection, transaction, input.TenNhaKinh, greenhouseId, cancellationToken).ConfigureAwait(false))
            return new(GardenWriteStatus.DuplicateName);
        // Chỉ xác minh người quản lý mới; giữ nguyên lựa chọn cũ kể cả tài khoản đã ngừng hoạt động.
        if (input.AdminID is int managerId && input.AdminID != previousManagerId &&
            !await IsActiveManagerAsync(connection, transaction, managerId, cancellationToken).ConfigureAwait(false))
            return new(GardenWriteStatus.InvalidManager);
        const string sql = @"
            UPDATE public.nha_kinh
            SET ten_nha_kinh = @name, vi_tri = @location, ma_quan_tri_vien = @managerId
            WHERE ma_nha_kinh = @id;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddInputParameters(command, input);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = greenhouseId });
        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (affected != 1) return new(GardenWriteStatus.NotFound);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new(GardenWriteStatus.Success, greenhouseId);
    }

    public enum GardenWriteStatus { Success = 1, NotFound = 2, DuplicateName = 3, InvalidManager = 4 }
    public sealed record GardenWriteResult(GardenWriteStatus Status, int? GreenhouseId = null);

    /// <summary>
    /// Nhân viên có FK phân công về nhà kính, gồm cả tài khoản ngừng hoạt động.
    /// Người quản lý chỉ có NhaKinh.AdminID được đọc riêng bằng GardenDto.
    /// Bảng liên quan của Admin không truy vấn email hoặc số điện thoại.
    /// </summary>
    public Task<IReadOnlyList<GardenStaffItem>> GetEmployeesAsync(
        int actingUserId, int greenhouseId, int pageNumber = 1, int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        ReadRelatedPageAsync(actingUserId, greenhouseId, pageNumber, pageSize,
            BuildEmployeesSql, ReadStaffItem, cancellationToken);

    /// <summary>
    /// Chỉ KTV được đọc danh sách các KTV khác đang gắn với cùng nhà kính; email và điện thoại chỉ có trong kết quả này.
    /// </summary>
    public Task<IReadOnlyList<GardenStaffItem>> GetTechnicianColleaguesAsync(
        int actingUserId, int greenhouseId, int pageNumber = 1, int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        ReadRelatedPageAsync(actingUserId, greenhouseId, pageNumber, pageSize,
            BuildTechnicianColleaguesSql, ReadTechnicianColleagueItem, cancellationToken, requireTechnician: true);

    public Task<IReadOnlyList<GardenSeasonItem>> GetSeasonsAsync(
        int actingUserId, int greenhouseId, int pageNumber = 1, int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        ReadRelatedPageAsync(actingUserId, greenhouseId, pageNumber, pageSize,
            BuildSeasonsSql, ReadSeasonItem, cancellationToken);

    /// <summary>
    /// Toàn bộ loại thiết bị trong ThietBi, gồm cảm biến nếu chúng được lưu trong bảng này.
    /// Nếu có bảng CamBien riêng thì báo thiếu hợp đồng DTO; không âm thầm bỏ qua bảng đó.
    /// Không đọc chuỗi số đo DuLieuCamBien hoặc triển khai nghiệp vụ IoT.
    /// </summary>
    public Task<IReadOnlyList<GardenDeviceItem>> GetDevicesAsync(
        int actingUserId, int greenhouseId, int pageNumber = 1, int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        ReadRelatedPageAsync(actingUserId, greenhouseId, pageNumber, pageSize,
            BuildDevicesSql, ReadDeviceItem, cancellationToken);

    /// <summary>
    /// Công việc theo FK của chính CongViec, hoặc CongViec -> MuaVu -> NhaKinh.
    /// Không dùng NguoiDung.NhaKinhID để xác định nhà kính của công việc lịch sử.
    /// </summary>
    public Task<IReadOnlyList<GardenTaskItem>> GetTasksAsync(
        int actingUserId, int greenhouseId, int pageNumber = 1, int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        ReadRelatedPageAsync(actingUserId, greenhouseId, pageNumber, pageSize,
            BuildTasksSql, ReadTaskItem, cancellationToken);

    private static async Task<IReadOnlyList<T>> ReadRelatedPageAsync<T>(
        int actingUserId, int greenhouseId, int pageNumber, int pageSize,
        Func<RelatedSchema, string> buildSql, Func<NpgsqlDataReader, T> map,
        CancellationToken cancellationToken, bool requireTechnician = false)
    {
        if (actingUserId <= 0) throw new ArgumentOutOfRangeException(nameof(actingUserId));
        if (greenhouseId <= 0) throw new ArgumentOutOfRangeException(nameof(greenhouseId));
        if (pageNumber <= 0) throw new ArgumentOutOfRangeException(nameof(pageNumber));
        if (pageSize <= 0 || pageSize > 200) throw new ArgumentOutOfRangeException(nameof(pageSize), "Cỡ trang phải từ 1 đến 200.");
        long offset = (long)(pageNumber - 1) * pageSize;

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(
            System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(connection, transaction,
            actingUserId, Permission.ViewGreenhouses, greenhouseId, cancellationToken).ConfigureAwait(false);
        if (requireTechnician && actor.VaiTro != RoleEnum.Technician)
            throw new UnauthorizedAccessException("Chỉ kỹ thuật viên được xem danh sách đồng nghiệp.");
        RelatedSchema schema = await ReadRelatedSchemaAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        schema.RequireColumns("nha_kinh", "ma_nha_kinh");
        // Xây truy vấn sau khi xác minh schema. Bảng/cột/FK thiếu luôn là lỗi, kể cả chưa có dữ liệu.
        string sql = buildSql(schema);
        await using (var exists = new NpgsqlCommand(@"
            SELECT ma_nha_kinh::integer FROM public.nha_kinh
            WHERE ma_nha_kinh = @greenhouseId FOR KEY SHARE;", connection, transaction))
        {
            exists.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Integer) { Value = greenhouseId });
            if (await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not int)
                throw new KeyNotFoundException("Nhà kính được yêu cầu không còn tồn tại.");
        }
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddScopeParameters(command, actor);
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Integer) { Value = greenhouseId });
        if (requireTechnician)
            command.Parameters.Add(new NpgsqlParameter("actingUserId", NpgsqlDbType.Integer) { Value = actingUserId });
        command.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = pageSize });
        command.Parameters.Add(new NpgsqlParameter("offset", NpgsqlDbType.Bigint) { Value = offset });
        var items = new List<T>();
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) items.Add(map(reader));
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return items.AsReadOnly();
        // Không catch lỗi kết nối, SQL, schema hoặc cancellation để biến chúng thành danh sách rỗng.
    }

    private static string BuildEmployeesSql(RelatedSchema schema)
    {
        schema.RequireColumns("nguoi_dung", "ma_nguoi_dung", "ho_va_ten", "vai_tro", "trang_thai");
        RelatedForeignKey house = schema.RequireReference("nguoi_dung", "nha_kinh", "ma_nha_kinh");
        return $@"
            SELECT u.ma_nguoi_dung::integer AS ""NguoiDungID"", u.ho_va_ten AS ""HoTen"",
                   u.vai_tro::text AS ""VaiTro"", (u.trang_thai = 'hoat_dong') AS ""TrangThai""
            FROM public.nguoi_dung AS u
            WHERE u.{QuoteRelatedIdentifier(house.FromColumn)} = @greenhouseId
              AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY u.ho_va_ten, u.ma_nguoi_dung
            LIMIT @limit OFFSET @offset;";
    }

    private static string BuildTechnicianColleaguesSql(RelatedSchema schema)
    {
        schema.RequireColumns("nguoi_dung", "ma_nguoi_dung", "ho_va_ten", "email", "so_dien_thoai", "vai_tro", "trang_thai");
        RelatedForeignKey house = schema.RequireReference("nguoi_dung", "nha_kinh", "ma_nha_kinh");
        return $@"
            SELECT u.ma_nguoi_dung::integer AS ""NguoiDungID"", u.ho_va_ten AS ""HoTen"",
                   u.email AS ""Email"", u.so_dien_thoai AS ""SoDienThoai"",
                   u.vai_tro::text AS ""VaiTro"", (u.trang_thai = 'hoat_dong') AS ""TrangThai""
            FROM public.nguoi_dung AS u
            WHERE u.{QuoteRelatedIdentifier(house.FromColumn)} = @greenhouseId
              AND u.ma_nguoi_dung <> @actingUserId
              AND LOWER(u.vai_tro::text) = 'ktv'
              AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY u.ho_va_ten, u.ma_nguoi_dung
            LIMIT @limit OFFSET @offset;";
    }

    private static string BuildSeasonsSql(RelatedSchema schema)
    {
        schema.RequireColumns("mua_vu", "ma_mua_vu", "ngay_bat_dau", "ngay_ket_thuc", "trang_thai");
        schema.RequireColumns("cay_trong", "ma_cay_trong", "ten_cay_trong");
        RelatedForeignKey house = schema.RequireReference("mua_vu", "nha_kinh", "ma_nha_kinh");
        RelatedForeignKey plant = schema.RequireReference("mua_vu", "cay_trong", "ma_cay_trong");
        return $@"
            SELECT s.ma_mua_vu::integer AS ""MuaVuID"", s.{QuoteRelatedIdentifier(house.FromColumn)}::integer AS ""NhaKinhID"",
                   s.{QuoteRelatedIdentifier(plant.FromColumn)}::integer AS ""CayTrongID"", p.ten_cay_trong AS ""TenCay"",
                   s.ngay_bat_dau AS ""NgayBatDau"", s.ngay_ket_thuc AS ""NgayKetThuc"", s.trang_thai::text AS ""TrangThai""
            FROM public.mua_vu AS s
            LEFT JOIN public.cay_trong AS p ON p.ma_cay_trong = s.{QuoteRelatedIdentifier(plant.FromColumn)}
            WHERE s.{QuoteRelatedIdentifier(house.FromColumn)} = @greenhouseId
              AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY s.ngay_bat_dau DESC, s.ma_mua_vu DESC
            LIMIT @limit OFFSET @offset;";
    }

    private static string BuildDevicesSql(RelatedSchema schema)
    {
        if (schema.HasTable("cam_bien"))
            throw RelatedSchemaError("Có bảng public.cam_bien riêng nhưng chưa có DTO/hợp đồng ánh xạ cảm biến riêng. " +
                "GardenDeviceItem chỉ mô tả ThietBi; cần chốt hợp đồng CamBien trước khi đọc danh sách kết hợp.");
        schema.RequireColumns("thiet_bi", "ma_thiet_bi", "ten_thiet_bi", "loai_thiet_bi",
            "vi_tri_lap_dat", "ma_arduino", "trang_thai_ket_noi");
        RelatedForeignKey house = schema.RequireReference("thiet_bi", "nha_kinh", "ma_nha_kinh");
        return $@"
            SELECT d.ma_thiet_bi::integer AS ""ThietBiID"", d.{QuoteRelatedIdentifier(house.FromColumn)}::integer AS ""NhaKinhID"",
                   d.ten_thiet_bi AS ""TenThietBi"", d.loai_thiet_bi::text AS ""LoaiThietBi"", d.vi_tri_lap_dat AS ""ViTriLapDat"",
                   d.ma_arduino AS ""MaArduino"", d.trang_thai_ket_noi::text AS ""TrangThaiKetNoi""
            FROM public.thiet_bi AS d
            WHERE d.{QuoteRelatedIdentifier(house.FromColumn)} = @greenhouseId
              AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY d.ten_thiet_bi, d.ma_thiet_bi
            LIMIT @limit OFFSET @offset;";
    }

    private static string BuildTasksSql(RelatedSchema schema)
    {
        schema.RequireColumns("cong_viec", "ma_cong_viec", "tieu_de", "ma_nguoi_tao", "ma_nguoi_thuc_hien",
            "ngay_giao", "han_hoan_thanh", "trang_thai", "trang_thai_phe_duyet");
        schema.RequireColumns("nguoi_dung", "ma_nguoi_dung", "ho_va_ten");
        schema.RequireReference("cong_viec", "nguoi_dung", "ma_nguoi_dung", "ma_nguoi_tao");
        schema.RequireReference("cong_viec", "nguoi_dung", "ma_nguoi_dung", "ma_nguoi_thuc_hien");
        RelatedForeignKey? direct = schema.FindReference("cong_viec", "nha_kinh", "ma_nha_kinh");
        string houseColumn;
        string fromClause;
        if (direct is not null)
        {
            // FK trực tiếp trên công việc là quan hệ nhà kính của bản ghi đó.
            houseColumn = "t." + QuoteRelatedIdentifier(direct.FromColumn);
            fromClause = @"FROM public.cong_viec AS t";
        }
        else
        {
            schema.RequireColumns("mua_vu", "ma_mua_vu");
            RelatedForeignKey season = schema.RequireReference("cong_viec", "mua_vu", "ma_mua_vu");
            RelatedForeignKey house = schema.RequireReference("mua_vu", "nha_kinh", "ma_nha_kinh");
            houseColumn = "s." + QuoteRelatedIdentifier(house.FromColumn);
            fromClause = $@"FROM public.cong_viec AS t
                JOIN public.mua_vu AS s ON s.ma_mua_vu = t.{QuoteRelatedIdentifier(season.FromColumn)}";
        }
        return $@"
            SELECT t.ma_cong_viec::integer AS ""CongViecID"", {houseColumn}::integer AS ""NhaKinhID"", t.tieu_de AS ""TieuDe"",
                   t.ma_nguoi_tao::integer AS ""NguoiTaoID"", creator.ho_va_ten AS ""TenNguoiTao"",
                   t.ma_nguoi_thuc_hien::integer AS ""NguoiNhanID"", recipient.ho_va_ten AS ""TenNguoiNhan"",
                   t.ngay_giao::timestamptz AS ""NgayGiao"", t.han_hoan_thanh::timestamptz AS ""HanHoanThanh"",
                   t.trang_thai::text AS ""TrangThai"", t.trang_thai_phe_duyet::text AS ""TrangThaiDuyet""
            {fromClause}
            LEFT JOIN public.nguoi_dung AS creator ON creator.ma_nguoi_dung = t.ma_nguoi_tao
            LEFT JOIN public.nguoi_dung AS recipient ON recipient.ma_nguoi_dung = t.ma_nguoi_thuc_hien
            WHERE {houseColumn} = @greenhouseId AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY t.ngay_giao DESC, t.ma_cong_viec DESC
            LIMIT @limit OFFSET @offset;";
    }

    private static readonly string[] RelatedTableNames =
        { "nha_kinh", "nguoi_dung", "mua_vu", "cay_trong", "thiet_bi", "cong_viec", "cam_bien" };

    private static async Task<RelatedSchema> ReadRelatedSchemaAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        // Một truy vấn metadata cho toàn bộ bảng/cột và các FK đơn; không truy vấn theo từng bản ghi.
        const string sql = @"
            SELECT t.relname AS ""Bang"", a.attname AS ""Cot"",
                   target_ns.nspname AS ""SchemaDich"", target.relname AS ""BangDich"",
                   target_a.attname AS ""CotDich""
            FROM pg_catalog.pg_class AS t
            JOIN pg_catalog.pg_namespace AS ns ON ns.oid = t.relnamespace
            JOIN pg_catalog.pg_attribute AS a ON a.attrelid = t.oid AND a.attnum > 0 AND NOT a.attisdropped
            LEFT JOIN pg_catalog.pg_constraint AS fk ON fk.conrelid = t.oid AND fk.contype = 'f'
                AND cardinality(fk.conkey) = 1 AND fk.conkey[1] = a.attnum
            LEFT JOIN pg_catalog.pg_class AS target ON target.oid = fk.confrelid
            LEFT JOIN pg_catalog.pg_namespace AS target_ns ON target_ns.oid = target.relnamespace
            LEFT JOIN pg_catalog.pg_attribute AS target_a ON target_a.attrelid = target.oid
                AND target_a.attnum = fk.confkey[1] AND NOT target_a.attisdropped
            WHERE ns.nspname = 'public' AND t.relname = ANY(@tables)
              AND t.relkind IN ('r', 'p', 'v', 'm', 'f')
            ORDER BY t.relname, a.attnum;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("tables", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = RelatedTableNames });
        var schema = new RelatedSchema();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string table = reader.GetString(0);
            string column = reader.GetString(1);
            schema.AddColumn(table, column);
            if (!reader.IsDBNull(2) && reader.GetString(2) == "public" && !reader.IsDBNull(3) && !reader.IsDBNull(4))
                schema.AddReference(new RelatedForeignKey(table, column, reader.GetString(3), reader.GetString(4)));
        }
        return schema;
    }

    private sealed record RelatedForeignKey(string FromTable, string FromColumn, string ToTable, string ToColumn);

    private sealed class RelatedSchema
    {
        private readonly Dictionary<string, HashSet<string>> columns = new(StringComparer.Ordinal);
        private readonly List<RelatedForeignKey> references = new();

        public bool HasTable(string table) => columns.ContainsKey(table);
        public void AddColumn(string table, string column)
        {
            if (!columns.TryGetValue(table, out HashSet<string>? names))
            {
                names = new HashSet<string>(StringComparer.Ordinal);
                columns.Add(table, names);
            }
            names.Add(column);
        }
        public void AddReference(RelatedForeignKey reference)
        {
            if (!references.Contains(reference)) references.Add(reference);
        }
        public void RequireColumns(string table, params string[] required)
        {
            if (!columns.TryGetValue(table, out HashSet<string>? names))
                throw RelatedSchemaError("Thiếu bảng public." + QuoteRelatedIdentifier(table) + ".", "42P01");
            var missing = new List<string>();
            foreach (string name in required) if (!names.Contains(name)) missing.Add(name);
            if (missing.Count > 0)
                throw RelatedSchemaError("Thiếu cột trong public." + QuoteRelatedIdentifier(table) + ": " +
                    string.Join(", ", missing) + ".", "42703");
        }
        public RelatedForeignKey? FindReference(string table, string target, string targetColumn, string? sourceColumn = null)
        {
            RelatedForeignKey? found = null;
            foreach (RelatedForeignKey reference in references)
            {
                if (reference.FromTable != table || reference.ToTable != target || reference.ToColumn != targetColumn
                    || (sourceColumn is not null && reference.FromColumn != sourceColumn)) continue;
                if (found is not null)
                    throw RelatedSchemaError("Có nhiều khóa ngoại từ " + table + " tới " + target +
                        "." + targetColumn + "; cần chốt quan hệ sử dụng, không tự chọn một khóa.");
                found = reference;
            }
            return found;
        }
        public RelatedForeignKey RequireReference(string table, string target, string targetColumn, string? sourceColumn = null) =>
            FindReference(table, target, targetColumn, sourceColumn)
            ?? throw RelatedSchemaError("Thiếu quan hệ khóa ngoại đơn: public." + table +
                (sourceColumn is null ? "" : "." + sourceColumn) + " -> public." + target + "." + targetColumn + ".");
    }

    private static string QuoteRelatedIdentifier(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";

    // Exception theo quy ước tầng dữ liệu hiện có: Service có thể dùng SqlState và MessageText.
    // Message chỉ chứa tên schema/bảng/cột/hợp đồng, không chứa dữ liệu người dùng hoặc connection.
    private static PostgresException RelatedSchemaError(string message, string sqlState = "0A000") =>
        new(message, "ERROR", "ERROR", sqlState);

    private static GardenStaffItem ReadStaffItem(NpgsqlDataReader reader)
    {
        string rawRole = ReadRelatedRequired<string>(reader, "VaiTro");
        if (!RoleMapper.TryParse(rawRole, out RoleEnum role)) throw new InvalidRoleException(rawRole);
        return new GardenStaffItem
        {
            NguoiDungID = ReadRelatedRequired<int>(reader, "NguoiDungID"),
            HoTen = ReadRelatedRequired<string>(reader, "HoTen"),
            VaiTro = role,
            TrangThai = ReadRelatedRequired<bool>(reader, "TrangThai")
        };
    }

    private static GardenStaffItem ReadTechnicianColleagueItem(NpgsqlDataReader reader)
    {
        GardenStaffItem item = ReadStaffItem(reader);
        int phoneOrdinal = reader.GetOrdinal("SoDienThoai");
        return item with
        {
            Email = ReadRelatedRequired<string>(reader, "Email"),
            SoDienThoai = reader.IsDBNull(phoneOrdinal) ? null : ReadRelatedRequired<string>(reader, "SoDienThoai")
        };
    }

    private static GardenSeasonItem ReadSeasonItem(NpgsqlDataReader reader) => new()
    {
        MuaVuID = ReadRelatedRequired<int>(reader, "MuaVuID"),
        NhaKinhID = ReadRelatedRequired<int>(reader, "NhaKinhID"),
        CayTrongID = ReadRelatedRequired<int>(reader, "CayTrongID"),
        TenCay = ReadRelatedRequired<string>(reader, "TenCay"),
        NgayBatDau = ReadRelatedRequired<DateOnly>(reader, "NgayBatDau"),
        NgayKetThuc = reader.IsDBNull(reader.GetOrdinal("NgayKetThuc"))
            ? null : ReadRelatedRequired<DateOnly>(reader, "NgayKetThuc"),
        TrangThai = ReadRelatedRequired<string>(reader, "TrangThai")
    };

    private static GardenDeviceItem ReadDeviceItem(NpgsqlDataReader reader) => new()
    {
        ThietBiID = ReadRelatedRequired<int>(reader, "ThietBiID"),
        NhaKinhID = ReadRelatedRequired<int>(reader, "NhaKinhID"),
        TenThietBi = ReadRelatedRequired<string>(reader, "TenThietBi"),
        LoaiThietBi = ReadRelatedRequired<string>(reader, "LoaiThietBi"),
        ViTriLapDat = reader.IsDBNull(reader.GetOrdinal("ViTriLapDat"))
            ? null : ReadRelatedRequired<string>(reader, "ViTriLapDat"),
        MaArduino = ReadRelatedRequired<string>(reader, "MaArduino"),
        TrangThaiKetNoi = ReadRelatedRequired<string>(reader, "TrangThaiKetNoi")
    };

    private static GardenTaskItem ReadTaskItem(NpgsqlDataReader reader) => new()
    {
        CongViecID = ReadRelatedRequired<int>(reader, "CongViecID"),
        NhaKinhID = ReadRelatedRequired<int>(reader, "NhaKinhID"),
        TieuDe = ReadRelatedRequired<string>(reader, "TieuDe"),
        NguoiTaoID = ReadRelatedRequired<int>(reader, "NguoiTaoID"),
        TenNguoiTao = ReadRelatedRequired<string>(reader, "TenNguoiTao"),
        NguoiNhanID = ReadRelatedRequired<int>(reader, "NguoiNhanID"),
        TenNguoiNhan = ReadRelatedRequired<string>(reader, "TenNguoiNhan"),
        NgayGiao = ReadRelatedUtc(reader, "NgayGiao"),
        HanHoanThanh = ReadRelatedUtc(reader, "HanHoanThanh"),
        TrangThai = ReadRelatedRequired<string>(reader, "TrangThai"),
        TrangThaiDuyet = ReadRelatedRequired<string>(reader, "TrangThaiDuyet")
    };

    private static T ReadRelatedRequired<T>(NpgsqlDataReader reader, string column)
    {
        int ordinal = reader.GetOrdinal(column);
        if (reader.IsDBNull(ordinal))
            throw RelatedSchemaError("Cột " + column + " trả NULL hoặc thiếu bản ghi liên quan; DTO hiện tại yêu cầu có giá trị.");
        try { return reader.GetFieldValue<T>(ordinal); }
        catch (InvalidCastException)
        {
            throw RelatedSchemaError("Kiểu dữ liệu của cột " + column + " không tương thích với DTO đã chốt.");
        }
    }

    private static DateTime ReadRelatedUtc(NpgsqlDataReader reader, string column) =>
        ReadRelatedRequired<DateTimeOffset>(reader, column).UtcDateTime;

    private static void ValidateInput(GardenInput input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (string.IsNullOrWhiteSpace(input.TenNhaKinh)) throw new ArgumentException("Tên nhà kính không được trống.", nameof(input));
        if (input.AdminID is <= 0) throw new ArgumentException("Mã người quản lý không hợp lệ.", nameof(input));
    }

    private static async Task<bool> NameExistsAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string name, int? excludedId,
        CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT EXISTS (SELECT 1 FROM public.nha_kinh
                WHERE ten_nha_kinh = @name AND (@excludedId IS NULL OR ma_nha_kinh <> @excludedId));";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Varchar) { Value = name });
        command.Parameters.Add(new NpgsqlParameter("excludedId", NpgsqlDbType.Integer) { Value = (object?)excludedId ?? DBNull.Value });
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is true;
    }

    private static async Task<bool> IsActiveManagerAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, int managerId,
        CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT vai_tro::text AS ""VaiTro"", (trang_thai = 'hoat_dong') AS ""TrangThai""
            FROM public.nguoi_dung WHERE ma_nguoi_dung = @id FOR SHARE;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = managerId });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            && reader.GetBoolean(reader.GetOrdinal("TrangThai"))
            && RoleMapper.TryParse(reader.GetString(reader.GetOrdinal("VaiTro")), out RoleEnum role)
            && role == RoleEnum.Admin;
    }

    private static void AddDirectoryScopeParameters(NpgsqlCommand command, UserAssignmentInfo actor)
    {
        command.Parameters.Add(new NpgsqlParameter("canViewAll", NpgsqlDbType.Boolean)
        {
            Value = actor.VaiTro == RoleEnum.Admin
                && (actor.NhaKinhID is null || actor.NhaKinhID > 0)
        });
        command.Parameters.Add(new NpgsqlParameter("scopeGid", NpgsqlDbType.Integer)
        {
            Value = (object?)actor.NhaKinhID ?? DBNull.Value
        });
    }

    private static void AddScopeParameters(NpgsqlCommand command, UserAssignmentInfo actor)
    {
        command.Parameters.Add(new NpgsqlParameter("isAdmin", NpgsqlDbType.Boolean)
        {
            Value = actor.VaiTro == RoleEnum.Admin && actor.NhaKinhID is null
        });
        command.Parameters.Add(new NpgsqlParameter("scopeGid", NpgsqlDbType.Integer) { Value = (object?)actor.NhaKinhID ?? DBNull.Value });
    }

    private static void AddInputParameters(NpgsqlCommand command, GardenInput input)
    {
        command.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Varchar) { Value = input.TenNhaKinh });
        command.Parameters.Add(new NpgsqlParameter("location", NpgsqlDbType.Varchar) { Value = (object?)input.ViTri ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("managerId", NpgsqlDbType.Integer) { Value = (object?)input.AdminID ?? DBNull.Value });
    }

    private static GardenDto ReadGarden(NpgsqlDataReader reader)
    {
        int locationOrdinal = reader.GetOrdinal("ViTri");
        int managerOrdinal = reader.GetOrdinal("AdminID");
        int managerNameOrdinal = reader.GetOrdinal("TenNguoiQuanLy");
        int managerEmailOrdinal = reader.GetOrdinal("EmailNguoiQuanLy");
        int managerPhoneOrdinal = reader.GetOrdinal("SoDienThoaiNguoiQuanLy");
        int assignedStaffOrdinal = reader.GetOrdinal("TenNhanVienDuocPhanCong");
        return new GardenDto
        {
            NhaKinhID = reader.GetInt32(reader.GetOrdinal("NhaKinhID")),
            TenNhaKinh = reader.GetString(reader.GetOrdinal("TenNhaKinh")),
            ViTri = reader.IsDBNull(locationOrdinal) ? null : reader.GetString(locationOrdinal),
            AdminID = reader.IsDBNull(managerOrdinal) ? null : reader.GetInt32(managerOrdinal),
            TenNguoiQuanLy = reader.IsDBNull(managerNameOrdinal) ? null : reader.GetString(managerNameOrdinal),
            EmailNguoiQuanLy = reader.IsDBNull(managerEmailOrdinal) ? null : reader.GetString(managerEmailOrdinal),
            SoDienThoaiNguoiQuanLy = reader.IsDBNull(managerPhoneOrdinal) ? null : reader.GetString(managerPhoneOrdinal),
            TenNhanVienDuocPhanCong = reader.IsDBNull(assignedStaffOrdinal) ? null : reader.GetString(assignedStaffOrdinal)
        };
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
