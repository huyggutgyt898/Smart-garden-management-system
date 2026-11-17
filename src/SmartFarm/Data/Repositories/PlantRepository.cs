using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Features.Plants.Models;

namespace SmartFarm.Data.Repositories;

public class PlantRepository
{
    public async Task<IReadOnlyList<Plant>> GetAllAsync(CancellationToken ct = default)
    {
        const string sql = @"SELECT ""CayTrongID"", ""TenCay"", ""MoTa""
                             FROM public.""CayTrong"" ORDER BY ""TenCay"";";
        var list = new List<Plant>();
        await using NpgsqlConnection conn = await DbConnection.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using NpgsqlDataReader r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await r.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new Plant
            {
                Id = r.GetInt32(0),
                TenCay = r.GetString(1),
                MoTa = r.IsDBNull(2) ? null : r.GetString(2)
            });
        }
        return list;
    }

    public async Task<bool> NameExistsAsync(string name, int excludeId, CancellationToken ct = default)
    {
        const string sql = @"SELECT EXISTS (SELECT 1 FROM public.""CayTrong""
                             WHERE LOWER(""TenCay"") = LOWER(@name) AND ""CayTrongID"" <> @id);";
        await using NpgsqlConnection conn = await DbConnection.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Varchar) { Value = name });
        cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = excludeId });
        return (bool)(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false))!;
    }

    public async Task<int> AddAsync(Plant p, CancellationToken ct = default)
    {
        const string sql = @"INSERT INTO public.""CayTrong"" (""TenCay"", ""MoTa"")
                             VALUES (@name, @desc) RETURNING ""CayTrongID"";";
        await using NpgsqlConnection conn = await DbConnection.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Varchar) { Value = p.TenCay });
        cmd.Parameters.Add(new NpgsqlParameter("desc", NpgsqlDbType.Text) { Value = (object?)p.MoTa ?? System.DBNull.Value });
        return (int)(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false))!;
    }

    public async Task<bool> UpdateAsync(Plant p, CancellationToken ct = default)
    {
        const string sql = @"UPDATE public.""CayTrong"" SET ""TenCay"" = @name, ""MoTa"" = @desc
                             WHERE ""CayTrongID"" = @id;";
        await using NpgsqlConnection conn = await DbConnection.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Varchar) { Value = p.TenCay });
        cmd.Parameters.Add(new NpgsqlParameter("desc", NpgsqlDbType.Text) { Value = (object?)p.MoTa ?? System.DBNull.Value });
        cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = p.Id });
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        const string sql = @"DELETE FROM public.""CayTrong"" WHERE ""CayTrongID"" = @id;";
        await using NpgsqlConnection conn = await DbConnection.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = id });
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 1;
    }
}