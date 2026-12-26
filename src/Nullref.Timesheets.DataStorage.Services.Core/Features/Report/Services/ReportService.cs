using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Services;

public interface IReportService
{
    [QueryMethod]
    Task<ReportSummaryModel> GetSummary(ReportSummaryFilterModel filter);
}

/// <summary>The overview for a given role without a signed-in caller. Internal: not an API operation.</summary>
public interface IReportSummarySource
{
    Task<ReportSummaryModel> Summarize(int weeks, UserRoleConstants role);
}

/// <summary>
/// Read-only roll-ups for the staff overview: hours and money by week, timesheets by status, one row per facility, receivables,
/// pay by worker type and what needs attention. Aggregated here so the browser never loads every timesheet.
/// </summary>
/// <remarks>
/// <para>
/// Money comes from the stored <c>calculated_line</c> rows the pay engine wrote on approval (never recalculated here), so only
/// <c>Approved</c> and <c>Invoiced</c> timesheets carry amounts and hours; the others are counted but add nothing.
/// Receivables come from the invoice lines.
/// </para>
/// <para>
/// A timesheet belongs to the week the facility files it under (its own <c>week_start</c>, in the facility's own week-start day and zone,
/// see <c>docs/pay-rules.md</c> section 1). To add facilities with different week-start days into one row, each timesheet is placed in
/// the Monday-based week that contains its fourth day, so a Sunday-start week lands with the Monday week it mostly overlaps.
/// </para>
/// <para>
/// Needs <c>TimesheetView</c>. Bill-side figures are null without <c>BillRateView</c> and pay-side figures without <c>PayRateView</c>;
/// nothing is zero-filled in their place.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ReportService : ServiceBase, IReportService, IReportSummarySource
{
    private const int StaleSubmittedDays = 7;

    public ReportService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<ReportSummaryModel> GetSummary(ReportSummaryFilterModel filter)
    {
        filter.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetView);
        return await Summarize(filter.Weeks, caller.Role);
    }

    /// <summary>The summary as a person of <paramref name="role"/> sees it. The weekly digest uses this to build one for a person who is not signed in.</summary>
    public async Task<ReportSummaryModel> Summarize(int weeks, UserRoleConstants role)
    {
        var filter = new ReportSummaryFilterModel { Weeks = weeks };
        filter.Validate();
        var canBill = RolePermissions.Has(role, PermissionConstants.BillRateView);
        var canPay = RolePermissions.Has(role, PermissionConstants.PayRateView);

        var today = LocalDate.FromDateTime(_dateService.Today);
        var todayOnly = today.ToDateOnly();
        var currentMonday = MondayOf(today);
        var firstMonday = currentMonday.PlusWeeks(-(filter.Weeks - 1));
        var weekIndex = Enumerable.Range(0, filter.Weeks).ToDictionary(i => firstMonday.PlusWeeks(i), i => i);

        // A sheet's week_start can sit up to three days either side of its Monday bucket.
        var from = firstMonday.PlusDays(-3).ToDateOnly();
        var to = currentMonday.PlusDays(6 + 3).ToDateOnly();
        var rows = (await _context.Timesheet
                .AsNoTracking()
                .Where(x => x.WeekStart >= from && x.WeekStart <= to)
                .Select(x => new ReportSheet(
                    x.Id,
                    x.WeekStart,
                    x.Status,
                    x.AssignmentId,
                    x.Assignment.FacilityId,
                    x.Assignment.ClinicianId,
                    x.Assignment.Clinician.FirstName + " " + x.Assignment.Clinician.LastName,
                    x.Assignment.Clinician.WorkerType,
                    x.Assignment.AccountManagerUserId,
                    x.Assignment.AccountManager == null ? null : x.Assignment.AccountManager.DisplayName,
                    x.SubmittedTimestamp,
                    x.ApprovedTimestamp,
                    x.ShiftEntryList.Where(e => !e.IsVoid).Max(e => (DateTime?)e.EndTimestamp),
                    x.Invoice == null ? null : x.Invoice.IssuedTimestamp,
                    x.Invoice == null ? null : x.Invoice.PaidTimestamp,
                    x.CalculatedLineList.Select(l => new ReportLine(l.RateType, l.Minutes, l.BillAmount, l.PayAmount)).ToList()))
                .ToListAsync())
            .Select(x => (Row: x, Index: weekIndex.TryGetValue(BucketOf(x.WeekStart), out var i) ? i : -1))
            .Where(x => x.Index >= 0)
            .ToList();

        var weekModels = Enumerable.Range(0, filter.Weeks)
            .Select(i => new ReportWeekModel { WeekStart = firstMonday.PlusWeeks(i), BilledAmount = canBill ? 0m : null, PayAmount = canPay ? 0m : null })
            .ToList();
        var weeklyBilled = new Dictionary<Guid, decimal[]>();
        var facilityTotals = new Dictionary<Guid, FacilityTotal>();
        var statusCounts = new Dictionary<TimesheetStatusConstants, (int Count, decimal Billed)>();
        decimal w2Pay = 0, contractorPay = 0;

        foreach (var (row, index) in rows)
        {
            var week = weekModels[index];
            week.TimesheetCount++;

            var total = facilityTotals.TryGetValue(row.FacilityId, out var t) ? t : facilityTotals[row.FacilityId] = new FacilityTotal();
            if (!weeklyBilled.ContainsKey(row.FacilityId))
                weeklyBilled[row.FacilityId] = new decimal[filter.Weeks];

            var hasMoney = row.Status is TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced;
            var billed = 0m;
            if (hasMoney)
            {
                foreach (var line in row.Lines)
                {
                    switch (line.RateType)
                    {
                        case RateTypeConstants.Overtime:
                            week.OvertimeMinutes += line.Minutes;
                            break;
                        case RateTypeConstants.DoubleTime:
                            week.DoubleTimeMinutes += line.Minutes;
                            break;
                        case RateTypeConstants.OnCall or RateTypeConstants.CallBack:
                            week.OnCallCallBackMinutes += line.Minutes;
                            break;
                        default: // Regular, Holiday and the flat rates
                            week.RegularMinutes += line.Minutes;
                            break;
                    }

                    total.Minutes += line.Minutes;
                    total.Billed += line.BillAmount;
                    total.Pay += line.PayAmount;
                    billed += line.BillAmount;
                    weeklyBilled[row.FacilityId][index] += line.BillAmount;
                    if (canBill) week.BilledAmount += line.BillAmount;
                    if (canPay) week.PayAmount += line.PayAmount;
                    if (row.WorkerType == WorkerTypeConstants.Contractor1099) contractorPay += line.PayAmount;
                    else w2Pay += line.PayAmount;
                }
            }

            statusCounts[row.Status] = statusCounts.TryGetValue(row.Status, out var c) ? (c.Count + 1, c.Billed + billed) : (1, billed);
        }

        var statusTotals = new[]
            {
                TimesheetStatusConstants.Draft, TimesheetStatusConstants.Submitted, TimesheetStatusConstants.Rejected,
                TimesheetStatusConstants.Approved, TimesheetStatusConstants.Invoiced,
            }
            .Select(s => new ReportStatusTotalModel
            {
                Status = s,
                Count = statusCounts.TryGetValue(s, out var c) ? c.Count : 0,
                BilledAmount = canBill ? (statusCounts.TryGetValue(s, out c) ? c.Billed : 0m) : null,
            })
            .ToList();

        var facilities = await _context.Facility.AsNoTracking().Where(x => x.IsActive).ToListAsync();
        var activeClinicians = (await _context.Assignment
                .AsNoTracking()
                .Where(x => x.Status == AssignmentStatusConstants.Active && x.Clinician.IsActive)
                .Select(x => new { x.FacilityId, x.ClinicianId })
                .Distinct()
                .ToListAsync())
            .GroupBy(x => x.FacilityId)
            .ToDictionary(g => g.Key, g => g.Count());
        var submitted = (await _context.Timesheet
                .AsNoTracking()
                .Where(x => x.Status == TimesheetStatusConstants.Submitted)
                .Select(x => x.Assignment.FacilityId)
                .ToListAsync())
            .GroupBy(x => x)
            .ToDictionary(g => g.Key, g => g.Count());

        var periodStartUtc = DateTime.SpecifyKind(firstMonday.ToDateOnly().ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var invoices = await _context.Invoice
            .AsNoTracking()
            .Where(x => x.Status == InvoiceStatusConstants.Draft
                || x.Status == InvoiceStatusConstants.Issued
                || (x.Status == InvoiceStatusConstants.Paid && x.PaidTimestamp >= periodStartUtc))
            .Select(x => new InvoiceRow(x.Id, x.FacilityId, x.Status, x.DueDate, x.IssuedTimestamp, x.InvoiceLineList.Sum(l => l.Amount)))
            .ToListAsync();

        var receivableByFacility = invoices
            .Where(x => x.Status == InvoiceStatusConstants.Issued)
            .GroupBy(x => x.FacilityId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Total));

        var facilityModels = facilities
            .Select(f =>
            {
                var total = facilityTotals.TryGetValue(f.Id, out var t) ? t : new FacilityTotal();
                return new ReportFacilityModel
                {
                    FacilityId = f.Id,
                    Name = f.Name,
                    City = f.City,
                    State = f.State,
                    PaymentTermsDays = f.PaymentTermsDays,
                    ActiveClinicians = activeClinicians.GetValueOrDefault(f.Id),
                    Minutes = total.Minutes,
                    BilledAmount = canBill ? total.Billed : null,
                    PayAmount = canPay ? total.Pay : null,
                    SubmittedCount = submitted.GetValueOrDefault(f.Id),
                    ReceivableAmount = canBill ? receivableByFacility.GetValueOrDefault(f.Id) : null,
                    WeeklyBilled = canBill ? (weeklyBilled.TryGetValue(f.Id, out var w) ? w.ToList() : Enumerable.Repeat(0m, filter.Weeks).ToList()) : null,
                };
            })
            .OrderByDescending(x => x.BilledAmount ?? 0m)
            .ThenByDescending(x => x.Minutes)
            .ThenBy(x => x.Name)
            .ToList();

        var model = new ReportSummaryModel
        {
            PeriodStart = firstMonday,
            PeriodEnd = currentMonday.PlusDays(6),
            Weeks = weekModels,
            StatusTotals = statusTotals,
            Facilities = facilityModels,
            Attention = await Attention(facilities, invoices, canBill),
        };

        if (canBill)
            model.Receivables = Receivables(invoices, todayOnly);

        if (canPay)
            model.PayByWorkerType = new ReportPayByWorkerTypeModel { W2Amount = w2Pay, Contractor1099Amount = contractorPay };

        var canClinician = RolePermissions.Has(role, PermissionConstants.ClinicianView);
        await new ReportInsights(_context, today, DateTime.SpecifyKind(_dateService.CurrentDate, DateTimeKind.Utc), canBill, canPay, canClinician)
            .Fill(model, rows.Select(x => (x.Row, x.Index)).ToList(), facilities);

        return model;
    }

    private static ReportReceivablesModel Receivables(List<InvoiceRow> invoices, DateOnly today)
    {
        var result = new ReportReceivablesModel();
        foreach (var invoice in invoices.Where(x => x.Status == InvoiceStatusConstants.Issued))
        {
            var due = invoice.DueDate ?? (invoice.IssuedTimestamp is { } issued ? DateOnly.FromDateTime(issued) : today);
            var days = due.DayNumber - today.DayNumber;
            var bucket = days < 0 ? result.Overdue : days <= 7 ? result.DueIn7 : days <= 30 ? result.DueIn8To30 : result.DueIn31To60;
            bucket.Amount += invoice.Total;
            bucket.Count++;
        }

        // Paid rows were only loaded when paid inside the period.
        result.CollectedAmount = invoices.Where(x => x.Status == InvoiceStatusConstants.Paid).Sum(x => x.Total);
        return result;
    }

    private async Task<List<ReportAttentionModel>> Attention(List<DbEntity.Facility> facilities, List<InvoiceRow> invoices, bool canBill)
    {
        var items = new List<ReportAttentionModel>();

        var rejected = await _context.Timesheet.AsNoTracking().CountAsync(x => x.Status == TimesheetStatusConstants.Rejected);
        if (rejected > 0)
            items.Add(new ReportAttentionModel { Kind = ReportAttentionKindConstants.RejectedTimesheets, Count = rejected });

        var cutoff = DateTime.SpecifyKind(_dateService.CurrentDate, DateTimeKind.Utc).AddDays(-StaleSubmittedDays);
        var stale = await _context.Timesheet.AsNoTracking()
            .CountAsync(x => x.Status == TimesheetStatusConstants.Submitted && x.SubmittedTimestamp < cutoff);
        if (stale > 0)
            items.Add(new ReportAttentionModel { Kind = ReportAttentionKindConstants.StaleSubmitted, Count = stale });

        var names = facilities.ToDictionary(x => x.Id, x => x.Name);
        foreach (var draft in invoices.Where(x => x.Status == InvoiceStatusConstants.Draft).OrderByDescending(x => x.Total))
        {
            items.Add(new ReportAttentionModel
            {
                Kind = ReportAttentionKindConstants.DraftInvoice,
                Count = 1,
                InvoiceId = draft.InvoiceId,
                FacilityId = draft.FacilityId,
                FacilityName = names.GetValueOrDefault(draft.FacilityId),
                Amount = canBill ? draft.Total : null,
            });
        }

        var pending = await _context.ShiftEntry.AsNoTracking().CountAsync(x => x.CorrectionStatus == CorrectionStatusConstants.Pending)
            + await _context.Expense.AsNoTracking().CountAsync(x => x.CorrectionStatus == CorrectionStatusConstants.Pending);
        if (pending > 0)
            items.Add(new ReportAttentionModel { Kind = ReportAttentionKindConstants.PendingCorrections, Count = pending });

        return items;
    }

    private static LocalDate MondayOf(LocalDate date) => date.PlusDays(-((int)date.DayOfWeek - 1));

    private static LocalDate BucketOf(DateOnly weekStart) => MondayOf(LocalDate.FromDateOnly(weekStart).PlusDays(3));

    private sealed record InvoiceRow(Guid InvoiceId, Guid FacilityId, InvoiceStatusConstants Status, DateOnly? DueDate, DateTime? IssuedTimestamp, decimal Total);

    private sealed class FacilityTotal
    {
        public int Minutes;
        public decimal Billed;
        public decimal Pay;
    }
}
