using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;

int passed = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + name);
    passed++;
}
void Throws<T>(Action action, string name) where T : Exception
{
    try { action(); }
    catch (T) { passed++; return; }
    throw new InvalidOperationException("FAIL: " + name);
}

// Dữ liệu kiểm tra trong bộ nhớ, không tạo tài khoản hoặc kết nối database.
User MakeUser(RoleEnum role, int? greenhouse = null, bool active = true) => new()
{
    NguoiDungID = 101, HoTen = "Kiểm tra quyền", TenDangNhap = "policy-check",
    Email = "policy-check@example.invalid", VaiTro = role, TrangThai = active,
    NhaKinhID = greenhouse, MatKhauHash = "hash-for-session-check"
};

string[] routes =
{
    AppRoutes.Dashboard, AppRoutes.Greenhouses, AppRoutes.Members, AppRoutes.Plants,
    AppRoutes.Seasons, AppRoutes.Tasks, AppRoutes.IoT, AppRoutes.Ai,
    AppRoutes.Statistics, AppRoutes.Profile
};
User admin = MakeUser(RoleEnum.Admin);
User technician = MakeUser(RoleEnum.Technician, 7);
User unassigned = MakeUser(RoleEnum.Technician);
User inactive = MakeUser(RoleEnum.Admin, active: false);
User unknownRole = MakeUser((RoleEnum)0);

Check(routes.Distinct().Count() == 10, "Ten distinct route keys");
foreach (string route in routes)
{
    Check(AuthorizationService.CanAccess(route, admin), "Admin may open " + route);
    Check(AuthorizationService.CanAccess(route, technician) == (route != AppRoutes.Members),
        "Technician route contract: " + route);
    Check(!AuthorizationService.CanAccess(route, inactive), "Inactive user denied: " + route);
    Check(!AuthorizationService.CanAccess(route, null), "Anonymous user denied: " + route);
    Check(!AuthorizationService.CanAccess(route, unknownRole), "Unknown role denied: " + route);
}
Check(!AuthorizationService.CanAccess("unregistered-route", admin), "Unknown route is denied");
Check(!AuthorizationService.CanAccess("Nhân viên", admin), "Display text is not a route key");
Check(!AuthorizationService.CanAccess(AppRoutes.Accounts, technician), "Legacy account route is still admin-only");
Check(AuthorizationService.CanAccess(AppRoutes.Profile, technician), "Technician may open own profile");
Check(AuthorizationService.CanAccessGreenhouse(technician, 7), "Assigned greenhouse permitted");
Check(!AuthorizationService.CanAccessGreenhouse(technician, 8), "Other greenhouse denied");
Check(!AuthorizationService.CanAccessGreenhouse(unassigned, 7), "Unassigned user denied greenhouse data");
Check(!AuthorizationService.CanAccessGreenhouse(inactive, 7), "Inactive user denied greenhouse data");
Check(AuthorizationService.CanAccessGreenhouse(admin, 8), "Admin has unrestricted greenhouse scope");

AppSession.SignOut();
Throws<UnauthorizedAccessException>(() => AuthorizationService.Demand(Permission.ViewDashboard), "Demand requires a session");
Throws<UnauthorizedAccessException>(() => AuthorizationService.GetGreenhouseScope(), "Scope requires a session");
AppSession.SignIn(admin);
Check(AppSession.CurrentUser?.MatKhauHash == string.Empty, "Session strips password hash");
Check(AuthorizationService.GetGreenhouseScope().IsUnrestricted, "Admin scope is unrestricted");
AppSession.SignIn(technician);
GreenhouseScope scope = AuthorizationService.GetGreenhouseScope();
Check(!scope.IsUnrestricted && scope.GreenhouseId == 7, "Technician scope is assigned greenhouse only");
Throws<UnauthorizedAccessException>(() => AuthorizationService.Demand(Permission.ManageMembers), "Direct member access is denied");
Throws<UnauthorizedAccessException>(() => AuthorizationService.Demand(Permission.ApproveTasks), "Technician cannot approve tasks");
Check(AuthorizationService.HasPermission(Permission.PerformTasks), "Technician may perform tasks");
AppSession.SignIn(unassigned);
Throws<UnauthorizedAccessException>(() => AuthorizationService.GetGreenhouseScope(), "Unassigned scope cannot become unrestricted");
AppSession.SignOut();
Throws<InvalidOperationException>(() => AppSession.SignIn(inactive), "Inactive sign-in is refused");
Throws<InvalidOperationException>(() => AppSession.SignIn(unknownRole), "Unknown role sign-in is refused");
Check(!AppSession.IsAuthenticated, "Rejected sign-in keeps session empty");
AppSession.SignIn(admin);
AppSession.SignOut();
Check(!AppSession.IsAuthenticated && !AuthorizationService.CanAccess(AppRoutes.Dashboard), "Sign-out revokes route access");

Console.WriteLine($"PASS: {passed} authorization/session checks. No database access.");
