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

/// <summary>Chỉ truy cập database cho bảng public."NguoiDung". Không xử lý UI, không chứa logic đăng nhập.</summary>
public class UserRepository
{
    // VaiTro là USER-DEFINED enum của PostgreSQL => ép sang text để nhận chuỗi rồi map an toàn trong C#.
    private const string SelectColumns = @"
        ""NguoiDungID"",
        ""HoTen"",
        ""TenDangNhap"",
        ""MatKhauHash"",
        ""Email"",
        ""VaiTro""::text AS ""VaiTro"",
        ""NhaKinhID"",
        ""TrangThai""";

    /// <exception cref="InvalidRoleException">VaiTro trong database không phải Admin/Technician.</exception>
    public async Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT " + SelectColumns + @"
            FROM public.""NguoiDung""
            WHERE LOWER(""TenDangNhap"") = LOWER(@username)
            ORDER BY (""TenDangNhap"" = @username) DESC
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
            FROM public.""NguoiDung""
            WHERE ""NguoiDungID"" = @id
            LIMIT 1;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = userId });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Cập nhật hash mật khẩu của đúng một người dùng. Trả về true nếu có đúng 1 dòng được cập nhật.</summary>
    public async Task<bool> UpdatePasswordHashAsync(int userId, string newPasswordHash, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            UPDATE public.""NguoiDung""
            SET ""MatKhauHash"" = @hash
            WHERE ""NguoiDungID"" = @id;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("hash", NpgsqlDbType.Varchar) { Value = newPasswordHash });
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = userId });

        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return affected == 1;
    }

    public async Task<bool> UsernameExistsAsync(string username, CancellationToken cancellationToken = default)
    {
        const string sql = @"SELECT EXISTS (SELECT 1 FROM public.""NguoiDung"" WHERE LOWER(""TenDangNhap"") = LOWER(@v));";
        return await ExistsAsync(sql, username, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        const string sql = @"SELECT EXISTS (SELECT 1 FROM public.""NguoiDung"" WHERE LOWER(""Email"") = LOWER(@v));";
        return await ExistsAsync(sql, email, cancellationToken).ConfigureAwait(false);
    }

    /// <exception cref="InvalidRoleException">VaiTro trong database không phải Admin/Technician.</exception>
    public async Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        const string sql = @"
            SELECT " + SelectColumns + @"
            FROM public.""NguoiDung""
            WHERE LOWER(""Email"") = LOWER(@email)
            ORDER BY ""NguoiDungID""
            LIMIT 1;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("email", NpgsqlDbType.Varchar) { Value = email });

        return await ReadSingleAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Thêm tài khoản Kỹ thuật viên mới (đang hoạt động, NhaKinhID = NULL cho tới khi admin gán nhà kính). Trả về NguoiDungID mới.
    /// Nhãn enum của VaiTro được dò từ database nên không phụ thuộc cách đặt tên cụ thể.
    /// </summary>
    /// <exception cref="PostgresException">SqlState 23505 khi trùng tên đăng nhập/email (nếu DB có ràng buộc UNIQUE).</exception>
    public async Task<int> InsertTechnicianAsync(string fullName, string username, string email,
        string passwordHash, CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        string roleLabel = await ResolveTechnicianRoleLabelAsync(connection, cancellationToken).ConfigureAwait(false);

        string sql = @"
            INSERT INTO public.""NguoiDung""
                (""HoTen"", ""TenDangNhap"", ""MatKhauHash"", ""Email"", ""VaiTro"", ""TrangThai"")
            VALUES
                (@fullName, @username, @hash, @email, @role, TRUE)
            RETURNING ""NguoiDungID"";";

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

    // Lấy nhãn enum thực tế của cột VaiTro mà RoleMapper hiểu là Technician (Technician / KTV / KyThuatVien...).
    private static async Task<string> ResolveTechnicianRoleLabelAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT e.enumlabel
            FROM pg_attribute a
            JOIN pg_enum e ON e.enumtypid = a.atttypid
            WHERE a.attrelid = 'public.""NguoiDung""'::regclass
              AND a.attname = 'VaiTro' AND NOT a.attisdropped
            ORDER BY e.enumsortorder;";

        await using var command = new NpgsqlCommand(sql, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            string label = reader.GetString(0);
            if (RoleMapper.TryParse(label, out RoleEnum role) && role == RoleEnum.Technician)
                return label;
        }
        // Cột không phải enum (varchar) hoặc không có nhãn khớp: dùng tên chuẩn.
        return "Technician";
    }

    private static async Task<User?> ReadSingleAsync(NpgsqlCommand command, CancellationToken cancellationToken)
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
            MatKhauHash = reader.GetString(reader.GetOrdinal("MatKhauHash")),
            Email = reader.GetString(reader.GetOrdinal("Email")),
            VaiTro = role,
            NhaKinhID = reader.IsDBNull(nhaKinhOrdinal) ? null : reader.GetInt32(nhaKinhOrdinal),
            TrangThai = reader.GetBoolean(reader.GetOrdinal("TrangThai"))
        };
    }
}