using System.IO;
using System.Text.Json;
using System.Threading;
using ClosedXML.Excel;
using SmartFarm.Core.Common;
using SmartFarm.Core.Enums;
using SmartFarm.Features.Auth.Models;
using SmartFarm.Features.Auth.Services;
using SmartFarm.Features.IoT.Models;
using SmartFarm.Features.Plants.Services;
using SmartFarm.Dashboard.Services;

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

Check(RoleMapper.TryParse("admin", out RoleEnum adminRole) && adminRole == RoleEnum.Admin,
    "Database admin role is accepted");
Check(RoleMapper.TryParse("KTV", out RoleEnum technicianRole) && technicianRole == RoleEnum.Technician,
    "Database KTV role is accepted");
Check(!RoleMapper.TryParse("Technician", out _), "Legacy Technician role is rejected");
Check(!RoleMapper.TryParse("ky_thuat_vien", out _), "Specification role ky_thuat_vien is rejected");
Check(!RoleMapper.TryParse("quan_ly", out _), "Manager role is rejected");
Check(!RoleMapper.TryParse("nhan_vien", out _), "Employee role is rejected");

Check(LocationNameMatcher.Matches("Hà Nội", "Hanoi"),
    "Vietnamese city names match unaccented geocoder results");
Check(LocationNameMatcher.Matches("Thành phố Hồ Chí Minh", "Ho Chi Minh City"),
    "Vietnamese administrative prefixes match English geocoder names");
Check(LocationNameMatcher.Matches("Tỉnh Vĩnh Long", "Vinh Long Province"),
    "Vietnamese province names match English geocoder names");
Check(!LocationNameMatcher.Matches("Hà Nội", "Hải Phòng"),
    "Different provinces do not match");

const string samplePassword = "sample-password-123";
string pbkdf2Hash = PasswordHasher.HashPassword(samplePassword);
Check(PasswordHasher.VerifyPassword(samplePassword, pbkdf2Hash), "PBKDF2 password is accepted");
Check(!PasswordHasher.VerifyPassword("wrong-password", pbkdf2Hash), "PBKDF2 rejects an incorrect password");
Check(!PasswordHasher.NeedsRehash(pbkdf2Hash), "PBKDF2 password does not need migration");

string bcryptHash = BCrypt.Net.BCrypt.HashPassword(samplePassword, workFactor: 4);
Check(PasswordHasher.VerifyPassword(samplePassword, bcryptHash), "BCrypt password is accepted");
Check(!PasswordHasher.VerifyPassword("wrong-password", bcryptHash), "BCrypt rejects an incorrect password");
Check(!PasswordHasher.NeedsRehash(bcryptHash), "BCrypt password does not need migration");

Check(PasswordHasher.VerifyPassword("legacy-password", "legacy-password"),
    "Legacy plain-text password can authenticate for migration");
Check(!PasswordHasher.VerifyPassword("wrong-password", "legacy-password"),
    "Legacy plain-text password rejects an incorrect password");
Check(PasswordHasher.NeedsRehash("legacy-password"), "Legacy plain-text password needs migration");
Check(!PasswordHasher.VerifyPassword("$2b$bad", "$2b$bad"),
    "Malformed encoded password is not treated as plain text");

// Dữ liệu kiểm tra trong bộ nhớ, không tạo tài khoản hoặc kết nối database.
User MakeUser(RoleEnum role, int? greenhouse = null, bool active = true) => new()
{
    NguoiDungID = 101,
    HoTen = "Kiểm tra quyền",
    TenDangNhap = "policy-check",
    Email = "policy-check@example.invalid",
    VaiTro = role,
    TrangThai = active,
    NhaKinhID = greenhouse,
    MatKhauHash = "hash-for-session-check"
};

string[] routes =
{
    AppRoutes.Dashboard, AppRoutes.Greenhouses, AppRoutes.Members, AppRoutes.Plants,
    AppRoutes.Seasons, AppRoutes.Tasks, AppRoutes.IoT, AppRoutes.Ai,
    AppRoutes.Statistics, AppRoutes.Profile
};
User admin = MakeUser(RoleEnum.Admin);
User scopedAdmin = MakeUser(RoleEnum.Admin, 7);
User technician = MakeUser(RoleEnum.Technician, 7);
User unassigned = MakeUser(RoleEnum.Technician);
User inactive = MakeUser(RoleEnum.Admin, active: false);
User unknownRole = MakeUser((RoleEnum)0);

Check(routes.Distinct().Count() == 10, "Ten distinct route keys");
foreach (string route in routes)
{
    Check(AuthorizationService.CanAccess(route, admin), "Admin may open " + route);
    Check(AuthorizationService.CanAccess(route, technician) ==
        (route != AppRoutes.Members && route != AppRoutes.Plants),
        "Technician route contract: " + route);
    Check(!AuthorizationService.CanAccess(route, inactive), "Inactive user denied: " + route);
    Check(!AuthorizationService.CanAccess(route, null), "Anonymous user denied: " + route);
    Check(!AuthorizationService.CanAccess(route, unknownRole), "Unknown role denied: " + route);
}
Check(!AuthorizationService.CanAccess("unregistered-route", admin), "Unknown route is denied");
Check(!AuthorizationService.CanAccess("Nhân viên", admin), "Display text is not a route key");
Check(!AuthorizationService.CanAccess(AppRoutes.Accounts, technician), "Legacy account route is still admin-only");
Check(!AuthorizationService.HasPermission(technician, Permission.ViewCrops),
    "Technician cannot view the crop catalog");
Check(AuthorizationService.CanAccess(AppRoutes.Profile, technician), "Technician may open own profile");
Check(AuthorizationService.CanAccessGreenhouse(technician, 7), "Assigned greenhouse permitted");
Check(!AuthorizationService.CanAccessGreenhouse(technician, 8), "Other greenhouse denied");
Check(AuthorizationService.HasPermission(technician, Permission.ConfigureThresholds),
    "Technician may configure sensor thresholds");
Check(AuthorizationService.HasPermission(technician, Permission.UpdateDeviceStatus),
    "Technician may control IoT devices");
Check(!AuthorizationService.CanAccessGreenhouse(unassigned, 7), "Unassigned user denied greenhouse data");
Check(!AuthorizationService.CanAccessGreenhouse(inactive, 7), "Inactive user denied greenhouse data");
Check(AuthorizationService.CanAccessGreenhouse(admin, 8), "Admin has unrestricted greenhouse scope");
Check(AuthorizationService.CanAccessGreenhouse(scopedAdmin, 7), "Scoped Admin may access assigned greenhouse");
Check(!AuthorizationService.CanAccessGreenhouse(scopedAdmin, 8), "Scoped Admin cannot access another greenhouse");
Check(AuthorizationService.CanManageEmployeeInScope(RoleEnum.Admin, true, 1, RoleEnum.Technician, 1),
    "Scoped Admin can manage a technician assigned to the same greenhouse");
Check(!AuthorizationService.CanManageEmployeeInScope(RoleEnum.Admin, true, 1, RoleEnum.Technician, 2),
    "Scoped Admin cannot manage a technician assigned to another greenhouse");
Check(!AuthorizationService.CanManageEmployeeInScope(RoleEnum.Admin, true, 1, RoleEnum.Technician, null),
    "Scoped Admin cannot manage an unassigned technician before assigning them");
Check(!AuthorizationService.CanManageEmployeeInScope(RoleEnum.Admin, true, 1, RoleEnum.Admin, 1),
    "Scoped Admin cannot manage another Admin account");
Check(!AuthorizationService.CanManageEmployeeInScope(RoleEnum.Admin, false, 1, RoleEnum.Technician, 1),
    "Inactive scoped Admin cannot manage a technician");
Check(AuthorizationService.CanManageEmployeeInScope(RoleEnum.Admin, true, null, RoleEnum.Technician, 99),
    "Global Admin can manage technicians from any greenhouse");

Check(!SensorThresholdEvaluator.IsOutside(35m, 35m, 100m), "Minimum threshold is inclusive");
Check(!SensorThresholdEvaluator.IsOutside(100m, 35m, 100m), "Maximum threshold is inclusive");
Check(SensorThresholdEvaluator.IsOutside(34.9m, 35m, 100m), "Value below minimum triggers alarm");
Check(SensorThresholdEvaluator.IsOutside(100.1m, 35m, 100m), "Value above maximum triggers alarm");
Check(!SensorThresholdEvaluator.IsOutside(50m, null, null), "Unconfigured thresholds do not trigger alarm");

AppSession.SignOut();
Throws<UnauthorizedAccessException>(() => AuthorizationService.Demand(Permission.ViewDashboard), "Demand requires a session");
Throws<UnauthorizedAccessException>(() => AuthorizationService.GetGreenhouseScope(), "Scope requires a session");
AppSession.SignIn(admin);
Check(AppSession.CurrentUser?.MatKhauHash == string.Empty, "Session strips password hash");
Check(AuthorizationService.GetGreenhouseScope().IsUnrestricted, "Admin scope is unrestricted");
AppSession.SignIn(scopedAdmin);
GreenhouseScope adminScope = AuthorizationService.GetGreenhouseScope();
Check(!adminScope.IsUnrestricted && adminScope.GreenhouseId == 7, "Scoped Admin scope is assigned greenhouse only");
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

string layoutPath = Path.Combine(Path.GetTempPath(), "smartfarm-layout-" + Guid.NewGuid().ToString("N") + ".json");
try
{
    IReadOnlyList<IoTLayoutItem> defaults = IoTLayoutStore.Load(layoutPath);
    Check(defaults.Count == 3 && defaults[0].Kind == "LedGreen" &&
        defaults[1].Kind == "LedRed" && defaults[2].Kind == "Pump",
        "Default designer layout contains the two LED colors and pump");

    IoTLayoutStore.Save(layoutPath, new[]
    {
        new IoTLayoutItem("LedRed", "Đèn LED đỏ chính", 120, 80, 480, 140)
    });
    IReadOnlyList<IoTLayoutItem> loadedLayout = IoTLayoutStore.Load(layoutPath);
    Check(loadedLayout.Count == 1 && loadedLayout[0].Title == "Đèn LED đỏ chính" &&
        loadedLayout[0].X == 120 && loadedLayout[0].Y == 80 &&
        loadedLayout[0].Width == 480 && loadedLayout[0].Height == 140,
        "Designer layout saves and restores edited control properties");

    File.WriteAllText(layoutPath,
        "[{\"Kind\":\"LedMixed\",\"Title\":\"LED\",\"X\":0,\"Y\":0,\"Width\":460,\"Height\":140}]");
    Throws<JsonException>(() => IoTLayoutStore.Load(layoutPath),
        "Unsupported LED types are rejected from saved layouts");
    Throws<JsonException>(() => IoTLayoutStore.Save(layoutPath, new[]
    {
        new IoTLayoutItem("LedGreen", "Đèn LED", -1, 0, 460, 140)
    }), "Invalid designer bounds are rejected before saving");
}
finally
{
    if (File.Exists(layoutPath)) File.Delete(layoutPath);
}

string importPath = Path.Combine(Path.GetTempPath(), "smartfarm-plants-import-" + Guid.NewGuid().ToString("N") + ".xlsx");
string exportPath = Path.Combine(Path.GetTempPath(), "smartfarm-plants-export-" + Guid.NewGuid().ToString("N") + ".xlsx");
try
{
    using (var workbook = new XLWorkbook())
    {
        IXLWorksheet worksheet = workbook.Worksheets.Add("Cây trồng");
        worksheet.Cell(1, 1).Value = "Danh mục cây trồng";
        worksheet.Cell(2, 1).Value = "Mã cây trồng";
        worksheet.Cell(2, 2).Value = "Tên cây";
        worksheet.Cell(2, 3).Value = "Mô tả";
        worksheet.Cell(3, 1).Value = 1;
        worksheet.Cell(3, 2).Value = "  Cà chua ";
        worksheet.Cell(3, 3).Value = "Cây vụ hè";
        worksheet.Cell(4, 1).Value = 2;
        worksheet.Cell(4, 2).Value = "cà CHUA";
        worksheet.Cell(5, 2).Value = " ";
        worksheet.Cell(5, 3).Value = "Thiếu tên";
        worksheet.Cell(6, 2).Value = "Hoa hồng gai";
        worksheet.Cell(6, 3).Value = "Cây hoa, bổ sung sau khi xuất Excel";
        workbook.SaveAs(importPath);
    }

    var fileProgress = new List<(int Current, int Total)>();
    var imported = PlantExcelService.Read(
        importPath,
        (current, total) => fileProgress.Add((current, total)),
        CancellationToken.None);
    Check(imported.Rows.Count == 2 && imported.Rows[0].Name == "Cà chua" &&
        imported.Rows[0].Description == "Cây vụ hè" &&
        imported.Rows[1].Name == "Hoa hồng gai",
        "Excel import finds a later header row and accepts an appended crop without an ID");
    Check(imported.DuplicateRows == 1 && imported.InvalidRows == 1,
        "Excel import counts duplicate and invalid rows");
    Check(fileProgress.Count > 1 && fileProgress.All(progress => progress.Total == 100) &&
        fileProgress[^1] == (100, 100),
        "Excel import reports file-size-based progress through completion");

    PlantExcelService.Write(exportPath, new[]
    {
        new SmartFarm.Features.Plants.Models.Plant(5, "Cà chua", "Cây vụ hè")
    }, cancellationToken: CancellationToken.None);
    var roundTrip = PlantExcelService.Read(exportPath, cancellationToken: CancellationToken.None);
    Check(roundTrip.Rows.Count == 1 && roundTrip.Rows[0].Name == "Cà chua" &&
        roundTrip.Rows[0].Description == "Cây vụ hè",
        "Excel export can be imported with its generated headers");

    File.WriteAllText(importPath, "not an Excel workbook");
    bool invalidWorkbookRejected = false;
    try
    {
        PlantExcelService.Read(importPath, cancellationToken: CancellationToken.None);
    }
    catch (InvalidDataException exception) when (exception.Message.Contains(".xlsx", StringComparison.OrdinalIgnoreCase))
    {
        invalidWorkbookRejected = true;
    }
    Check(invalidWorkbookRejected, "Invalid Excel files are rejected with a user-facing data error");
}
finally
{
    if (File.Exists(importPath)) File.Delete(importPath);
    if (File.Exists(exportPath)) File.Delete(exportPath);
}

string employeeExportPath = Path.Combine(Path.GetTempPath(), "smartfarm-employees-" + Guid.NewGuid().ToString("N") + ".xlsx");
try
{
    EmployeeExcelService.Write(employeeExportPath, new[]
    {
        new EmployeeListItem
        {
            NguoiDungID = 2,
            HoTen = "Alex Tèo",
            TenDangNhap = "nongdan_2",
            Email = "alex@example.invalid",
            VaiTro = RoleEnum.Admin,
            TrangThai = true
        },
        new EmployeeListItem
        {
            NguoiDungID = 13,
            HoTen = "Phạm Quốc Thảo",
            TenDangNhap = "nongdan_13",
            Email = "thao@example.invalid",
            VaiTro = RoleEnum.Admin,
            TrangThai = true,
            NhaKinhID = 10,
            TenNhaKinh = "Nhà kính số 10"
        }
    }, CancellationToken.None);

    using var workbook = new XLWorkbook(employeeExportPath);
    IXLWorksheet worksheet = workbook.Worksheet("Nhân viên");
    bool hasEmployeeIdHeader = worksheet.Row(1).CellsUsed()
        .Any(cell => cell.GetString() == "Mã nhân viên");
    Check(worksheet.Cell(1, 1).GetString() == "Họ và tên" && !hasEmployeeIdHeader,
        "Employee export excludes the employee ID column");
    Check(worksheet.Cell(2, 7).GetString() == "Tất cả nhà kính" &&
        worksheet.Cell(3, 7).GetString() == "Nhà kính số 10",
        "Employee export preserves global and assigned Admin greenhouse scopes");
}
finally
{
    if (File.Exists(employeeExportPath)) File.Delete(employeeExportPath);
}

Console.WriteLine($"PASS: {passed} application checks (permissions, Excel import/export, session, password, designer layout, location matching). No database access.");
