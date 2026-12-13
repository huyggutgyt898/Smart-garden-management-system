using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;

namespace SmartFarm.Data.Repositories;

/// <summary>Chỉ truy cập database cho bảng public.nguoi_dung. Không xử lý UI, không chứa logic đăng nhập.</summary>
public class UserRepository
{
    // Chuyển role sang text để đọc được cả PostgreSQL enum lẫn varchar.
    private const string SelectColumns = @"
        ma_nguoi_dung AS ""NguoiDungID"",
        ho_va_ten AS ""HoTen"",
        ten_dang_nhap AS ""TenDangNhap"",
        mat_khau_hash AS ""MatKhauHash"",
        email AS ""Email"",
        vai_tro::text AS ""VaiTro"",
        ma_nha_kinh AS ""NhaKinhID"",
        (SELECT ten_nha_kinh FROM public.nha_kinh WHERE ma_nha_kinh = public.nguoi_dung.ma_nha_kinh) AS ""TenNhaKinh"",
        (trang_thai = 'hoat_dong') AS ""TrangThai""";

    /// <exception cref="InvalidRoleException">vai_tro trong database không phải admin/ktv.</exception>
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

    /// <exception cref="InvalidRoleException">vai_tro trong database không phải admin/ktv.</exception>
    public async Task<User?> FindByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT " + SelectColumns + @"
            FROM public.nguoi_dung
            WHERE ma_nguoi_dung = @id
            LIMIT 1;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = (long)userId });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Cập nhật hash mật khẩu của đúng một người dùng. Trả về true nếu có đúng 1 dòng được cập nhật.</summary>
    public async Task<bool> UpdatePasswordHashAsync(int userId, string newPasswordHash, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            UPDATE public.nguoi_dung
            SET mat_khau_hash = @hash
            WHERE ma_nguoi_dung = @id;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Varchar) { Value = newPasswordHash });
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = (long)userId });

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected == 1;
    }

    /// <summary>Cập nhật thông tin hồ sơ của một tài khoản đang hoạt động và trả về bản ghi mới.</summary>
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
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = (long)userId });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Cập nhật hash khi giá trị hiện tại chưa đổi, tránh ghi đè mật khẩu vừa được thay đổi đồng thời.</summary>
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
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = (long)userId });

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

    /// <exception cref="InvalidRoleException">vai_tro trong database không phải admin/ktv.</exception>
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
    /// Thêm tài khoản KTV mới (đang hoạt động, ma_nha_kinh = NULL cho tới khi admin gán nhà kính).
    /// Trả về ma_nguoi_dung mới. Nhãn enum vai_tro được dò từ database nếu cột là enum.
    /// </summary>
    /// <exception cref="PostgresException">SqlState 23505 khi trùng tên đăng nhập/email (nếu DB có ràng buộc UNIQUE).</exception>
    public async Task<int> InsertTechnicianAsync(string fullName, string username, string email,
        string passwordHash, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        string roleLabel = await ResolveTechnicianRoleLabelAsync(connection, cancellationToken).ConfigureAwait(false);

        string sql = @"
            INSERT INTO public.nguoi_dung
                (ho_va_ten, ten_dang_nhap, mat_khau_hash, email, vai_tro, ma_nha_kinh, trang_thai)
            VALUES
                (@fullName, @username, @hash, @email, @role, NULL, 'hoat_dong')
            RETURNING ma_nguoi_dung;";

        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("fullName", NpgsqlDbType.Varchar) { Value = fullName });
        command.Parameters.Add(new NpgsqlParameter("username", NpgsqlDbType.Varchar) { Value = username });
        command.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Varchar) { Value = passwordHash });
        command.Parameters.Add(new NpgsqlParameter("email", NpgsqlDbType.Varchar) { Value = email });
        // Unknown: để PostgreSQL tự suy ra kiểu (enum hoặc varchar) từ cột đích.
        command.Parameters.Add(new NpgsqlParameter("role", NpgsqlDbType.Unknown) { Value = roleLabel });

        object? id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt32(id);
    }

    private static async Task<bool> ExistsAsync(string sql, string value, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("v", NpgsqlDbType.Varchar) { Value = value });
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is true;
    }

    // Lấy nhãn enum thực tế của cột vai_tro mà RoleMapper nhận diện là ktv.
    private static async Task<string> ResolveTechnicianRoleLabelAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT e.enumlabel
            FROM pg_attribute a
            JOIN pg_enum e ON e.enumtypid = a.atttypid
            WHERE a.attrelid = 'public.nguoi_dung'::regclass
              AND a.attname = 'vai_tro' AND NOT a.attisdropped
            ORDER BY e.enumsortorder;";

        await using var command = new NpgsqlCommand(sql, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string label = reader.GetString(0);
            if (RoleMapper.TryParse(label, out RoleEnum role) && role == RoleEnum.Technician)
                return label;
        }
        // Cột varchar theo CSDL sử dụng nhãn KTV.
        return "ktv";
    }

    private static async Task<User?> ReadSingleAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) return null;

        int greenhouseOrdinal = reader.GetOrdinal("NhaKinhID");
        string? rawRole = reader.GetString(reader.GetOrdinal("VaiTro"));
        if (!RoleMapper.TryParse(rawRole, out RoleEnum role))
            throw new InvalidRoleException(rawRole);

        return new User
        {
            NguoiDungID = Convert.ToInt32(reader.GetInt64(reader.GetOrdinal("NguoiDungID"))),
            HoTen = reader.GetString(reader.GetOrdinal("HoTen")),
            TenDangNhap = reader.GetString(reader.GetOrdinal("TenDangNhap")),
            MatKhauHash = reader.GetString(reader.GetOrdinal("MatKhauHash")),
            Email = reader.GetString(reader.GetOrdinal("Email")),
            VaiTro = role,
            NhaKinhID = reader.IsDBNull(greenhouseOrdinal)
                ? null
                : Convert.ToInt32(reader.GetInt64(greenhouseOrdinal)),
            TenNhaKinh = reader.IsDBNull(reader.GetOrdinal("TenNhaKinh"))
                ? null
                : reader.GetString(reader.GetOrdinal("TenNhaKinh")),
            TrangThai = reader.GetBoolean(reader.GetOrdinal("TrangThai"))
        };
    }
}