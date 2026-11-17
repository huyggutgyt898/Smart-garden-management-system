namespace SmartFarm.Core.Common;

/// <summary>
/// Các giá trị cố định dùng chung toàn ứng dụng. Chỉ chứa hằng số, KHÔNG chứa logic nghiệp vụ.
/// KHÔNG đặt ở đây: connection string, mật khẩu, API key (thuộc cấu hình bí mật),
/// và tên vai trò (đã có RoleEnum).
/// </summary>
public static class Constants
{
    // ---- Ứng dụng ----

    /// <summary>Tên ứng dụng, dùng cho tiêu đề cửa sổ và hộp thoại MessageBox.</summary>
    public const string AppName = "SmartFarm";

    // ---- Mật khẩu ----

    /// <summary>Số ký tự tối thiểu của mật khẩu mới.</summary>
    public const int PasswordMinLength = 8;

    /// <summary>Số ký tự tối đa của mật khẩu mới (chặn chuỗi quá dài làm chậm việc băm).</summary>
    public const int PasswordMaxLength = 128;

    // ---- Số điện thoại ----

    /// <summary>Số điện thoại hợp lệ gồm đúng 10 chữ số (ví dụ 0912345678).</summary>
    public const int PhoneNumberLength = 10;
}