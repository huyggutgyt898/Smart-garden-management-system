namespace SmartFarm.Data.Repositories;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using SmartFarm.Data;
using SmartFarm.Features.Plants.Models;

public sealed class PlantRepository
{
    private static readonly string[] SupportedTables = { "cay_trong", "CayTrong" };
    private const int InsertBatchSize = 250;

    public async Task<PlantCatalog> GetCatalogAsync(CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        PlantSchema schema = await ResolveSchemaAsync(connection, cancellationToken).ConfigureAwait(false);

        string description = schema.DescriptionColumn is null
            ? "NULL::text"
            : Quote(schema.DescriptionColumn) + "::text";
        string sql = $@"
            SELECT {Quote(schema.IdColumn)}::bigint, {Quote(schema.NameColumn)}::text, {description}
            FROM {schema.QualifiedTable}
            ORDER BY {Quote(schema.NameColumn)}, {Quote(schema.IdColumn)};";

        var plants = new List<Plant>();
        await using var command = new NpgsqlCommand(sql, connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken)
            .ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            plants.Add(new Plant(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2)));
        }

        return new PlantCatalog(plants.AsReadOnly(), schema.DescriptionColumn is not null);
    }

    public async Task<long> CreateAsync(
        string name,
        string? description,
        CancellationToken cancellationToken = default)
    {
        string normalizedName = NormalizeName(name);
        string? normalizedDescription = NormalizeDescription(description);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        PlantSchema schema = await ResolveSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
        EnsureDescriptionSupported(schema, normalizedDescription);

        string descriptionColumn = schema.DescriptionColumn is null
            ? string.Empty
            : ", " + Quote(schema.DescriptionColumn);
        string descriptionSelect = schema.DescriptionColumn is null ? string.Empty : ", @description";
        string sql = $@"
            INSERT INTO {schema.QualifiedTable} ({Quote(schema.NameColumn)}{descriptionColumn})
            SELECT @name{descriptionSelect}
            WHERE NOT EXISTS (
                SELECT 1
                FROM {schema.QualifiedTable} existing
                WHERE lower(btrim(existing.{Quote(schema.NameColumn)}::text)) = lower(btrim(@name))
            )
            ON CONFLICT DO NOTHING
            RETURNING {Quote(schema.IdColumn)}::bigint;";

        await using var command = new NpgsqlCommand(sql, connection);
        AddPlantParameters(command, normalizedName, normalizedDescription, schema.DescriptionColumn is not null);
        try
        {
            object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return result is null or DBNull
                ? throw new InvalidOperationException("Tên cây trồng đã tồn tại.")
                : Convert.ToInt64(result);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new InvalidOperationException("Tên cây trồng đã tồn tại.", exception);
        }
    }

    public async Task UpdateAsync(
        long id,
        string name,
        string? description,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        string normalizedName = NormalizeName(name);
        string? normalizedDescription = NormalizeDescription(description);
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        PlantSchema schema = await ResolveSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
        EnsureDescriptionSupported(schema, normalizedDescription);

        string descriptionUpdate = schema.DescriptionColumn is null
            ? string.Empty
            : $", {Quote(schema.DescriptionColumn)} = @description";
        string sql = $@"
            UPDATE {schema.QualifiedTable}
            SET {Quote(schema.NameColumn)} = @name{descriptionUpdate}
            WHERE {Quote(schema.IdColumn)} = @id
              AND NOT EXISTS (
                  SELECT 1
                  FROM {schema.QualifiedTable} existing
                  WHERE lower(btrim(existing.{Quote(schema.NameColumn)}::text)) = lower(btrim(@name))
                    AND existing.{Quote(schema.IdColumn)} <> @id
              )
            RETURNING {Quote(schema.IdColumn)}::bigint;";

        await using var command = new NpgsqlCommand(sql, connection);
        AddPlantParameters(command, normalizedName, normalizedDescription, schema.DescriptionColumn is not null);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = id });
        try
        {
            object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (result is not null and not DBNull) return;

            await using var existsCommand = new NpgsqlCommand(
                $"SELECT EXISTS (SELECT 1 FROM {schema.QualifiedTable} WHERE {Quote(schema.IdColumn)} = @id);",
                connection);
            existsCommand.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = id });
            bool exists = (bool)(await existsCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)
                ?? false);
            throw new InvalidOperationException(exists
                ? "Tên cây trồng đã tồn tại."
                : "Cây trồng không còn tồn tại. Hãy tải lại danh sách.");
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new InvalidOperationException("Tên cây trồng đã tồn tại.", exception);
        }
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        PlantSchema schema = await ResolveSchemaAsync(connection, cancellationToken).ConfigureAwait(false);

        string sql = $@"
            DELETE FROM {schema.QualifiedTable}
            WHERE {Quote(schema.IdColumn)} = @id;";
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Bigint) { Value = id });
        try
        {
            int deletedRows = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            if (deletedRows == 0)
                throw new InvalidOperationException("Cây trồng không còn tồn tại. Hãy tải lại danh sách.");
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            throw new InvalidOperationException(
                "Không thể xóa cây trồng vì cây này đang được sử dụng trong mùa vụ.",
                exception);
        }
    }

    public async Task<int> InsertImportedAsync(
        IReadOnlyList<PlantImportRow> rows,
        Action<int, int>? reportProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0) return 0;

        await using NpgsqlConnection connection = await DbConnection.OpenConnectionAsync(cancellationToken)
            .ConfigureAwait(false);
        PlantSchema schema = await ResolveSchemaAsync(connection, cancellationToken).ConfigureAwait(false);
        if (schema.DescriptionColumn is null &&
            rows.Any(row => !string.IsNullOrWhiteSpace(row.Description)))
        {
            throw new InvalidOperationException(
                "Bảng cây trồng trong CSDL chưa có cột mô tả. Không có dòng nào được nhập.");
        }

        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        int addedRows = 0;

        for (int offset = 0; offset < rows.Count; offset += InsertBatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int count = Math.Min(InsertBatchSize, rows.Count - offset);
            var values = new StringBuilder();
            for (int index = 0; index < count; index++)
            {
                if (index > 0) values.Append(", ");
                values.Append("(@name").Append(index).Append(", @description").Append(index).Append(')');
            }

            await using var command = new NpgsqlCommand(
                BuildInsertSql(schema, values.ToString()),
                connection,
                transaction);
            for (int index = 0; index < count; index++)
            {
                PlantImportRow row = rows[offset + index];
                command.Parameters.Add(new NpgsqlParameter("name" + index, NpgsqlDbType.Text)
                {
                    Value = row.Name
                });
                command.Parameters.Add(new NpgsqlParameter("description" + index, NpgsqlDbType.Text)
                {
                    Value = row.Description ?? string.Empty
                });
            }

            addedRows += await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            reportProgress?.Invoke(offset + count, rows.Count);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return addedRows;
    }

    private static string BuildInsertSql(PlantSchema schema, string values)
    {
        string nameColumn = Quote(schema.NameColumn);
        string descriptionColumn = schema.DescriptionColumn is null
            ? string.Empty
            : ", " + Quote(schema.DescriptionColumn);
        string selectDescription = schema.DescriptionColumn is null
            ? string.Empty
            : ", incoming.description";

        return $@"
            WITH incoming(name, description) AS (VALUES {values})
            INSERT INTO {schema.QualifiedTable} ({nameColumn}{descriptionColumn})
            SELECT incoming.name{selectDescription}
            FROM incoming
            WHERE NOT EXISTS (
                SELECT 1
                FROM {schema.QualifiedTable} existing
                WHERE lower(btrim(existing.{nameColumn}::text)) = lower(btrim(incoming.name))
            )
            ON CONFLICT DO NOTHING;";
    }

    private static async Task<PlantSchema> ResolveSchemaAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken)
    {
        const string findTableSql = @"
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_name = ANY(@tableNames)
              AND table_type = 'BASE TABLE'
            ORDER BY CASE table_name WHEN 'cay_trong' THEN 0 ELSE 1 END
            LIMIT 1;";

        string? table;
        await using (var command = new NpgsqlCommand(findTableSql, connection))
        {
            command.Parameters.Add(new NpgsqlParameter("tableNames", NpgsqlDbType.Array | NpgsqlDbType.Text)
            {
                Value = SupportedTables
            });
            table = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
        }

        if (table is null)
            throw new InvalidOperationException("Không tìm thấy bảng public.cay_trong trong CSDL.");

        const string findColumnsSql = @"
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = @tableName;";
        var columns = new HashSet<string>(StringComparer.Ordinal);
        await using (var command = new NpgsqlCommand(findColumnsSql, connection))
        {
            command.Parameters.Add(new NpgsqlParameter("tableName", NpgsqlDbType.Text) { Value = table });
            await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken)
                .ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                columns.Add(reader.GetString(0));
        }

        bool snakeCase = string.Equals(table, "cay_trong", StringComparison.Ordinal);
        string idColumn = snakeCase ? "ma_cay_trong" : "CayTrongID";
        string nameColumn = snakeCase ? "ten_cay_trong" : "TenCay";
        string[] descriptionCandidates = snakeCase
            ? new[] { "mo_ta", "MoTa" }
            : new[] { "MoTa", "mo_ta" };
        string? descriptionColumn = descriptionCandidates.FirstOrDefault(columns.Contains);

        if (!columns.Contains(idColumn) || !columns.Contains(nameColumn))
        {
            throw new InvalidOperationException(
                $"Bảng public.{table} cần có các cột {idColumn} và {nameColumn}.");
        }

        return new PlantSchema(table, idColumn, nameColumn, descriptionColumn);
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Vui lòng nhập tên cây trồng.", nameof(name));
        return name.Trim();
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static void EnsureDescriptionSupported(PlantSchema schema, string? description)
    {
        if (schema.DescriptionColumn is null && description is not null)
        {
            throw new InvalidOperationException(
                "Bảng cây trồng trong CSDL chưa có cột mô tả. Không có thay đổi nào được lưu.");
        }
    }

    private static void AddPlantParameters(
        NpgsqlCommand command,
        string name,
        string? description,
        bool includeDescription)
    {
        command.Parameters.Add(new NpgsqlParameter("name", NpgsqlDbType.Text) { Value = name });
        if (includeDescription)
        {
            command.Parameters.Add(new NpgsqlParameter("description", NpgsqlDbType.Text)
            {
                Value = description ?? string.Empty
            });
        }
    }

    private sealed record PlantSchema(
        string Table,
        string IdColumn,
        string NameColumn,
        string? DescriptionColumn)
    {
        public string QualifiedTable => "public." + Quote(Table);
    }
}
