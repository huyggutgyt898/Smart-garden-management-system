using System.Globalization;
using System.Text;

namespace SmartFarm.Core.Enums;

/// <summary>
/// Chuyển đổi vai trò giữa chuỗi trong PostgreSQL (VaiTro::text) và RoleEnum.
/// Giá trị không nhận diện được luôn thất bại (TryParse trả về false) - không bao giờ mặc định thành Admin.
/// </summary>
public static class RoleMapper
{
    public const string AdminDisplayName = "Quản trị viên";
    public const string TechnicianDisplayName = "Kỹ thuật viên";

    public static bool TryParse(string? value, out RoleEnum role)
    {
        role = default;
        if (string.IsNullOrWhiteSpace(value)) return false;

        switch (Normalize(value))
        {
            case "admin":
                role = RoleEnum.Admin;
                return true;
            case "technician":
            case "ktv":
            case "kythuatvien":
                role = RoleEnum.Technician;
                return true;
            default:
                return false;
        }
    }

    public static string ToDisplayName(this RoleEnum role) => role switch
    {
        RoleEnum.Admin => AdminDisplayName,
        RoleEnum.Technician => TechnicianDisplayName,
        _ => "Không xác định"
    };

    // "Kỹ thuật viên", "ky_thuat_vien", "KTV " ... -> "kythuatvien", "ktv"
    private static string Normalize(string value)
    {
        string decomposed = value.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) builder.Append(c);
        }
        return builder.ToString();
    }
}
