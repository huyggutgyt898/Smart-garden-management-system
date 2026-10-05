namespace SmartFarm.Core.Common;

/// <summary>
/// Tên route dùng chung cho Sidebar, MainDashboardForm và AuthorizationService.
/// Giá trị chính là nhãn hiển thị trên Sidebar; muốn đổi nhãn chỉ cần sửa tại đây.
/// </summary>
public static class AppRoutes
{
    public const string Dashboard = "Dashboard";
    public const string Greenhouses = "Khu vườn & ô đất";
    public const string Members = "Thành viên";
    public const string Plants = "Cây trồng";
    public const string Tasks = "Công việc";
    public const string IoT = "IoT & Điều khiển";
    public const string Statistics = "Thống kê";
    public const string Accounts = "Tài khoản & phân quyền";
}
