using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SmartFarm.Core.Common;
using SmartFarm.Data.Repositories;

namespace SmartFarm.Features.AI.Services;

/// <summary>
/// Ghi lịch sử AI vào yeu_cau_ai và lấy ngữ cảnh nhà kính. Mọi lỗi database chỉ ghi log debug,
/// không làm hỏng việc hiển thị câu trả lời cho người dùng.
/// </summary>
public static class AiHistoryService
{
    private static readonly AiRequestRepository Requests = new();
    private static readonly FarmContextRepository Farm = new();

    private static string? cachedContext;
    private static int cachedUserId;
    private static DateTime cachedAt = DateTime.MinValue;
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(30);

    /// <summary>Ngữ cảnh nhà kính theo quyền người đang đăng nhập; null nếu không lấy được.</summary>
    public static async Task<string?> GetFarmContextAsync(CancellationToken cancellationToken = default)
    {
        int? userId = AppSession.CurrentUserId;
        if (userId is null) return null;

        if (cachedContext != null && cachedUserId == userId.Value
            && DateTime.UtcNow - cachedAt < CacheLifetime)
            return cachedContext;

        try
        {
            string context = await Farm.BuildContextAsync(userId.Value, cancellationToken).ConfigureAwait(false);
            cachedContext = context;
            cachedUserId = userId.Value;
            cachedAt = DateTime.UtcNow;
            return context;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("[AiHistory] Không lấy được ngữ cảnh nhà kính: " + ex.GetType().Name);
            return null;
        }
    }

    public static Task LogChatAsync(string question, string answer, string? functionType = null) =>
        LogAsync(functionType ?? AiRequestRepository.ClassifyQuestion(question), question, null, answer);

    public static async Task LogImageAnalysisAsync(byte[] imageBytes, string answer)
    {
        string? path = null;
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SmartFarm", "AiImages");
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.jpg");
            await File.WriteAllBytesAsync(path, imageBytes).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("[AiHistory] Không lưu được ảnh: " + ex.GetType().Name);
            path = null;
        }

        await LogAsync(AiRequestRepository.FunctionDiseaseDiagnosis,
            "Phân tích ảnh cây trồng", path, answer).ConfigureAwait(false);
    }

    private static async Task LogAsync(string functionType, string prompt, string? imagePath, string result)
    {
        int? userId = AppSession.CurrentUserId;
        if (userId is null) return;
        try
        {
            await Requests.InsertAsync(userId.Value, functionType, prompt, imagePath, result).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("[AiHistory] Không ghi được yeu_cau_ai: " + ex.GetType().Name);
        }
    }
}
