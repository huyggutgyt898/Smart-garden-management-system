using System;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;

namespace SmartFarm.Data;

/// <summary>
/// Cung cấp kết nối PostgreSQL/Supabase bằng Npgsql.
/// Ưu tiên đọc connection string từ biến môi trường SMARTFARM_DB_CONNECTION; nếu không có thì dùng
/// cấu hình mặc định nhúng trong code (để gửi cho người khác chạy được ngay).
/// Không giữ kết nối mở toàn cục: NpgsqlDataSource chỉ quản lý pool, mỗi repository tự tạo/mở/đóng
/// kết nối của mình khi cần (dùng "await using").
/// </summary>
public static class DbConnection
{
    public const string ConnectionStringVariable = "SMARTFARM_DB_CONNECTION";

    // Cấu hình mặc định (Supabase pooler). CHÚ Ý: mật khẩu nằm trong source/exe, ai có file đều đọc được.
    // KHÔNG đưa file này lên Git công khai. Đổi mật khẩu trên Supabase thì phải sửa lại ở đây.
    private const string DefaultHost = "aws-1-ap-northeast-1.pooler.supabase.com";
    private const int DefaultPort = 5432;
    private const string DefaultDatabase = "postgres";
    private const string DefaultUsername = "postgres.kuyhcmtoacnitasmsvst";
    private const string DefaultPassword = "_wYBBjx#%-75#mL";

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
            // Nếu cấu hình lỗi, exception không bị cache: sửa biến môi trường rồi thử lại được.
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
        // Visual Studio/terminal mở trước khi đặt biến sẽ không thấy biến ở mức Process,
        // nên đọc thêm từ mức User và Machine.
        foreach (EnvironmentVariableTarget target in new[]
                 {
                     EnvironmentVariableTarget.Process,
                     EnvironmentVariableTarget.User,
                     EnvironmentVariableTarget.Machine
                 })
        {
            string? value = Environment.GetEnvironmentVariable(ConnectionStringVariable, target);
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        // Không có biến môi trường: dùng cấu hình mặc định nhúng trong code.
        return new NpgsqlConnectionStringBuilder
        {
            Host = DefaultHost,
            Port = DefaultPort,
            Database = DefaultDatabase,
            Username = DefaultUsername,
            Password = DefaultPassword,
            SslMode = SslMode.Require
        }.ConnectionString;
    }
}