namespace SmartFarm.Core.Common;

/// <summary>
/// Khóa điều hướng ổn định. Nhãn tiếng Việt được khai báo ở NavigationHelper,
/// độc lập với khóa dùng để kiểm tra quyền.
/// </summary>
public static class AppRoutes
{
    public const string Dashboard = "overview";
    public const string Greenhouses = "greenhouses";
    public const string GrowthLogs = "growth-logs";
    public const string Members = "members";
    public const string Plants = "plants";
    public const string Seasons = "seasons";
    public const string Tasks = "tasks";
    public const string IoT = "iot";
    public const string Ai = "ai";
    public const string Statistics = "reports";
    public const string Profile = "profile";

    // Giữ tên cũ cho nơi còn tham chiếu. Quản lý tài khoản nằm trong trang Nhân viên.
    public const string Accounts = Members;
}
