using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;

namespace SmartFarm.Data.Database;

/// <summary>
/// Chỉ kiểm tra kết nối. TUYỆT ĐỐI không CREATE/ALTER/DROP schema Supabase khi ứng dụng chạy.
/// Schema được quản lý bằng script trong thư mục database/.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task<bool> TestConnectionAsync(int timeoutSeconds = 10)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        try
        {
            await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cts.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException or OperationCanceledException
                                       or DatabaseConfigurationException)
        {
            Debug.WriteLine("Kiểm tra kết nối database thất bại: " + ex.GetType().Name + " - " + ex.Message);
            return false;
        }
    }
}
