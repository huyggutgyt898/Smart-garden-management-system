using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;

namespace SmartFarm.Data.Repositories;

/// <summary>
/// Lưu lịch sử hỏi đáp / phân tích ảnh AI vào public.yeu_cau_ai.
/// Chỉ INSERT dòng của chính người dùng đang đăng nhập; không sửa schema.
/// </summary>
public sealed class AiRequestRepository
{
    public const string FunctionDiseaseDiagnosis = "chan_doan_sau_benh";
    public const string FunctionYieldForecast = "du_bao_nang_suat";
    public const string FunctionIrrigation = "toi_uu_tuoi_tieu";
    public const string FunctionNutrition = "phan_tich_dinh_duong";
    public const string FunctionSeasonAdvice = "tu_van_mua_vu";

    /// <summary>Ghi một lượt hỏi AI. Trả mã yêu cầu mới.</summary>
    public async Task<long> InsertAsync(
        int userId, string functionType, string prompt, string? imagePath, string? result,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        if (string.IsNullOrWhiteSpace(prompt)) throw new ArgumentException("Nội dung yêu cầu trống.", nameof(prompt));

        const string sql = @"
            INSERT INTO public.yeu_cau_ai
                (ma_nguoi_dung, loai_chuc_nang, cau_lenh_yeu_cau, duong_dan_anh, ket_qua)
            VALUES (@user, @type, @prompt, @image, @result)
            RETURNING ma_yeu_cau;";

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("user", NpgsqlDbType.Bigint) { Value = (long)userId });
        command.Parameters.Add(new NpgsqlParameter("type", NpgsqlDbType.Varchar) { Value = functionType });
        command.Parameters.Add(new NpgsqlParameter("prompt", NpgsqlDbType.Text) { Value = prompt });
        command.Parameters.Add(new NpgsqlParameter("image", NpgsqlDbType.Text) { Value = (object?)imagePath ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("result", NpgsqlDbType.Text) { Value = (object?)result ?? DBNull.Value });
        object? id = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(id);
    }

    /// <summary>Phân loại câu hỏi vào 1 trong 5 loại mà bảng yeu_cau_ai cho phép (CHECK constraint).</summary>
    public static string ClassifyQuestion(string question)
    {
        string t = Normalize(question);
        if (ContainsAny(t, " sau ", "benh", "nam ", "vang", "dom la", "heo", "thoi ", "virus", "ray", "rep"))
            return FunctionDiseaseDiagnosis;
        if (ContainsAny(t, "nang suat", "san luong", "thu hoach", "du bao"))
            return FunctionYieldForecast;
        if (ContainsAny(t, "tuoi", "nuoc", "do am", "tieu nuoc"))
            return FunctionIrrigation;
        if (ContainsAny(t, "phan", "dinh duong", "dam", "lan", "kali", "npk", "bon "))
            return FunctionNutrition;
        return FunctionSeasonAdvice;
    }

    private static bool ContainsAny(string text, params string[] keys)
    {
        foreach (string key in keys) if (text.Contains(key, StringComparison.Ordinal)) return true;
        return false;
    }

    private static string Normalize(string value)
    {
        string d = (value ?? string.Empty).ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (char c in d)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c);
        }
        return " " + sb.ToString() + " ";
    }
}
