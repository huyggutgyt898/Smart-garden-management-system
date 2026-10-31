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
        SELECT g.""NhaKinhID"", g.""TenNhaKinh"", g.""ViTri"", g.""AdminID"",
               m.""HoTen"" AS ""TenNguoiQuanLy"", assigned.""TenNhanVienDuocPhanCong""
        FROM public.""NhaKinh"" AS g
        LEFT JOIN public.""NguoiDung"" AS m ON m.""NguoiDungID"" = g.""AdminID""
        LEFT JOIN LATERAL (
            SELECT string_agg(employee.""HoTen"", ', ' ORDER BY employee.""HoTen"", employee.""NguoiDungID"")
                AS ""TenNhanVienDuocPhanCong""
            FROM public.""NguoiDung"" AS employee
            WHERE employee.""NhaKinhID"" = g.""NhaKinhID""
        ) AS assigned ON TRUE";

    public async Task<IReadOnlyList<GardenDto>> GetListAsync(
        int actingUserId, string? keyword = null, CancellationToken cancellationToken = default)
    {   
        const string sql = GardenSelect + @"
            WHERE (@isAdmin OR g.""NhaKinhID"" = @scopeGid)
              AND (@keyword IS NULL OR g.""TenNhaKinh"" ILIKE @keyword OR g.""ViTri"" ILIKE @keyword)
            ORDER BY g.""TenNhaKinh"", g.""NhaKinhID"";";
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(connection, transaction,
            actingUserId, Permission.ViewGreenhouses, null, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddScopeParameters(command, actor);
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
            WHERE g.""NhaKinhID"" = @id AND (@isAdmin OR g.""NhaKinhID"" = @scopeGid);";
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        UserAssignmentInfo actor = await UserRepository.RequireAccessAsync(connection, transaction,
            actingUserId, Permission.ViewGreenhouses, greenhouseId, cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddScopeParameters(command, actor);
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
            SELECT ""NguoiDungID"", ""HoTen"", ""VaiTro""::text AS ""VaiTro"", ""TrangThai""
            FROM public.""NguoiDung"" WHERE ""TrangThai"" = TRUE
            ORDER BY ""HoTen"", ""NguoiDungID"";";
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
        await UserRepository.RequireAccessAsync(connection, transaction, actingUserId,
            Permission.ManageGreenhouses, null, cancellationToken).ConfigureAwait(false);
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
        await UserRepository.RequireAccessAsync(connection, transaction, actingUserId,
            Permission.ManageGreenhouses, null, cancellationToken).ConfigureAwait(false);
        if (await NameExistsAsync(connection, transaction, input.TenNhaKinh, null, cancellationToken).ConfigureAwait(false))
            return new(GardenWriteStatus.DuplicateName);
        if (input.AdminID is int managerId &&
            !await IsActiveManagerAsync(connection, transaction, managerId, cancellationToken).ConfigureAwait(false))
            return new(GardenWriteStatus.InvalidManager);
        const string sql = @"
            INSERT INTO public.""NhaKinh"" (""TenNhaKinh"", ""ViTri"", ""AdminID"")
            VALUES (@name, @location, @managerId) RETURNING ""NhaKinhID"";";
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
            Permission.ManageGreenhouses, null, cancellationToken).ConfigureAwait(false);
        // NULL AdminID trả DBNull; ExecuteScalar=null nghĩa là bản ghi không tồn tại.
        object? oldManager;
        await using (var lookup = new NpgsqlCommand(@"
            SELECT ""AdminID"" FROM public.""NhaKinh"" WHERE ""NhaKinhID"" = @id FOR UPDATE;",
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
            UPDATE public.""NhaKinh""
            SET ""TenNhaKinh"" = @name, ""ViTri"" = @location, ""AdminID"" = @managerId
            WHERE ""NhaKinhID"" = @id;";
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
    /// Không SELECT mật khẩu, email, số điện thoại; hai trường liên hệ trong DTO luôn NULL.
    /// </summary>
    public Task<IReadOnlyList<GardenStaffItem>> GetEmployeesAsync(
        int actingUserId, int greenhouseId, int pageNumber = 1, int pageSize = 50,
        CancellationToken cancellationToken = default) =>
        ReadRelatedPageAsync(actingUserId, greenhouseId, pageNumber, pageSize,
            BuildEmployeesSql, ReadStaffItem, cancellationToken);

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
        CancellationToken cancellationToken)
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
        RelatedSchema schema = await ReadRelatedSchemaAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        schema.RequireColumns("NhaKinh", "NhaKinhID");
        // Xây truy vấn sau khi xác minh schema. Bảng/cột/FK thiếu luôn là lỗi, kể cả chưa có dữ liệu.
        string sql = buildSql(schema);
        await using (var exists = new NpgsqlCommand(@"
            SELECT ""NhaKinhID"" FROM public.""NhaKinh""
            WHERE ""NhaKinhID"" = @greenhouseId FOR KEY SHARE;", connection, transaction))
        {
            exists.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Integer) { Value = greenhouseId });
            if (await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is not int)
                throw new KeyNotFoundException("Nhà kính được yêu cầu không còn tồn tại.");
        }
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        AddScopeParameters(command, actor);
        command.Parameters.Add(new NpgsqlParameter("greenhouseId", NpgsqlDbType.Integer) { Value = greenhouseId });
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
        schema.RequireColumns("NguoiDung", "NguoiDungID", "HoTen", "VaiTro", "TrangThai");
        RelatedForeignKey house = schema.RequireReference("NguoiDung", "NhaKinh", "NhaKinhID");
        return $@"
            SELECT u.""NguoiDungID"", u.""HoTen"", u.""VaiTro""::text AS ""VaiTro"", u.""TrangThai""
            FROM public.""NguoiDung"" AS u
            WHERE u.{QuoteRelatedIdentifier(house.FromColumn)} = @greenhouseId
              AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY u.""HoTen"", u.""NguoiDungID""
            LIMIT @limit OFFSET @offset;";
    }

    private static string BuildSeasonsSql(RelatedSchema schema)
    {
        schema.RequireColumns("MuaVu", "MuaVuID", "NgayBatDau", "NgayKetThuc", "TrangThai");
        schema.RequireColumns("CayTrong", "CayTrongID", "TenCay");
        RelatedForeignKey house = schema.RequireReference("MuaVu", "NhaKinh", "NhaKinhID");
        RelatedForeignKey plant = schema.RequireReference("MuaVu", "CayTrong", "CayTrongID");
        return $@"
            SELECT s.""MuaVuID"", s.{QuoteRelatedIdentifier(house.FromColumn)} AS ""NhaKinhID"",
                   s.{QuoteRelatedIdentifier(plant.FromColumn)} AS ""CayTrongID"", p.""TenCay"",
                   s.""NgayBatDau"", s.""NgayKetThuc"", s.""TrangThai""::text AS ""TrangThai""
            FROM public.""MuaVu"" AS s
            LEFT JOIN public.""CayTrong"" AS p ON p.""CayTrongID"" = s.{QuoteRelatedIdentifier(plant.FromColumn)}
            WHERE s.{QuoteRelatedIdentifier(house.FromColumn)} = @greenhouseId
              AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY s.""NgayBatDau"" DESC, s.""MuaVuID"" DESC
            LIMIT @limit OFFSET @offset;";
    }

    private static string BuildDevicesSql(RelatedSchema schema)
    {
        if (schema.HasTable("CamBien"))
            throw RelatedSchemaError("Có bảng public.CamBien riêng nhưng chưa có DTO/hợp đồng ánh xạ cảm biến riêng. " +
                "GardenDeviceItem chỉ mô tả ThietBi; cần chốt hợp đồng CamBien trước khi đọc danh sách kết hợp.");
        schema.RequireColumns("ThietBi", "ThietBiID", "TenThietBi", "LoaiThietBi",
            "ViTriLapDat", "MaArduino", "TrangThaiKetNoi");
        RelatedForeignKey house = schema.RequireReference("ThietBi", "NhaKinh", "NhaKinhID");
        return $@"
            SELECT d.""ThietBiID"", d.{QuoteRelatedIdentifier(house.FromColumn)} AS ""NhaKinhID"",
                   d.""TenThietBi"", d.""LoaiThietBi""::text AS ""LoaiThietBi"", d.""ViTriLapDat"",
                   d.""MaArduino"", d.""TrangThaiKetNoi""::text AS ""TrangThaiKetNoi""
            FROM public.""ThietBi"" AS d
            WHERE d.{QuoteRelatedIdentifier(house.FromColumn)} = @greenhouseId
              AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY d.""TenThietBi"", d.""ThietBiID""
            LIMIT @limit OFFSET @offset;";
    }

    private static string BuildTasksSql(RelatedSchema schema)
    {
        schema.RequireColumns("CongViec", "CongViecID", "TieuDe", "NguoiTaoID", "NguoiNhanID",
            "NgayGiao", "HanHoanThanh", "TrangThai", "TrangThaiDuyet");
        schema.RequireColumns("NguoiDung", "NguoiDungID", "HoTen");
        schema.RequireReference("CongViec", "NguoiDung", "NguoiDungID", "NguoiTaoID");
        schema.RequireReference("CongViec", "NguoiDung", "NguoiDungID", "NguoiNhanID");
        RelatedForeignKey? direct = schema.FindReference("CongViec", "NhaKinh", "NhaKinhID");
        string houseColumn;
        string fromClause;
        if (direct is not null)
        {
            // FK trực tiếp trên công việc là quan hệ nhà kính của bản ghi đó.
            houseColumn = "t." + QuoteRelatedIdentifier(direct.FromColumn);
            fromClause = @"FROM public.""CongViec"" AS t";
        }
        else
        {
            schema.RequireColumns("MuaVu", "MuaVuID");
            RelatedForeignKey season = schema.RequireReference("CongViec", "MuaVu", "MuaVuID");
            RelatedForeignKey house = schema.RequireReference("MuaVu", "NhaKinh", "NhaKinhID");
            houseColumn = "s." + QuoteRelatedIdentifier(house.FromColumn);
            fromClause = $@"FROM public.""CongViec"" AS t
                JOIN public.""MuaVu"" AS s ON s.""MuaVuID"" = t.{QuoteRelatedIdentifier(season.FromColumn)}";
        }
        return $@"
            SELECT t.""CongViecID"", {houseColumn} AS ""NhaKinhID"", t.""TieuDe"",
                   t.""NguoiTaoID"", creator.""HoTen"" AS ""TenNguoiTao"",
                   t.""NguoiNhanID"", recipient.""HoTen"" AS ""TenNguoiNhan"",
                   t.""NgayGiao"", t.""HanHoanThanh"", t.""TrangThai""::text AS ""TrangThai"",
                   t.""TrangThaiDuyet""::text AS ""TrangThaiDuyet""
            {fromClause}
            LEFT JOIN public.""NguoiDung"" AS creator ON creator.""NguoiDungID"" = t.""NguoiTaoID""
            LEFT JOIN public.""NguoiDung"" AS recipient ON recipient.""NguoiDungID"" = t.""NguoiNhanID""
            WHERE {houseColumn} = @greenhouseId AND (@isAdmin OR @greenhouseId = @scopeGid)
            ORDER BY t.""NgayGiao"" DESC, t.""CongViecID"" DESC
            LIMIT @limit OFFSET @offset;";
    }

    private static readonly string[] RelatedTableNames =
        { "NhaKinh", "NguoiDung", "MuaVu", "CayTrong", "ThietBi", "CongViec", "CamBien" };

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
            SELECT EXISTS (SELECT 1 FROM public.""NhaKinh""
                WHERE ""TenNhaKinh"" = @name AND (@excludedId IS NULL OR ""NhaKinhID"" <> @excludedId));";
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
            SELECT ""VaiTro""::text AS ""VaiTro"", ""TrangThai""
            FROM public.""NguoiDung"" WHERE ""NguoiDungID"" = @id FOR SHARE;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = managerId });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            && reader.GetBoolean(reader.GetOrdinal("TrangThai"))
            && RoleMapper.TryParse(reader.GetString(reader.GetOrdinal("VaiTro")), out RoleEnum role)
            && role == RoleEnum.Admin;
    }

    private static void AddScopeParameters(NpgsqlCommand command, UserAssignmentInfo actor)
    {
        command.Parameters.Add(new NpgsqlParameter("isAdmin", NpgsqlDbType.Boolean) { Value = actor.VaiTro == RoleEnum.Admin });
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
        int assignedStaffOrdinal = reader.GetOrdinal("TenNhanVienDuocPhanCong");
        return new GardenDto
        {
            NhaKinhID = reader.GetInt32(reader.GetOrdinal("NhaKinhID")),
            TenNhaKinh = reader.GetString(reader.GetOrdinal("TenNhaKinh")),
            ViTri = reader.IsDBNull(locationOrdinal) ? null : reader.GetString(locationOrdinal),
            AdminID = reader.IsDBNull(managerOrdinal) ? null : reader.GetInt32(managerOrdinal),
            TenNguoiQuanLy = reader.IsDBNull(managerNameOrdinal) ? null : reader.GetString(managerNameOrdinal),
            TenNhanVienDuocPhanCong = reader.IsDBNull(assignedStaffOrdinal) ? null : reader.GetString(assignedStaffOrdinal)
        };
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
