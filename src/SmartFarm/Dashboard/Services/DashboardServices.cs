using SmartFarm.Data.Repositories;
using SmartFarm.Features.Auth.Services;
using SmartFarm.Features.Garden.Services;

namespace SmartFarm.Dashboard.Services;

/// <summary>Một bộ phụ thuộc cho mỗi Dashboard; Nhân viên và Nhà kính dùng cùng nghiệp vụ phân công.</summary>
public sealed class DashboardServices
{
    public AuthService Auth { get; }
    public NhanVienService Employees { get; }
    public GardenService Gardens { get; }

    public DashboardServices()
    {
        var users = new UserRepository();
        Gardens = new GardenService(new GardenRepository(), users);
        Employees = new NhanVienService(new NhanVienRepository(users), users, Gardens);
        Auth = new AuthService(users);
    }
}
