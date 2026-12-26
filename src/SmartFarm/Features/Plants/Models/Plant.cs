namespace SmartFarm.Features.Plants.Models;

using System.Collections.Generic;

public sealed record Plant(long Id, string Name, string? Description);

public sealed record PlantImportRow(string Name, string? Description);

public sealed record PlantImportFile(
    IReadOnlyList<PlantImportRow> Rows,
    int DuplicateRows,
    int InvalidRows);

public sealed record PlantCatalog(IReadOnlyList<Plant> Plants, bool HasDescriptionColumn);

public sealed record PlantImportSummary(int AddedRows, int DuplicateRows, int InvalidRows);

public sealed record PlantOperationProgress(string Message, int Current, int Total);
