namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;

/// <summary>Reads what a layout needs from the database. Pure reads.</summary>
public static class PayrollExportLoader
{
    public static async Task<PayrollExportSettings> LoadSettings(DataContext context)
    {
        var setting = await context.PayrollExportSetting.AsNoTracking().OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
        var overrides = await context.PayrollCodeMap.AsNoTracking().ToDictionaryAsync(x => x.Key, x => x.Code ?? string.Empty);

        // A row replaces the built-in code, even with an empty one: that is how staff say "no code for this".
        var codes = PayrollExportDefaults.Codes.ToDictionary(x => x.Key, x => overrides.TryGetValue(x.Key, out var code) ? code : x.DefaultCode);
        return new PayrollExportSettings(
            setting?.CompanyCode ?? string.Empty,
            setting?.BatchIdPrefix ?? string.Empty,
            setting?.ContractorAccount ?? string.Empty,
            setting?.ExpenseAccount ?? string.Empty,
            codes);
    }

    public static async Task<PayrollExportContext> Load(DataContext context, DbEntity.PayrollBatch batch)
    {
        var lines = batch.PayrollBatchLineList.OrderBy(x => x.SortOrder).ToList();

        var clinicianIds = lines.Select(x => x.ClinicianId).Distinct().ToList();
        var clinicians = await context.Clinician.AsNoTracking().Where(x => clinicianIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);

        var timesheetIds = lines.Where(x => x.TimesheetId != null).Select(x => x.TimesheetId!.Value).Distinct().ToList();
        var weeks = await context.Timesheet.AsNoTracking().Where(x => timesheetIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.WeekStart);

        var expenseIds = lines.Where(x => x.ExpenseId != null).Select(x => x.ExpenseId!.Value).Distinct().ToList();
        var expenseTypes = await context.Expense.AsNoTracking().Where(x => expenseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.ExpenseType);

        var assignmentIds = lines.Where(x => x.AssignmentId != null).Select(x => x.AssignmentId!.Value).Distinct().ToList();
        var assignments = await context.Assignment.AsNoTracking()
            .Where(x => assignmentIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Title, FacilityName = x.Facility.Name })
            .ToListAsync();
        var labels = assignments.ToDictionary(x => x.Id, x => string.IsNullOrWhiteSpace(x.Title) ? x.FacilityName : $"{x.Title} at {x.FacilityName}");

        return new PayrollExportContext(batch, lines, clinicians, weeks, expenseTypes, labels, await LoadSettings(context));
    }
}
