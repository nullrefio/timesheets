using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;

public interface IPayrollBatchService
{
    [QueryMethod]
    Task<PaginatedResponseModel<PayrollBatchListModel>> List(PayrollBatchQueryModel query);
    [QueryMethod("Find")]
    Task<PayrollBatchModel> Get(Guid payrollBatchId);
    [QueryMethod]
    Task<PaginatedResponseModel<PayrollBatchLineModel>> ListLines(Guid payrollBatchId, PayrollBatchLineQueryModel query);
    [CommandMethod]
    Task<PayrollBatchModel> CreateDraft(CreatePayrollBatchModel model);
    [CommandMethod]
    Task<PayrollBatchModel> Rebuild(Guid payrollBatchId);
    [CommandMethod]
    Task DeleteDraft(Guid payrollBatchId);
    [CommandMethod]
    Task<PayrollBatchModel> Export(Guid payrollBatchId, string layout = "Generic");
    [QueryMethod]
    Task<PayrollCsvModel> GetCsv(Guid payrollBatchId, string layout = "Generic");
    [QueryMethod]
    Task<List<PayrollLayoutModel>> ListLayouts();
    [QueryMethod]
    Task<PayrollExportPreviewModel> GetPreview(Guid payrollBatchId, string layout = "Generic");
}

/// <summary>
/// Pay-period batches handed to the payroll provider as a CSV in one of the registered layouts (<see cref="PayrollExportLayouts"/>). Gross amounts only; tax, withholding and
/// payment belong to the provider.
/// </summary>
/// <remarks>
/// <para>Lifecycle: <c>Draft</c> → <c>Exported</c>. A draft is a snapshot from <see cref="PayrollBatchBuilder"/>; nothing is locked.
/// <see cref="Export"/> refuses a stale draft, then puts each timesheet in this batch (a timesheet is in at most one) and
/// records the file name. Corrections to time that an exported batch already paid come out as credit or debit lines in the
/// next batch; the timesheet stays in its original batch.</para>
/// Reads need <c>PayrollView</c>; every change needs <c>PayrollManage</c>.
/// </remarks>
[ScopedLifetime]
public class PayrollBatchService : ServiceBase, IPayrollBatchService
{
    public PayrollBatchService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<PayrollBatchListModel>> List(PayrollBatchQueryModel query)
    {
        query.Validate();
        await RequirePermission(PermissionConstants.PayrollView);

        // The page's worker types are looked up once, after the page is read and before it is mapped.
        var workerTypes = new Dictionary<Guid, WorkerTypeConstants>();
        return await _context.PayrollBatch.AsNoTracking()
            .WhereNotNull(query.Status, v => x => x.Status == v)
            .Include(x => x.PayrollBatchLineList)
            .Mapper(query, async items => workerTypes = await WorkerTypes(items.SelectMany(x => x.PayrollBatchLineList)), x => x.ToModel(new PayrollBatchListModel(), workerTypes))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<PayrollBatchModel> Get(Guid payrollBatchId)
    {
        await RequirePermission(PermissionConstants.PayrollView);

        var entity = await _context.PayrollBatch
            .AsNoTracking()
            .Include(x => x.PayrollBatchLineList)
            .FirstOrDefaultAsync(x => x.Id == payrollBatchId)
            .ThrowIfNotFoundAsync(nameof(_context.PayrollBatch));

        var model = entity.ToModel(new PayrollBatchModel(), await WorkerTypes(entity.PayrollBatchLineList));
        model.Notes = entity.Notes;
        return model;
    }

    public async Task<PaginatedResponseModel<PayrollBatchLineModel>> ListLines(Guid payrollBatchId, PayrollBatchLineQueryModel query)
    {
        query.Validate();
        await RequirePermission(PermissionConstants.PayrollView);

        if (!await _context.PayrollBatch.AnyAsync(x => x.Id == payrollBatchId))
            throw new EntityNotFoundException(nameof(_context.PayrollBatch));

        // Only this page's clinicians are looked up.
        var names = new Dictionary<Guid, string>();
        return await _context.PayrollBatchLine.AsNoTracking()
            .Where(x => x.PayrollBatchId == payrollBatchId)
            .Mapper(query, async page => names = await ClinicianNames(page), x => x.ToModel(names))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<PayrollBatchModel> CreateDraft(CreatePayrollBatchModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.PayrollManage);

        var built = await PayrollBatchBuilder.Build(_context, model.PeriodStart.ToDateOnly(), model.PeriodEnd.ToDateOnly());
        if (built.Lines.Count == 0)
            throw new RequestValidationException(nameof(model.PeriodStart), "There is nothing to pay for that period.");

        var batch = new DbEntity.PayrollBatch
        {
            PeriodStart = model.PeriodStart.ToDateOnly(),
            PeriodEnd = model.PeriodEnd.ToDateOnly(),
            PayDate = model.PayDate?.ToDateOnly(),
            Notes = model.Notes,
        };
        foreach (var line in built.Lines)
            batch.PayrollBatchLineList.Add(line);

        _context.PayrollBatch.Add(batch);
        await _context.SaveChangesAsync();

        return await Get(batch.Id);
    }

    public async Task<PayrollBatchModel> Rebuild(Guid payrollBatchId)
    {
        await RequirePermission(PermissionConstants.PayrollManage);
        var batch = await LoadDraft(payrollBatchId);

        var built = await PayrollBatchBuilder.Build(_context, batch.PeriodStart, batch.PeriodEnd);

        _context.PayrollBatchLine.RemoveRange(batch.PayrollBatchLineList);
        batch.PayrollBatchLineList.Clear();
        foreach (var line in built.Lines)
            batch.PayrollBatchLineList.Add(line);

        await _context.SaveChangesAsync();
        return await Get(payrollBatchId);
    }

    public async Task DeleteDraft(Guid payrollBatchId)
    {
        await RequirePermission(PermissionConstants.PayrollManage);
        var batch = await LoadDraft(payrollBatchId);

        _context.PayrollBatchLine.RemoveRange(batch.PayrollBatchLineList);
        _context.PayrollBatch.Remove(batch);
        await _context.SaveChangesAsync();
    }

    public async Task<PayrollBatchModel> Export(Guid payrollBatchId, string layout = "Generic")
    {
        var caller = await RequirePermission(PermissionConstants.PayrollManage);
        var chosen = FindLayout(layout);
        var batch = await LoadDraft(payrollBatchId);

        if (batch.PayrollBatchLineList.Count == 0)
            throw new RequestValidationException(nameof(payrollBatchId), "A batch with no lines cannot be exported.");

        // Export exactly what was reviewed: if the world has moved on, rebuild and look again.
        var built = await PayrollBatchBuilder.Build(_context, batch.PeriodStart, batch.PeriodEnd);
        var stored = batch.PayrollBatchLineList.OrderBy(x => x.SortOrder).Select(PayrollBatchBuilder.Signature).ToList();
        var fresh = built.Lines.Select(PayrollBatchBuilder.Signature).ToList();
        if (!stored.SequenceEqual(fresh))
            throw new RequestValidationException(nameof(payrollBatchId), "The draft is out of date (time was approved, corrected or put in another batch since it was built). Rebuild it and review it before exporting.");

        var table = chosen.Build(await PayrollExportLoader.Load(_context, batch));
        if (table.Problems.Count > 0)
            throw new RequestValidationException(nameof(layout), $"The batch cannot be exported as {chosen.DisplayName}. {string.Join(" ", table.Problems)}");

        var timesheets = await _context.Timesheet.Where(x => built.TimesheetIdsToLock.Contains(x.Id)).ToListAsync();
        foreach (var timesheet in timesheets)
            timesheet.PayrollBatchId = batch.Id;

        batch.Status = PayrollBatchStatusConstants.Exported;
        batch.ExportedTimestamp = _dateService.CurrentDate;
        batch.ExportFileName = table.FileName;

        RecordAudit(caller, AuditEntityKindConstants.PayrollBatch, batch.Id, AuditActionConstants.PayrollExported,
            $"Exported the payroll batch for {AuditText.Date(batch.PeriodStart)} to {AuditText.Date(batch.PeriodEnd)} as {chosen.DisplayName} ({table.FileName}).",
            [
                new AuditChange("Status", "Draft", "Exported"),
                new AuditChange("Layout", null, chosen.DisplayName),
                new AuditChange("File", null, table.FileName),
                new AuditChange("Timesheets locked", null, timesheets.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ]);

        await _context.SaveChangesAsync();
        return await Get(payrollBatchId);
    }

    public async Task<PayrollCsvModel> GetCsv(Guid payrollBatchId, string layout = "Generic")
    {
        await RequirePermission(PermissionConstants.PayrollView);
        var chosen = FindLayout(layout);
        var batch = await LoadForRead(payrollBatchId);

        var table = chosen.Build(await PayrollExportLoader.Load(_context, batch));
        if (table.Problems.Count > 0)
            throw new RequestValidationException(nameof(layout), $"The batch cannot be written as {chosen.DisplayName}. {string.Join(" ", table.Problems)}");

        return new PayrollCsvModel
        {
            FileName = batch.Status == PayrollBatchStatusConstants.Exported ? table.FileName : $"draft-{table.FileName}",
            Content = table.ToCsv(),
        };
    }

    public Task<List<PayrollLayoutModel>> ListLayouts()
        => Task.FromResult(PayrollExportLayouts.All.Select(x => new PayrollLayoutModel
        {
            Key = x.Key,
            DisplayName = x.DisplayName,
            Description = x.Description,
            WorkerType = x.WorkerType ?? WorkerTypeConstants.Unknown,
        }).ToList());

    public async Task<PayrollExportPreviewModel> GetPreview(Guid payrollBatchId, string layout = "Generic")
    {
        await RequirePermission(PermissionConstants.PayrollView);
        var chosen = FindLayout(layout);
        var batch = await LoadForRead(payrollBatchId);

        var table = chosen.Build(await PayrollExportLoader.Load(_context, batch));
        return new PayrollExportPreviewModel
        {
            Layout = chosen.Key,
            FileName = table.FileName,
            Columns = table.Columns.ToList(),
            Rows = table.Rows.Take(PreviewRows).Select(r => new PayrollPreviewRowModel { Cells = r.ToList() }).ToList(),
            TotalRows = table.Rows.Count,
            Problems = table.Problems.ToList(),
            Warnings = table.Warnings.ToList(),
        };
    }

    private const int PreviewRows = 20;

    private static IPayrollExportLayout FindLayout(string? layout)
        => PayrollExportLayouts.Find(layout)
            ?? throw new RequestValidationException(nameof(layout), $"There is no payroll layout named '{layout}'.");

    private async Task<DbEntity.PayrollBatch> LoadForRead(Guid payrollBatchId)
        => await _context.PayrollBatch
            .AsNoTracking()
            .Include(x => x.PayrollBatchLineList)
            .FirstOrDefaultAsync(x => x.Id == payrollBatchId)
            .ThrowIfNotFoundAsync(nameof(_context.PayrollBatch));

    private async Task<DbEntity.PayrollBatch> LoadDraft(Guid payrollBatchId)
    {
        var batch = await _context.PayrollBatch
            .Include(x => x.PayrollBatchLineList)
            .FirstOrDefaultAsync(x => x.Id == payrollBatchId)
            .ThrowIfNotFoundAsync(nameof(_context.PayrollBatch));

        if (batch.Status != PayrollBatchStatusConstants.Draft)
            throw new RequestValidationException(nameof(payrollBatchId), $"The batch is {batch.Status}; this needs a Draft batch.");

        return batch;
    }

    private static string FileName(DbEntity.PayrollBatch batch)
        => $"payroll-{batch.PeriodStart:yyyyMMdd}-{batch.PeriodEnd:yyyyMMdd}-{batch.Id.ToString("N")[..8]}.csv";

    private async Task<Dictionary<Guid, string>> ClinicianNames(IEnumerable<DbEntity.PayrollBatchLine> lines)
    {
        var ids = lines.Select(x => x.ClinicianId).Distinct().ToList();
        return await _context.Clinician
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FirstName + " " + x.LastName);
    }

    private async Task<Dictionary<Guid, WorkerTypeConstants>> WorkerTypes(IEnumerable<DbEntity.PayrollBatchLine> lines)
    {
        var ids = lines.Select(x => x.ClinicianId).Distinct().ToList();
        return await _context.Clinician
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.WorkerType);
    }
}
