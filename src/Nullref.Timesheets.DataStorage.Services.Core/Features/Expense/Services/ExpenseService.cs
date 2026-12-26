using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Services;

public interface IExpenseService
{
    [QueryMethod]
    Task<List<ExpenseModel>> List(Guid timesheetId);
    [QueryMethod]
    Task<MileageQuoteModel> MileageQuote(Guid timesheetId, LocalDate date);
    [CommandMethod]
    Task<ExpenseModel> Add(Guid timesheetId, SaveExpenseModel model);
    [CommandMethod]
    Task<ExpenseModel> Update(Guid timesheetId, Guid expenseId, SaveExpenseModel model);
    [CommandMethod]
    Task Delete(Guid timesheetId, Guid expenseId);
    [CommandMethod]
    Task<ExpenseModel> AddReceipt(Guid timesheetId, Guid expenseId, AddReceiptModel model);
    [QueryMethod]
    Task<ReceiptContentModel> GetReceipt(Guid timesheetId, Guid expenseId, Guid receiptId);
    [CommandMethod]
    Task<ExpenseModel> DeleteReceipt(Guid timesheetId, Guid expenseId, Guid receiptId);
}

/// <summary>
/// Out-of-pocket expenses on a timesheet: mileage, travel, lodging, meals, other.
/// </summary>
/// <remarks>
/// <para>
/// Expenses ride with the timesheet: the clinician adds, changes and removes them (and their receipts) while
/// the timesheet is a draft or rejected; they are approved when the timesheet is approved and locked after.
/// Approvers, staff and the clinician can read them and download receipts. After approval an expense changes
/// only through a correction (<c>IExpenseCorrectionService</c>), the same way approved time does.
/// </para>
/// <para>
/// Mileage is priced by the server: miles times the per-mile rate in force on the expense date (<see cref="Utilities.MileageRates"/>), once for
/// pay and once for billing. Anything else is the amount the clinician enters; a billable one is billed at that amount plus the facility's
/// <c>expense_markup_percent</c>. The facility's per-type caps (<c>expense_policy</c>) are checked on every save, and an expense over its
/// receipt threshold (default $75, never for mileage) blocks submitting until a receipt is attached.
/// </para>
/// <para>
/// Receipts are PDF, JPEG or PNG up to 5 MB, at most five per expense. The file's own signature decides the
/// type (the declared content type is only a claim), and the stored name is stripped to a bare file name.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ExpenseService : ServiceBase, IExpenseService
{
    public const int MaxReceiptsPerExpense = 5;

    public ExpenseService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<List<ExpenseModel>> List(Guid timesheetId)
    {
        await EnsureVisible(timesheetId);

        return await GetModels(timesheetId, null);
    }

    public async Task<MileageQuoteModel> MileageQuote(Guid timesheetId, LocalDate date)
    {
        await EnsureVisible(timesheetId);

        var timesheet = await _context.Timesheet.AsNoTracking()
            .Include(x => x.Assignment)
            .FirstAsync(x => x.Id == timesheetId);

        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        if (date < weekStart || date > FacilityCalendar.WeekEndOf(weekStart))
            throw new RequestValidationException(nameof(date), "The date is outside this timesheet's week.");

        var (pay, _) = await MileageRates.Resolve(_context, timesheet.AssignmentId, timesheet.Assignment.FacilityId, date.ToDateOnly());
        return new MileageQuoteModel { ExpenseDate = date, RatePerMile = pay };
    }

    public async Task<ExpenseModel> Add(Guid timesheetId, SaveExpenseModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);
        ValidateDate(timesheet, model);

        var entity = new DbEntity.Expense { TimesheetId = timesheet.Id };
        await Apply(entity, model, timesheet, []);

        _context.Expense.Add(entity);
        await _context.SaveChangesAsync();

        return (await GetModels(timesheetId, entity.Id)).First();
    }

    public async Task<ExpenseModel> Update(Guid timesheetId, Guid expenseId, SaveExpenseModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);
        ValidateDate(timesheet, model);

        var entity = await FindExpense(timesheetId, expenseId, includeReceipts: false);
        await Apply(entity, model, timesheet, [entity.Id]);
        await _context.SaveChangesAsync();

        return (await GetModels(timesheetId, expenseId)).First();
    }

    public async Task Delete(Guid timesheetId, Guid expenseId)
    {
        await RequirePermission(PermissionConstants.TimesheetRecord);
        await OwnEditableTimesheet(timesheetId);

        var entity = await FindExpense(timesheetId, expenseId, includeReceipts: true);

        _context.ExpenseReceipt.RemoveRange(entity.ExpenseReceiptList);
        _context.Expense.Remove(entity);
        await _context.SaveChangesAsync();
    }

    public async Task<ExpenseModel> AddReceipt(Guid timesheetId, Guid expenseId, AddReceiptModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var expense = await FindExpense(timesheetId, expenseId, includeReceipts: false);
        await OwnTimesheetForReceipts(timesheetId, expense);

        var receiptCount = await _context.ExpenseReceipt.CountAsync(x => x.ExpenseId == expenseId);
        if (receiptCount >= MaxReceiptsPerExpense)
            throw new RequestValidationException(nameof(model.Content), $"An expense has at most {MaxReceiptsPerExpense} receipts.");

        var type = ReceiptFiles.SniffReceiptType(model.Content)
            ?? throw new RequestValidationException(nameof(model.Content), "A receipt must be a PDF, JPEG or PNG file.");

        if (!string.Equals(type, model.ContentType, StringComparison.OrdinalIgnoreCase))
            throw new RequestValidationException(nameof(model.ContentType), "The file is not of the type it was declared as.");

        var receipt = new DbEntity.ExpenseReceipt
        {
            ExpenseId = expense.Id,
            FileName = ReceiptFiles.SafeFileName(model.FileName),
            ContentType = type,
            SizeBytes = model.Content.Length,
            Content = model.Content,
        };
        _context.ExpenseReceipt.Add(receipt);
        await _context.SaveChangesAsync();

        return (await GetModels(timesheetId, expenseId)).First();
    }

    public async Task<ReceiptContentModel> GetReceipt(Guid timesheetId, Guid expenseId, Guid receiptId)
    {
        await EnsureVisible(timesheetId);

        var receipt = await _context.ExpenseReceipt
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == receiptId && x.ExpenseId == expenseId && x.Expense.TimesheetId == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.ExpenseReceipt));

        return new ReceiptContentModel { FileName = receipt.FileName, ContentType = receipt.ContentType, Content = receipt.Content };
    }

    public async Task<ExpenseModel> DeleteReceipt(Guid timesheetId, Guid expenseId, Guid receiptId)
    {
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var expense = await FindExpense(timesheetId, expenseId, includeReceipts: false);
        await OwnTimesheetForReceipts(timesheetId, expense);
        var receipt = await _context.ExpenseReceipt
            .FirstOrDefaultAsync(x => x.Id == receiptId && x.ExpenseId == expenseId)
            .ThrowIfNotFoundAsync(nameof(_context.ExpenseReceipt));

        _context.ExpenseReceipt.Remove(receipt);
        await _context.SaveChangesAsync();

        return (await GetModels(timesheetId, expenseId)).First();
    }

    /// <summary>
    /// The timesheet's expenses (or just one) with receipt details. Projects the receipt columns it needs
    /// so the file bytes are never loaded for a listing.
    /// </summary>
    private async Task<List<ExpenseModel>> GetModels(Guid timesheetId, Guid? expenseId)
    {
        var caller = await GetCaller();
        var canSeeBill = RolePermissions.Has(caller.Role, PermissionConstants.BillRateView);

        var facilityId = await _context.Timesheet.AsNoTracking()
            .Where(x => x.Id == timesheetId).Select(x => x.Assignment.FacilityId).FirstAsync();
        var policies = await _context.ExpensePolicy.AsNoTracking().Where(x => x.FacilityId == facilityId).ToListAsync();

        var effective = DerivedTotals.EffectiveExpenses(await _context.Expense.AsNoTracking().Where(x => x.TimesheetId == timesheetId).ToListAsync())
            .Select(x => x.Id).ToHashSet();

        var rows = await _context.Expense
            .AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId && (expenseId == null || x.Id == expenseId))
            .OrderBy(x => x.ExpenseDate).ThenBy(x => x.Description).ThenBy(x => x.CreatedTimestamp)
            .Select(x => new
            {
                Expense = x,
                Receipts = x.ExpenseReceiptList
                    .OrderBy(r => r.FileName)
                    .Select(r => new ReceiptModel { ReceiptId = r.Id, FileName = r.FileName, ContentType = r.ContentType, SizeBytes = r.SizeBytes })
                    .ToList(),
            })
            .ToListAsync();

        return rows.Select(r =>
        {
            var model = r.Expense.ToModel();
            model.Receipts = r.Receipts;
            model.IsEffective = effective.Contains(r.Expense.Id);
            model.ReceiptRequiredOver = ExpenseRules.ReceiptThreshold(r.Expense.ExpenseType, policies);
            model.NeedsReceipt = model.IsEffective && model.ReceiptRequiredOver is { } over && model.Amount > over && r.Receipts.Count == 0;
            if (!canSeeBill)
            {
                model.BillAmount = null;
                model.BillRatePerMile = null;
            }

            return model;
        }).ToList();
    }

    private async Task EnsureVisible(Guid timesheetId)
    {
        if (!await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId))
            throw new EntityNotFoundException(nameof(_context.Timesheet));
    }

    private async Task<DbEntity.Timesheet> OwnEditableTimesheet(Guid timesheetId)
    {
        var clinicianId = await GetCallerClinicianId();

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        if (!timesheet.Status.IsEditable())
            throw new RequestValidationException(nameof(timesheetId), "The timesheet can no longer be edited.");

        return timesheet;
    }

    /// <summary>Receipts can be added while the timesheet is editable, and to a correction that is waiting for a decision.</summary>
    private async Task OwnTimesheetForReceipts(Guid timesheetId, DbEntity.Expense expense)
    {
        var clinicianId = await GetCallerClinicianId();

        var timesheet = await _context.Timesheet
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        var pendingCorrection = expense.CorrectionStatus == CorrectionStatusConstants.Pending && !expense.IsVoid;
        if (!timesheet.Status.IsEditable() && !pendingCorrection)
            throw new RequestValidationException(nameof(timesheetId), "The timesheet can no longer be edited.");
    }

    private async Task<DbEntity.Expense> FindExpense(Guid timesheetId, Guid expenseId, bool includeReceipts)
    {
        // Content is not loaded here: only the receipt rows are needed to count and list them.
        var query = _context.Expense.Where(x => x.Id == expenseId && x.TimesheetId == timesheetId);
        if (includeReceipts)
            query = query.Include(x => x.ExpenseReceiptList);

        return await query.FirstOrDefaultAsync().ThrowIfNotFoundAsync(nameof(_context.Expense));
    }

    internal static void ValidateDate(DbEntity.Timesheet timesheet, SaveExpenseModel model)
    {
        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        if (model.ExpenseDate < weekStart || model.ExpenseDate > FacilityCalendar.WeekEndOf(weekStart))
            throw new RequestValidationException(nameof(model.ExpenseDate), "The expense date is outside this timesheet's week.");
    }

    /// <summary>Prices the expense, checks the facility's caps, and copies the model onto the row.</summary>
    internal static async Task ApplyPriced(
        DataContext context, DbEntity.Expense entity, SaveExpenseModel model, DbEntity.Timesheet timesheet, IReadOnlyCollection<Guid> replacing)
    {
        var date = model.ExpenseDate.ToDateOnly();
        var facility = timesheet.Assignment.Facility;

        var price = await ExpenseRules.Price(context, timesheet.Assignment, facility, model.ExpenseType, date, model.Miles, model.Amount);
        await ExpenseRules.ThrowIfOverPolicy(context, facility, timesheet.Id, model.ExpenseType, date, price.PayAmount, replacing);

        entity.ExpenseType = model.ExpenseType;
        entity.ExpenseDate = date;
        entity.Description = model.Description;
        entity.PayAmount = price.PayAmount;
        entity.BillAmount = price.BillAmount;
        entity.Miles = model.Miles;
        entity.PayRatePerMile = price.PayRatePerMile;
        entity.BillRatePerMile = price.BillRatePerMile;
        entity.FromText = model.FromText;
        entity.ToText = model.ToText;
        entity.IsBillable = model.IsBillable;
    }

    private Task Apply(DbEntity.Expense entity, SaveExpenseModel model, DbEntity.Timesheet timesheet, IReadOnlyCollection<Guid> replacing)
        => ApplyPriced(_context, entity, model, timesheet, replacing);
}
