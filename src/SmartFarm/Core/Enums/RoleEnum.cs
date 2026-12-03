namespace SmartFarm.Core.Enums;

/// <summary>
/// Chỉ có đúng hai vai trò trong hệ thống.
/// Giá trị bắt đầu từ 1 để default(RoleEnum) == 0 KHÔNG bao giờ trùng với một vai trò hợp lệ
/// (tránh trường hợp dữ liệu chưa gán vai trò vô tình trở thành Admin).
/// </summary>
public enum RoleEnum
{
    Admin = 1,
    Technician = 2
}
