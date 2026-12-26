using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Earnings.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Earnings.Services;

public interface IEarningsService
{
    [QueryMethod]
    Task<EarningsModel> Get();
}

/// <summary>
/// The signed-in clinician's own earnings, gross: this week's projected pay, the last payroll batch they were in, the year so far by kind of pay,
/// the next pay date from the agency's pay schedule, and a row per week.
/// </summary>
/// <remarks>
/// Approved and invoiced weeks show the stored pay lines. A week that is still a draft, submitted or sent back shows what the pay engine gives for it
/// as it stands (overtime included), marked as a projection and never stored. A week the engine cannot work out yet shows no amount rather than a zero.
/// Pay figures only: a bill rate or bill amount is never read. Taxes and withholding belong to the payroll provider; every figure is gross.
/// </remarks>
[ScopedLifetime]
public class EarningsService : ServiceBase, IEarningsService
{
    public const int WeeksShown = 26;

    private static readonly RateTypeConstants[] s_stipends = [RateTypeConstants.MealsStipend, RateTypeConstants.HousingStipend, RateTypeConstants.PerDiem];

    private readonly IPayCalculationService _calculator;

    public EarningsService(IServiceConfiguration serviceConfiguration, IPayCalculationService calculator)
        : base(serviceConfiguration)
    {
        _calculator = calculator.ThrowIfArgumentNull();
    }

    public async Task<EarningsModel> Get()
    {
        await RequirePermission(PermissionConstants.PayRateView);
        var clinicianId = await GetCallerClinicianId() ?? throw new ForbiddenException();

        var today = DateOnly.FromDateTime(_dateService.Today);
        var yearStart = new DateOnly(today.Year, 1, 1);
        var windowStart = today.AddDays(-7 * WeeksShown);
        var from = windowStart < yearStart ? windowStart : yearStart;

        var sheets = await _context.Timesheet.AsNoTracking()
            .Where(x => x.Assignment.ClinicianId == clinicianId && x.WeekStart >= from)
            .OrderByDescending(x => x.WeekStart)
            .Select(x => new
            {
                x.Id,
                x.WeekStart,
                x.Status,
                Facility = x.Assignment.Facility.Name,
                Lines = x.CalculatedLineList.Select(l => new { l.RateType, l.Minutes, l.PayAmount }).ToList(),
            })
            .ToListAsync();

        var model = new EarningsModel { Year = today.Year };
        var weeks = new List<EarningsWeekModel>();
        var byRate = new Dictionary<RateTypeConstants, (int Minutes, decimal Amount)>();

        foreach (var sheet in sheets)
        {
            var approved = sheet.Status is TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced;
            int? minutes = null;
            decimal? gross = null;

            if (approved)
            {
                minutes = sheet.Lines.Where(l => !s_stipends.Contains(l.RateType)).Sum(l => l.Minutes);
                gross = sheet.Lines.Sum(l => l.PayAmount);

                if (sheet.WeekStart >= yearStart)
                    foreach (var line in sheet.Lines)
                    {
                        var (m, a) = byRate.GetValueOrDefault(line.RateType);
                        byRate[line.RateType] = (m + line.Minutes, a + line.PayAmount);
                    }
            }
            else if (sheet.WeekStart >= windowStart)
            {
                var projected = await _calculator.Project(sheet.Id);
                if (projected is not null)
                {
                    minutes = projected.Lines.Where(l => !s_stipends.Contains(l.RateType)).Sum(l => l.Minutes);
                    gross = projected.Lines.Sum(l => l.PayAmount);
                }
            }

            if (sheet.WeekStart < windowStart)
                continue;

            weeks.Add(new EarningsWeekModel
            {
                TimesheetId = sheet.Id,
                WeekStart = LocalDate.FromDateOnly(sheet.WeekStart),
                FacilityName = sheet.Facility,
                Status = sheet.Status,
                Minutes = minutes ?? 0,
                Gross = gross,
                IsProjection = !approved,
            });
        }

        model.Weeks = weeks;
        model.ThisWeek = ThisWeek(weeks, today);
        model.YearToDate = byRate
            .Where(x => x.Value.Amount != 0 || x.Value.Minutes != 0)
            .OrderBy(x => s_stipends.Contains(x.Key)).ThenBy(x => (int)x.Key)
            .Select(x => new EarningsRateModel { RateType = x.Key, IsStipend = s_stipends.Contains(x.Key), Minutes = x.Value.Minutes, Amount = x.Value.Amount })
            .ToList();
        model.YearToDateGross = model.YearToDate.Sum(x => x.Amount);
        model.LastPay = await LastPay(clinicianId);

        var schedule = await _context.PayrollExportSetting.AsNoTracking().OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
        model.PayFrequency = schedule?.PayFrequency ?? PayFrequencyConstants.Unknown;
        model.NextPayDate = PaySchedule.Next(model.PayFrequency, schedule?.PayAnchorDate, today) is { } next ? LocalDate.FromDateOnly(next) : null;
        return model;
    }

    /// <summary>The weeks that contain today, added together (an agency week can start on any weekday, so a clinician may have two overlapping sheets).</summary>
    private static EarningsWeekModel? ThisWeek(List<EarningsWeekModel> weeks, DateOnly today)
    {
        var current = weeks.Where(x => x.WeekStart.ToDateOnly() <= today && today <= x.WeekStart.ToDateOnly().AddDays(6)).ToList();
        if (current.Count == 0)
            return null;

        var first = current.OrderBy(x => x.WeekStart).First();
        return new EarningsWeekModel
        {
            TimesheetId = first.TimesheetId,
            WeekStart = first.WeekStart,
            FacilityName = string.Join(", ", current.Select(x => x.FacilityName).Distinct()),
            Status = first.Status,
            Minutes = current.Sum(x => x.Minutes),
            Gross = current.All(x => x.Gross is null) ? null : current.Sum(x => x.Gross ?? 0m),
            IsProjection = current.Any(x => x.IsProjection),
        };
    }

    private async Task<EarningsLastPayModel?> LastPay(Guid clinicianId)
    {
        var rows = await _context.PayrollBatchLine.AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId && x.PayrollBatch.Status == PayrollBatchStatusConstants.Exported)
            .Select(x => new
            {
                x.PayrollBatchId,
                x.PayrollBatch.PeriodStart,
                x.PayrollBatch.PeriodEnd,
                x.PayrollBatch.PayDate,
                x.PayrollBatch.ExportedTimestamp,
                x.Kind,
                x.Amount,
            })
            .ToListAsync();

        var latest = rows
            .GroupBy(x => x.PayrollBatchId)
            .Select(g => new
            {
                First = g.First(),
                Paid = g.First().PayDate ?? (g.First().ExportedTimestamp is { } at ? DateOnly.FromDateTime(at) : g.First().PeriodEnd),
                Gross = g.Where(x => x.Kind != PayrollLineKindConstants.Expense).Sum(x => x.Amount),
                Reimbursements = g.Where(x => x.Kind == PayrollLineKindConstants.Expense).Sum(x => x.Amount),
            })
            .OrderByDescending(x => x.Paid)
            .FirstOrDefault();
        if (latest is null)
            return null;

        return new EarningsLastPayModel
        {
            PayDate = LocalDate.FromDateOnly(latest.Paid),
            PeriodStart = LocalDate.FromDateOnly(latest.First.PeriodStart),
            PeriodEnd = LocalDate.FromDateOnly(latest.First.PeriodEnd),
            Gross = latest.Gross,
            Reimbursements = latest.Reimbursements,
        };
    }
}
