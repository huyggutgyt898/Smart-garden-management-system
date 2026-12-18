using System;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;

namespace SmartFarm.Data;

/// <summary>
/// Cung cấp kết nối PostgreSQL/Supabase bằng Npgsql.
/// Đọc connection string từ biến môi trường SMARTFARM_DB_CONNECTION.
/// Không giữ kết nối mở toàn cục: NpgsqlDataSource chỉ quản lý pool, mỗi repository tự tạo/mở/đóng
/// kết nối của mình khi cần (dùng "await using").
/// </summary>
public static class DbConnection
{
    public const string ConnectionStringVariable = "SMARTFARM_DB_CONNECTION";
    public const string PasswordVariable = "SMARTFARM_DB_PASSWORD";

    private const string SupabaseHost = "aws-1-ap-northeast-1.pooler.supabase.com";
    private const int SupabasePort = 5432;
    private const string SupabaseDatabase = "postgres";
    private const string SupabaseUsername = "postgres.kuyhcmtoacnitasmsvst";

    // Hoặc đặt SMARTFARM_DB_CONNECTION đầy đủ để ghi đè cấu hình Supabase mặc định bên trên.

    private static readonly object Sync = new();
    private static NpgsqlDataSource? dataSource;

    /// <summary>Tạo (chưa mở) một NpgsqlConnection lấy từ pool. Người gọi phải dùng "await using".</summary>
    public static NpgsqlConnection CreateConnection() => GetDataSource().CreateConnection();

    /// <summary>Mở một kết nối từ pool. Người gọi phải dùng "await using".</summary>
    public static async Task<NpgsqlConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        NpgsqlConnection connection = CreateConnection();
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Giải phóng pool khi ứng dụng thoát.</summary>
    public static void Shutdown()
    {
        lock (Sync)
        {
            dataSource?.Dispose();
            dataSource = null;
        }
    }

    private static NpgsqlDataSource GetDataSource()
    {
        lock (Sync)
        {
            // Nếu cấu hình lỗi, exception không bị cache: sửa biến môi trường rồi thử lại đư  ợc.
            return dataSource ??= CreateDataSource();
        }
    }

    private static NpgsqlDataSource CreateDataSource()
    {
        string? raw = ReadConnectionString();
        if (string.IsNullOrWhiteSpace(raw))
            throw new DatabaseConfigurationException(
                "Chưa cấu hình kết nối cơ sở dữ liệu. Hãy đặt biến môi trường " + ConnectionStringVariable + ".");

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(raw);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            // Không đưa ex.Message vào thông điệp vì có thể trích dẫn một phần connection string.
            throw new DatabaseConfigurationException(
                "Giá trị biến môi trường " + ConnectionStringVariable + " không hợp lệ.");
        }

        // Supabase yêu cầu TLS. Chỉ tự bật khi người cấu hình không tự chỉ định SSL.
        if (raw.IndexOf("ssl", StringComparison.OrdinalIgnoreCase) < 0)
            builder.SslMode = SslMode.Require;

        return new NpgsqlDataSourceBuilder(builder.ConnectionString).Build();
    }

    private static string? ReadConnectionString()
    {
        string? configuredConnectionString = ReadEnvironmentVariable(ConnectionStringVariable);
        if (!string.IsNullOrWhiteSpace(configuredConnectionString))
            return configuredConnectionString;

        string? password = ReadEnvironmentVariable(PasswordVariable);
        if (string.IsNullOrWhiteSpace(password))
            return null;

        return new NpgsqlConnectionStringBuilder
        {
            Host = SupabaseHost,
            Port = SupabasePort,
            Database = SupabaseDatabase,
            Username = SupabaseUsername,
            Password = password,
            SslMode = SslMode.Require
        }.ConnectionString;
    }

    private static string? ReadEnvironmentVariable(string name)
    {
        // Visual Studio/terminal mở trước khi đặt biến sẽ không thấy biến ở mức Process,
        // nên đọc thêm từ mức User và Machine.
        foreach (EnvironmentVariableTarget target in new[]
                 {
                     EnvironmentVariableTarget.Process,
                     EnvironmentVariableTarget.User,
                     EnvironmentVariableTarget.Machine
                 })
        {
            string? value = Environment.GetEnvironmentVariable(name, target);
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        return null;
    }
}