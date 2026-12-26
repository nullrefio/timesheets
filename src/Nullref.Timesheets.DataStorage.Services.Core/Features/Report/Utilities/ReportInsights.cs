using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Utilities;

/// <summary>One calculated line of an approved timesheet.</summary>
public sealed record ReportLine(RateTypeConstants RateType, int Minutes, decimal BillAmount, decimal PayAmount);

/// <summary>A timesheet in the report period with everything the overview cards need from it.</summary>
public sealed record ReportSheet(
    Guid Id,
    DateOnly WeekStart,
    TimesheetStatusConstants Status,
    Guid AssignmentId,
    Guid FacilityId,
    Guid ClinicianId,
    string ClinicianName,
    WorkerTypeConstants WorkerType,
    Guid? AccountManagerId,
    string? AccountManagerName,
    DateTime? SubmittedAt,
    DateTime? ApprovedAt,
    DateTime? ShiftEnd,
    DateTime? InvoiceIssuedAt,
    DateTime? InvoicePaidAt,
    List<ReportLine> Lines);

/// <summary>
/// The overview cards added in step 43, worked out on the server from the period's timesheets and a few targeted queries of their own. Bill-side figures
/// come back null without <c>BillRateView</c>, pay-side ones without <c>PayRateView</c>, and nothing is zero-filled in their place.
/// </summary>
public sealed class ReportInsights
{
    private const int SubmittedRiskDays = 2;
    private const int RunwayDays = 60;
    private const int CredentialDays = 30;
    private const int AssumedInvoiceRunDays = 7;
    private const int AssumedApprovalDays = 14;

    private readonly DataContext _context;
    private readonly DateOnly _today;
    private readonly DateTime _now;
    private readonly bool _canBill;
    private readonly bool _canPay;
    private readonly bool _canClinician;

    public ReportInsights(DataContext context, LocalDate today, DateTime nowUtc, bool canBill, bool canPay, bool canClinician)
    {
        _context = context;
        _today = today.ToDateOnly();
        _now = nowUtc;
        _canBill = canBill;
        _canPay = canPay;
        _canClinician = canClinician;
    }

    public async Task Fill(ReportSummaryModel model, IReadOnlyList<(ReportSheet Sheet, int Index)> rows, IReadOnlyList<DbEntity.Facility> facilities)
    {
        var weeks = model.Weeks.Count;
        var names = facilities.ToDictionary(x => x.Id, x => x.Name);
        var terms = facilities.ToDictionary(x => x.Id, x => x.PaymentTermsDays);

        if (_canBill && _canPay)
            model.Margin = Margin(rows, weeks, names);

        model.CycleTime = CycleTime(rows, model);
        model.OvertimeExposure = await OvertimeExposure(rows, names);
        model.Runway = await Runway();
        model.Flags = await Flags();
        if (_canClinician)
            model.CredentialsExpiring = await Credentials();

        if (_canBill)
        {
            var invoices = await LoadInvoices();
            var receivables = invoices.Select(x => x.Receivable).ToList();
            model.Dso = new ReportDsoModel
            {
                Days = ReportMath.Dso(receivables, _today),
                PreviousDays = ReportMath.Dso(receivables, _today.AddDays(-ReportMath.DsoDays)),
            };
            foreach (var facility in model.Facilities)
                facility.DsoDays = ReportMath.Dso(receivables, _today, facility.FacilityId);

            var pending = await LoadPending();
            model.CashForecast = await CashForecast(invoices, pending, terms);
            model.RevenueAtRisk = await RevenueAtRisk(invoices, pending);
        }
    }

    // ---- margin ----

    private static ReportMarginModel Margin(IReadOnlyList<(ReportSheet Sheet, int Index)> rows, int weeks, Dictionary<Guid, string> facilityNames)
    {
        var money = rows.Where(x => x.Sheet.Status is TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced && x.Sheet.Lines.Count > 0).ToList();
        return new ReportMarginModel
        {
            ByFacility = MarginRows(money, weeks, s => (s.FacilityId, facilityNames.GetValueOrDefault(s.FacilityId) ?? "Facility")),
            ByClinician = MarginRows(money, weeks, s => (s.ClinicianId, s.ClinicianName)),
            ByAccountManager = MarginRows(money, weeks, s => (s.AccountManagerId, s.AccountManagerName ?? "Unassigned")),
        };
    }

    private static List<ReportMarginRowModel> MarginRows(
        IEnumerable<(ReportSheet Sheet, int Index)> rows, int weeks, Func<ReportSheet, (Guid? Id, string Name)> key)
        => rows
            .GroupBy(x => key(x.Sheet))
            .Select(group =>
            {
                var billed = new decimal[weeks];
                var pay = new decimal[weeks];
                foreach (var (sheet, index) in group)
                {
                    foreach (var line in sheet.Lines)
                    {
                        billed[index] += line.BillAmount;
                        pay[index] += line.PayAmount;
                    }
                }

                var totalBilled = billed.Sum();
                var totalPay = pay.Sum();
                return new ReportMarginRowModel
                {
                    Id = group.Key.Id,
                    Name = group.Key.Name,
                    BilledAmount = totalBilled,
                    PayAmount = totalPay,
                    MarginAmount = totalBilled - totalPay,
                    MarginPercent = totalBilled > 0m ? Math.Round((totalBilled - totalPay) / totalBilled * 100m, 1, MidpointRounding.AwayFromZero) : null,
                    WeeklyMargin = billed.Zip(pay, (b, p) => b - p).ToList(),
                };
            })
            .OrderByDescending(x => x.MarginAmount)
            .ThenBy(x => x.Name)
            .ToList();

    // ---- cycle time ----

    private static ReportCycleTimeModel CycleTime(IReadOnlyList<(ReportSheet Sheet, int Index)> rows, ReportSummaryModel model)
    {
        static decimal Days(DateTime from, DateTime to) => Math.Max(0m, (decimal)(to - from).TotalDays);

        var steps = new (ReportCycleStepConstants Step, List<decimal> Days)[]
        {
            (ReportCycleStepConstants.ShiftEndToSubmitted, rows.Where(x => x.Sheet is { ShiftEnd: not null, SubmittedAt: not null }).Select(x => Days(x.Sheet.ShiftEnd!.Value, x.Sheet.SubmittedAt!.Value)).ToList()),
            (ReportCycleStepConstants.SubmittedToApproved, rows.Where(x => x.Sheet is { SubmittedAt: not null, ApprovedAt: not null }).Select(x => Days(x.Sheet.SubmittedAt!.Value, x.Sheet.ApprovedAt!.Value)).ToList()),
            (ReportCycleStepConstants.ApprovedToInvoiced, rows.Where(x => x.Sheet is { ApprovedAt: not null, InvoiceIssuedAt: not null }).Select(x => Days(x.Sheet.ApprovedAt!.Value, x.Sheet.InvoiceIssuedAt!.Value)).ToList()),
            (ReportCycleStepConstants.InvoicedToPaid, rows.Where(x => x.Sheet is { InvoiceIssuedAt: not null, InvoicePaidAt: not null }).Select(x => Days(x.Sheet.InvoiceIssuedAt!.Value, x.Sheet.InvoicePaidAt!.Value)).ToList()),
        };

        var weeks = model.Weeks.Count;
        var weekly = new List<decimal>[weeks];
        for (var i = 0; i < weeks; i++)
            weekly[i] = [];
        foreach (var (sheet, index) in rows.Where(x => x.Sheet is { ShiftEnd: not null, ApprovedAt: not null }))
            weekly[index].Add(Days(sheet.ShiftEnd!.Value, sheet.ApprovedAt!.Value));

        return new ReportCycleTimeModel
        {
            Steps = steps.Select(x =>
            {
                var sorted = x.Days.Order().ToList();
                return new ReportCycleStepModel
                {
                    Step = x.Step,
                    Samples = sorted.Count,
                    MedianDays = ReportMath.Rounded(ReportMath.Percentile(sorted, 0.5m)),
                    P90Days = ReportMath.Rounded(ReportMath.Percentile(sorted, 0.9m)),
                };
            }).ToList(),
            Weekly = weekly.Select((x, i) => new ReportCycleWeekModel { WeekStart = model.Weeks[i].WeekStart, MedianDays = ReportMath.Rounded(ReportMath.Median(x)) }).ToList(),
        };
    }

    // ---- overtime exposure ----

    private async Task<ReportOvertimeExposureModel> OvertimeExposure(IReadOnlyList<(ReportSheet Sheet, int Index)> rows, Dictionary<Guid, string> facilityNames)
    {
        var money = rows.Where(x => x.Sheet.Status is TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced).Select(x => x.Sheet).ToList();

        static (int Total, int Overtime, int DoubleTime) Minutes(IEnumerable<ReportSheet> sheets)
        {
            var lines = sheets.SelectMany(x => x.Lines).ToList();
            return (lines.Sum(x => x.Minutes),
                lines.Where(x => x.RateType == RateTypeConstants.Overtime).Sum(x => x.Minutes),
                lines.Where(x => x.RateType == RateTypeConstants.DoubleTime).Sum(x => x.Minutes));
        }

        var leaks = _canBill && _canPay ? await OvertimeLeaks() : [];
        var facilityRows = money
            .GroupBy(x => x.FacilityId)
            .Select(g => (Id: g.Key, Minutes: Minutes(g)))
            .Select(x => new ReportOvertimeRowModel
            {
                Id = x.Id,
                Name = facilityNames.GetValueOrDefault(x.Id) ?? "Facility",
                TotalMinutes = x.Minutes.Total,
                OvertimeMinutes = x.Minutes.Overtime,
                DoubleTimeMinutes = x.Minutes.DoubleTime,
                Leaks = leaks.TryGetValue(x.Id, out var found) ? found : [],
            })
            .ToList();
        foreach (var (facilityId, found) in leaks.Where(x => facilityRows.All(r => r.Id != x.Key)))
            facilityRows.Add(new ReportOvertimeRowModel { Id = facilityId, Name = facilityNames.GetValueOrDefault(facilityId) ?? "Facility", Leaks = found });

        var clinicianRows = money
            .GroupBy(x => (x.ClinicianId, x.ClinicianName))
            .Select(g => (g.Key, Minutes: Minutes(g)))
            .Where(x => x.Minutes.Overtime + x.Minutes.DoubleTime > 0)
            .Select(x => new ReportOvertimeRowModel
            {
                Id = x.Key.ClinicianId,
                Name = x.Key.ClinicianName,
                TotalMinutes = x.Minutes.Total,
                OvertimeMinutes = x.Minutes.Overtime,
                DoubleTimeMinutes = x.Minutes.DoubleTime,
            });

        static decimal Share(ReportOvertimeRowModel x) => x.TotalMinutes == 0 ? 0m : (decimal)(x.OvertimeMinutes + x.DoubleTimeMinutes) / x.TotalMinutes;

        return new ReportOvertimeExposureModel
        {
            ByFacility = facilityRows
                .Where(x => x.OvertimeMinutes + x.DoubleTimeMinutes > 0 || x.Leaks.Count > 0)
                .OrderByDescending(Share).ThenBy(x => x.Name).ToList(),
            ByClinician = clinicianRows.OrderByDescending(Share).ThenBy(x => x.Name).Take(10).ToList(),
        };
    }

    /// <summary>Margin leaks on the rate cards in force today for active assignments that can pay overtime, by facility.</summary>
    private async Task<Dictionary<Guid, List<ReportOvertimeLeakConstants>>> OvertimeLeaks()
    {
        var lines = await _context.RateLine
            .AsNoTracking()
            .Where(x => (x.RateType == RateTypeConstants.Regular || x.RateType == RateTypeConstants.Overtime)
                && x.RateCard.EffectiveFrom <= _today && (x.RateCard.EffectiveTo == null || x.RateCard.EffectiveTo >= _today)
                && x.RateCard.Assignment.Status == AssignmentStatusConstants.Active
                && x.RateCard.Assignment.OvertimeRule != OvertimeRuleConstants.None)
            .Select(x => new { x.RateCard.AssignmentId, x.RateCard.Assignment.FacilityId, x.RateType, x.PayRate, x.BillRate })
            .ToListAsync();

        var result = new Dictionary<Guid, List<ReportOvertimeLeakConstants>>();
        foreach (var assignment in lines.GroupBy(x => (x.AssignmentId, x.FacilityId)))
        {
            var regular = assignment.FirstOrDefault(x => x.RateType == RateTypeConstants.Regular);
            var overtime = assignment.FirstOrDefault(x => x.RateType == RateTypeConstants.Overtime);
            if (regular is null || overtime is null)
                continue;

            var found = new List<ReportOvertimeLeakConstants>();
            if (overtime.PayRate > 0m && overtime.BillRate <= 0m)
                found.Add(ReportOvertimeLeakConstants.NoBillRate);
            else if (regular.PayRate > 0m && regular.BillRate > 0m && overtime.BillRate / regular.BillRate < overtime.PayRate / regular.PayRate)
                found.Add(ReportOvertimeLeakConstants.BillMultiplierBelowPay);

            if (found.Count == 0)
                continue;

            if (!result.TryGetValue(assignment.Key.FacilityId, out var list))
                result[assignment.Key.FacilityId] = list = [];
            foreach (var leak in found.Where(x => !list.Contains(x)))
                list.Add(leak);
        }

        return result;
    }

    // ---- runway ----

    private async Task<List<ReportRunwayItemModel>> Runway()
    {
        var last = _today.AddDays(RunwayDays);
        var assignments = await _context.Assignment
            .AsNoTracking()
            .Where(x => x.Status == AssignmentStatusConstants.Active && x.EndDate >= _today && x.EndDate <= last)
            .Select(x => new
            {
                x.Id,
                Clinician = x.Clinician.FirstName + " " + x.Clinician.LastName,
                Facility = x.Facility.Name,
                x.EndDate,
                x.ExternalSource,
                x.ExternalReference,
            })
            .ToListAsync();
        if (assignments.Count == 0)
            return [];

        var runRate = new Dictionary<Guid, decimal>();
        if (_canBill)
        {
            var ids = assignments.Select(x => x.Id).ToList();
            var from = _today.AddDays(-28);
            var weeksBilled = await _context.CalculatedLine
                .AsNoTracking()
                .Where(x => x.Timesheet.WeekStart >= from
                    && (x.Timesheet.Status == TimesheetStatusConstants.Approved || x.Timesheet.Status == TimesheetStatusConstants.Invoiced)
                    && ids.Contains(x.Timesheet.AssignmentId))
                .GroupBy(x => new { x.Timesheet.AssignmentId, x.Timesheet.WeekStart })
                .Select(g => new { g.Key.AssignmentId, g.Key.WeekStart, Bill = g.Sum(l => l.BillAmount) })
                .ToListAsync();
            foreach (var group in weeksBilled.GroupBy(x => x.AssignmentId))
                runRate[group.Key] = Math.Round(group.Sum(x => x.Bill) / group.Count(), 2);
        }

        return assignments
            .OrderBy(x => x.EndDate).ThenBy(x => x.Clinician)
            .Select(x =>
            {
                var daysLeft = x.EndDate.DayNumber - _today.DayNumber;
                var weekly = _canBill ? runRate.GetValueOrDefault(x.Id) : (decimal?)null;
                return new ReportRunwayItemModel
                {
                    AssignmentId = x.Id,
                    ClinicianName = x.Clinician,
                    FacilityName = x.Facility,
                    EndDate = LocalDate.FromDateOnly(x.EndDate),
                    DaysLeft = daysLeft,
                    WeeklyBilled = weekly,
                    RevenueAtStake = weekly is null ? null : Math.Round(weekly.Value * Math.Max(1, (int)Math.Ceiling(daysLeft / 7.0)), 2),
                    ExternalSource = x.ExternalSource,
                    ExternalReference = x.ExternalReference,
                };
            })
            .ToList();
    }

    // ---- credentials and flags ----

    private async Task<ReportExpiringCredentialsModel> Credentials()
    {
        var cutoff = _today.AddDays(CredentialDays);
        var rows = (await _context.ClinicianCredential
                .AsNoTracking()
                .Where(x => x.ExpiresDate != null && x.ExpiresDate <= cutoff && x.Clinician.IsActive && x.CredentialType.IsActive)
                .Select(x => new
                {
                    x.ClinicianId,
                    Clinician = x.Clinician.FirstName + " " + x.Clinician.LastName,
                    Type = x.CredentialType.Name,
                    Expires = x.ExpiresDate!.Value,
                })
                .ToListAsync())
            .OrderBy(x => x.Expires).ThenBy(x => x.Clinician)
            .ToList();

        return new ReportExpiringCredentialsModel
        {
            Count = rows.Count,
            ExpiredCount = rows.Count(x => x.Expires < _today),
            Items = rows.Take(10).Select(x => new ReportExpiringCredentialModel
            {
                ClinicianId = x.ClinicianId,
                ClinicianName = x.Clinician,
                CredentialType = x.Type,
                ExpiresDate = LocalDate.FromDateOnly(x.Expires),
                DaysLeft = x.Expires.DayNumber - _today.DayNumber,
            }).ToList(),
        };
    }

    private async Task<List<ReportFlagCountModel>> Flags()
        => (await _context.TimesheetFlag
                .AsNoTracking()
                .Where(x => x.AcknowledgedTimestamp == null && x.Timesheet.Status != TimesheetStatusConstants.Invoiced)
                .GroupBy(x => x.Kind)
                .Select(g => new { Kind = g.Key, Count = g.Count(), Severity = g.Max(f => f.Severity) })
                .ToListAsync())
            .OrderByDescending(x => x.Severity).ThenByDescending(x => x.Count).ThenBy(x => x.Kind)
            .Select(x => new ReportFlagCountModel { Kind = x.Kind, Count = x.Count, Severity = x.Severity })
            .ToList();

    // ---- receivables, cash and risk ----

    private sealed record LoadedInvoice(Guid Id, InvoiceStatusConstants Status, decimal PaidAmount, ReceivableInvoice Receivable);

    private sealed record PendingSheet(Guid Id, Guid AssignmentId, Guid FacilityId, DateOnly WeekStart, TimesheetStatusConstants Status, DateTime? SubmittedAt);

    private async Task<List<LoadedInvoice>> LoadInvoices()
    {
        // Far enough back to rebuild what was owed 90 days ago, and anything still open however old.
        var cut = _now.AddDays(-(2 * ReportMath.DsoDays + 10));
        var raw = await _context.Invoice
            .AsNoTracking()
            .Where(x => x.IssuedTimestamp != null && x.Status != InvoiceStatusConstants.Draft
                && (x.Status == InvoiceStatusConstants.Issued || x.IssuedTimestamp >= cut
                    || (x.PaidTimestamp != null && x.PaidTimestamp >= cut) || (x.VoidedTimestamp != null && x.VoidedTimestamp >= cut)))
            .Select(x => new
            {
                x.Id,
                x.FacilityId,
                x.Status,
                Issued = x.IssuedTimestamp!.Value,
                x.VoidedTimestamp,
                x.PaidTimestamp,
                x.DueDate,
                Total = x.InvoiceLineList.Sum(l => l.Amount),
                x.PaidAmount,
            })
            .ToListAsync();

        var ids = raw.Select(x => x.Id).ToList();
        var payments = (await _context.InvoicePayment
                .AsNoTracking()
                .Where(x => ids.Contains(x.InvoiceId))
                .Select(x => new { x.InvoiceId, x.ReceivedDate, x.Amount })
                .ToListAsync())
            .ToLookup(x => x.InvoiceId);

        return raw.Select(x =>
        {
            var paid = payments[x.Id].Select(p => (p.ReceivedDate, p.Amount)).ToList();
            if (paid.Count == 0 && x.Status == InvoiceStatusConstants.Paid && x.PaidTimestamp is { } at)
                paid.Add((DateOnly.FromDateTime(at), x.Total));

            return new LoadedInvoice(x.Id, x.Status, x.PaidAmount, new ReceivableInvoice(
                x.FacilityId,
                DateOnly.FromDateTime(x.Issued),
                x.Status == InvoiceStatusConstants.Void ? DateOnly.FromDateTime(x.VoidedTimestamp ?? x.Issued) : null,
                x.DueDate,
                x.Total,
                paid));
        }).ToList();
    }

    private async Task<List<PendingSheet>> LoadPending()
    {
        // A draft counts once its week has ended (it started seven or more days ago).
        var draftCutoff = _today.AddDays(-7);
        return await _context.Timesheet
            .AsNoTracking()
            .Where(x => x.Status == TimesheetStatusConstants.Submitted || x.Status == TimesheetStatusConstants.Rejected
                || (x.Status == TimesheetStatusConstants.Draft && x.WeekStart <= draftCutoff))
            .Select(x => new PendingSheet(x.Id, x.AssignmentId, x.Assignment.FacilityId, x.WeekStart, x.Status, x.SubmittedTimestamp))
            .ToListAsync();
    }

    private async Task<ReportCashForecastModel> CashForecast(List<LoadedInvoice> invoices, List<PendingSheet> pending, Dictionary<Guid, int> terms)
    {
        var receivables = invoices.Select(x => x.Receivable).ToList();
        var late = terms.Keys.ToDictionary(x => x, x => ReportMath.UsualDaysLate(receivables, x));
        int Late(Guid facility) => late.GetValueOrDefault(facility);
        int Terms(Guid facility) => terms.GetValueOrDefault(facility, 30);

        var buckets = new[] { (-89, -60), (-59, -30), (-29, 0), (1, 30), (31, 60), (61, 90) }
            .Select(x => new ReportCashBucketModel { StartDay = x.Item1, EndDay = x.Item2 })
            .ToList();

        var from = _today.AddDays(-89);
        foreach (var payment in await _context.InvoicePayment.AsNoTracking()
                     .Where(x => x.ReceivedDate >= from && x.ReceivedDate <= _today)
                     .Select(x => new { x.ReceivedDate, x.Amount })
                     .ToListAsync())
        {
            if (ReportMath.PastBucket(payment.ReceivedDate, _today) is { } past)
                buckets[past].Collected += payment.Amount;
        }

        foreach (var invoice in invoices.Where(x => x.Status == InvoiceStatusConstants.Issued))
        {
            var unpaid = invoice.Receivable.Total - invoice.PaidAmount;
            if (unpaid <= 0m)
                continue;

            var due = invoice.Receivable.DueDate ?? invoice.Receivable.Issued.AddDays(Terms(invoice.Receivable.FacilityId));
            if (ReportMath.FutureBucket(due.AddDays(Late(invoice.Receivable.FacilityId)), _today) is { } bucket)
                buckets[3 + bucket].OpenInvoices += unpaid;
        }

        var approved = await _context.CalculatedLine
            .AsNoTracking()
            .Where(x => x.Timesheet.Status == TimesheetStatusConstants.Approved && x.Timesheet.InvoiceId == null)
            .GroupBy(x => x.Timesheet.Assignment.FacilityId)
            .Select(g => new { FacilityId = g.Key, Bill = g.Sum(l => l.BillAmount) })
            .ToListAsync();
        foreach (var row in approved)
        {
            var expected = _today.AddDays(AssumedInvoiceRunDays + Terms(row.FacilityId) + Late(row.FacilityId));
            if (ReportMath.FutureBucket(expected, _today) is { } bucket)
                buckets[3 + bucket].ApprovedNotInvoiced += row.Bill;
        }

        var rate = await ApprovalRate();
        var estimates = await TimesheetEstimator.Estimate(_context,
            pending.Where(x => x.Status == TimesheetStatusConstants.Submitted).Select(x => new EstimateRequest(x.Id, x.AssignmentId, x.WeekStart)).ToList());
        foreach (var sheet in pending.Where(x => x.Status == TimesheetStatusConstants.Submitted))
        {
            var expected = _today.AddDays(AssumedApprovalDays + Terms(sheet.FacilityId) + Late(sheet.FacilityId));
            if (ReportMath.FutureBucket(expected, _today) is { } bucket)
                buckets[3 + bucket].SubmittedWeighted += Math.Round(estimates[sheet.Id].Bill * rate, 2);
        }

        return new ReportCashForecastModel { Buckets = buckets, ApprovalRate = Math.Round(rate, 4) };
    }

    /// <summary>Approvals as a share of approvals plus rejections, over everything recorded. 1 until something has been decided.</summary>
    private async Task<decimal> ApprovalRate()
    {
        var counts = await _context.ApprovalEvent
            .AsNoTracking()
            .Where(x => x.EventType == ApprovalEventTypeConstants.Approved || x.EventType == ApprovalEventTypeConstants.Rejected)
            .GroupBy(x => x.EventType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync();
        var approved = counts.FirstOrDefault(x => x.Type == ApprovalEventTypeConstants.Approved)?.Count ?? 0;
        var rejected = counts.FirstOrDefault(x => x.Type == ApprovalEventTypeConstants.Rejected)?.Count ?? 0;
        return approved + rejected == 0 ? 1m : (decimal)approved / (approved + rejected);
    }

    private async Task<ReportRevenueAtRiskModel> RevenueAtRisk(List<LoadedInvoice> invoices, List<PendingSheet> pending)
    {
        var estimates = await TimesheetEstimator.Estimate(_context, pending.Select(x => new EstimateRequest(x.Id, x.AssignmentId, x.WeekStart)).ToList());

        var drafts = pending.Where(x => x.Status == TimesheetStatusConstants.Draft && estimates[x.Id].Minutes > 0).ToList();
        var staleCutoff = _now.AddDays(-SubmittedRiskDays);
        var stale = pending.Where(x => x.Status == TimesheetStatusConstants.Submitted && x.SubmittedAt < staleCutoff).ToList();
        var rejected = pending.Where(x => x.Status == TimesheetStatusConstants.Rejected).ToList();

        var approvedLines = await _context.CalculatedLine
            .AsNoTracking()
            .Where(x => x.Timesheet.Status == TimesheetStatusConstants.Approved && x.Timesheet.InvoiceId == null)
            .Select(x => new { x.TimesheetId, x.BillAmount })
            .ToListAsync();

        var overdue = invoices
            .Where(x => x.Status == InvoiceStatusConstants.Issued && x.Receivable.DueDate is { } due && due < _today && x.Receivable.Total - x.PaidAmount > 0m)
            .ToList();

        decimal Sum(IEnumerable<PendingSheet> sheets) => sheets.Sum(x => estimates[x.Id].Bill);

        var staleFacilities = stale.Select(x => x.FacilityId).Distinct().ToList();
        var approvers = staleFacilities.Count == 0
            ? 0
            : await _context.FacilityApprover
                .AsNoTracking()
                .Where(x => x.IsActive && !x.IsBackup && x.AppUser.IsActive && staleFacilities.Contains(x.FacilityId))
                .Select(x => x.AppUserId)
                .Distinct()
                .CountAsync();

        return new ReportRevenueAtRiskModel
        {
            Stages =
            [
                new ReportRiskStageModel { Stage = ReportRiskStageConstants.DraftPastWeekEnd, Count = drafts.Count, Amount = Sum(drafts) },
                new ReportRiskStageModel { Stage = ReportRiskStageConstants.SubmittedOverTwoDays, Count = stale.Count, Amount = Sum(stale) },
                new ReportRiskStageModel { Stage = ReportRiskStageConstants.Rejected, Count = rejected.Count, Amount = Sum(rejected) },
                new ReportRiskStageModel
                {
                    Stage = ReportRiskStageConstants.ApprovedNotInvoiced,
                    Count = approvedLines.Select(x => x.TimesheetId).Distinct().Count(),
                    Amount = approvedLines.Sum(x => x.BillAmount),
                },
                new ReportRiskStageModel
                {
                    Stage = ReportRiskStageConstants.Overdue,
                    Count = overdue.Count,
                    Amount = overdue.Sum(x => x.Receivable.Total - x.PaidAmount),
                },
            ],
            WaitingOnApproversAmount = Sum(stale),
            WaitingOnApproversCount = approvers,
        };
    }
}
