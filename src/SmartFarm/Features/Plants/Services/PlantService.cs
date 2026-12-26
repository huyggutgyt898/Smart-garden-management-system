namespace SmartFarm.Features.Plants.Services;

using System;
using System.Threading;
using System.Threading.Tasks;
using SmartFarm.Data.Repositories;
using SmartFarm.Features.Plants.Models;

public sealed class PlantService
{
    private readonly PlantRepository repository;

    public PlantService(PlantRepository repository)
    {
        this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public Task<PlantCatalog> GetCatalogAsync(CancellationToken cancellationToken = default) =>
        repository.GetCatalogAsync(cancellationToken);

    public Task<long> CreateAsync(
        string name,
        string? description,
        CancellationToken cancellationToken = default) =>
        repository.CreateAsync(name, description, cancellationToken);

    public Task UpdateAsync(
        long id,
        string name,
        string? description,
        CancellationToken cancellationToken = default) =>
        repository.UpdateAsync(id, name, description, cancellationToken);

    public Task DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        repository.DeleteAsync(id, cancellationToken);

    public async Task<PlantImportSummary> ImportAsync(
        string filePath,
        IProgress<PlantOperationProgress> progress,
        CancellationToken cancellationToken = default)
    {
        PlantImportFile file = await Task.Run(
            () => PlantExcelService.Read(
                filePath,
                (current, total) => progress.Report(new PlantOperationProgress("Đang đọc Excel", current, total)),
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        int addedRows = await repository.InsertImportedAsync(
            file.Rows,
            (current, total) => progress.Report(new PlantOperationProgress("Đang nhập loại cây", current, total)),
            cancellationToken).ConfigureAwait(false);

        int duplicateRows = file.DuplicateRows + file.Rows.Count - addedRows;
        return new PlantImportSummary(addedRows, duplicateRows, file.InvalidRows);
    }

    public async Task ExportAsync(
        string filePath,
        IProgress<PlantOperationProgress> progress,
        CancellationToken cancellationToken = default)
    {
        progress.Report(new PlantOperationProgress("Đang tải danh mục cây trồng", 0, 0));
        PlantCatalog catalog = await repository.GetCatalogAsync(cancellationToken).ConfigureAwait(false);

        await Task.Run(
            () => PlantExcelService.Write(
                filePath,
                catalog.Plants,
                (current, total) => progress.Report(new PlantOperationProgress("Đang tạo tệp Excel", current, total)),
                cancellationToken),
            cancellationToken).ConfigureAwait(false);
    }
}
