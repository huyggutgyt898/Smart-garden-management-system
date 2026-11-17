using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Npgsql;
using SmartFarm.Core.Common;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Plants.Models;

namespace SmartFarm.Features.Plants.Services;

public class PlantService
{
    private readonly PlantRepository repo = new();

    public async Task<Result<IReadOnlyList<Plant>>> GetAllAsync()
    {
        try { return Result<IReadOnlyList<Plant>>.Success(await repo.GetAllAsync()); }
        catch (Exception ex) { return Result<IReadOnlyList<Plant>>.Failure(ResultErrorKind.DatabaseError, Friendly(ex)); }
    }

    public async Task<Result> SaveAsync(Plant plant)
    {
        if (!AuthorizationService.HasPermission(Permission.ManageCrops))
            return Result.Failure("Bạn không có quyền quản lý cây trồng.", ResultErrorKind.Unauthorized);

        string name = (plant.TenCay ?? "").Trim();
        if (name.Length == 0) return Result.Failure("Vui lòng nhập tên cây.");
        if (name.Length > 100) return Result.Failure("Tên cây tối đa 100 ký tự.");
        plant.TenCay = name;
        plant.MoTa = string.IsNullOrWhiteSpace(plant.MoTa) ? null : plant.MoTa.Trim();

        try
        {
            if (await repo.NameExistsAsync(name, plant.Id))
                return Result.Failure("Tên cây này đã tồn tại.");

            bool ok = plant.IsNew ? await repo.AddAsync(plant) > 0 : await repo.UpdateAsync(plant);
            return ok ? Result.Success("Đã lưu.") : Result.Failure("Không tìm thấy cây để cập nhật.");
        }
        catch (Exception ex) { return Result.Failure(ResultErrorKind.DatabaseError, Friendly(ex)); }
    }

    public async Task<Result> DeleteAsync(int id)
    {
        if (!AuthorizationService.HasPermission(Permission.ManageCrops))
            return Result.Failure("Bạn không có quyền quản lý cây trồng.", ResultErrorKind.Unauthorized);
        try
        {
            return await repo.DeleteAsync(id) ? Result.Success("Đã xóa.") : Result.Failure("Cây không còn tồn tại.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return Result.Failure("Cây này đang được dùng trong mùa vụ nên không thể xóa.");
        }
        catch (Exception ex) { return Result.Failure(ResultErrorKind.DatabaseError, Friendly(ex)); }
    }

    private static string Friendly(Exception ex)
    {
        System.Diagnostics.Debug.WriteLine(ex);
        return "Không thể kết nối hoặc truy vấn cơ sở dữ liệu. Vui lòng thử lại.";
    }
}