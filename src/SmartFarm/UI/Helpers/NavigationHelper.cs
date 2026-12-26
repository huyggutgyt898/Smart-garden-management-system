using System;
using System.Collections.Generic;
using System.Windows.Forms;
using SmartFarm.Core.Common;
using SmartFarm.Dashboard.Views;
using SmartFarm.Dashboard.Services;
using SmartFarm.Features.AI.Views;
using SmartFarm.Features.Auth.Forms;
using SmartFarm.Features.Auth.Views;
using SmartFarm.Features.Garden.Views;
using SmartFarm.Features.IoT.Views;
using SmartFarm.Features.Planting.Views;
using SmartFarm.Features.Plants.Views;
using SmartFarm.Features.Tasks.Views;
using SmartFarm.UI.Controls;

namespace SmartFarm.UI.Helpers;

internal sealed record NavigationItem(string Route, string Title, SidebarIcon Icon, Func<UserControl> Factory);

/// <summary>Một định nghĩa menu cho sidebar, tiêu đề và trang đích.</summary>
public static class NavigationHelper
{
    internal static IReadOnlyList<NavigationItem> Items { get; } = Array.AsReadOnly(new[]
    {
        new NavigationItem(AppRoutes.Dashboard, "Tổng quan", SidebarIcon.Warning, () => AppSession.IsTechnician ? new AlertsView() : new OverviewView()),
        new NavigationItem(AppRoutes.Greenhouses, "Nhà kính", SidebarIcon.Greenhouse, () => new GardenView()),
        new NavigationItem(AppRoutes.GrowthLogs, "Nhật ký sinh trưởng", SidebarIcon.Notebook, () => new GrowthLogsView()),
        new NavigationItem(AppRoutes.Members, "Nhân viên", SidebarIcon.People, () => new MembersView()),
        new NavigationItem(AppRoutes.Plants, "Cây trồng", SidebarIcon.Plant, () => new PlantsView()),
        new NavigationItem(AppRoutes.Seasons, "Mùa vụ", SidebarIcon.Calendar, () => new PlantingView()),
        new NavigationItem(AppRoutes.Tasks, "Công việc", SidebarIcon.Task, () => new TasksView()),
        new NavigationItem(AppRoutes.IoT, "Thiết bị & cảm biến", SidebarIcon.Sensor, () => new IoTDashboardView()),
        new NavigationItem(AppRoutes.Ai, "Trợ lý AI", SidebarIcon.Sparkles, () => new AiAssistantView()),
        new NavigationItem(AppRoutes.Statistics, "Báo cáo & thống kê", SidebarIcon.Report, () => new StatisticsView()),
        new NavigationItem(AppRoutes.Profile, "Tài khoản cá nhân", SidebarIcon.Account, () => new ProfileView())
    });

    internal static string DisplayTitle(NavigationItem item) =>
        string.Equals(item.Route, AppRoutes.Dashboard, StringComparison.Ordinal) && AppSession.IsTechnician
            ? "Cảnh báo"
            : item.Title;

    internal static NavigationItem? Find(string route)
    {
        foreach (NavigationItem item in Items)
            if (string.Equals(item.Route, route, StringComparison.Ordinal)) return item;
        return null;
    }

    public static UserControl CreateView(string route) => CreateView(route, new DashboardServices());

    public static UserControl CreateView(string route, DashboardServices services)
    {
        // Kiểm tra cả khi có code gọi trực tiếp factory, không chỉ khi bấm sidebar.
        if (!AuthorizationService.CanAccess(route))
            throw new UnauthorizedAccessException("Bạn không có quyền truy cập chức năng này.");

        NavigationItem item = Find(route)
            ?? throw new UnauthorizedAccessException("Chức năng không hợp lệ.");
        ArgumentNullException.ThrowIfNull(services);
        return route switch
        {
            AppRoutes.Members => new MembersView(services.Employees),
            AppRoutes.Greenhouses => new GardenView(services.Gardens),
            _ => item.Factory()
        };
    }
}
