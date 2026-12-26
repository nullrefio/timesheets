using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Services;

public interface IFacilityPortalService
{
    [QueryMethod]
    Task<FacilityPortalModel> Get(FacilityPortalQueryModel query);

    [QueryMethod]
    Task<PaginatedResponseModel<PortalWeekSpendModel>> ListWeeks(FacilityPortalListQueryModel query);

    [QueryMethod]
    Task<PaginatedResponseModel<PortalUnitSpendModel>> ListUnits(FacilityPortalListQueryModel query);

    [QueryMethod]
    Task<PaginatedResponseModel<PortalInvoiceModel>> ListOpenInvoices(FacilityPortalListQueryModel query);

    [QueryMethod]
    Task<PaginatedResponseModel<PortalInvoiceModel>> ListPaidInvoices(FacilityPortalListQueryModel query);

    [QueryMethod]
    Task<PaginatedResponseModel<PortalClinicianModel>> ListClinicians(FacilityPortalListQueryModel query);
}

/// <summary>
/// The facility's own home page: what it was billed by week and unit, its open and paid invoices, the clinicians on assignment with their credential
/// standing, and the timesheets waiting for its approvers. Needs <c>FacilityPortalView</c> (the Approver role, and Admin).
/// </summary>
/// <remarks>
/// An approver sees the facilities they approve for today (their own links and anything delegated to them); an administrator sees every facility.
/// Bill amounts only: no pay rate or pay amount is read, and a credential shows as a standing, never a document or number.
/// <see cref="Get"/> holds the totals; every grid is its own paged read. The weeks, units and clinicians are worked out in memory (a share of a
/// timesheet's bill, a credential standing), so those pages are cut from the computed list.
/// </remarks>
[ScopedLifetime]
public class FacilityPortalService : ServiceBase, IFacilityPortalService
{
    public const int WeeksShown = 12;
    public const int ExpiringDays = 30;
    private const string NoUnit = "No unit";

    public FacilityPortalService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    /// <summary>The caller's facilities, the ones the figures are for, and today.</summary>
    private sealed record Scope(List<DbEntity.Facility> Facilities, List<DbEntity.Facility> Selected, DateOnly Today)
    {
        public List<Guid> SelectedIds => Selected.Select(x => x.Id).ToList();
    }

    private sealed record SheetSpend(Guid Id, decimal Billed, LocalDate Week);

    public async Task<FacilityPortalModel> Get(FacilityPortalQueryModel query)
    {
        var scope = await LoadScope(query.FacilityId);
        var ids = scope.SelectedIds;

        var model = new FacilityPortalModel
        {
            Facilities = scope.Facilities.Select(x => new PortalFacilityModel { FacilityId = x.Id, Name = x.Name }).ToList(),
            FacilityId = query.FacilityId,
            TotalSpend = (await LoadSheets(ids, scope.Today)).Sum(x => x.Billed),
        };

        var open = OpenInvoices(await LoadInvoiceRows(ids), scope.Today);
        model.OpenInvoiceCount = open.Count;
        model.OpenBalance = open.Sum(x => x.Balance);
        await FillApprovals(model, ids, scope.Today);
        return model;
    }

    public async Task<PaginatedResponseModel<PortalWeekSpendModel>> ListWeeks(FacilityPortalListQueryModel query)
    {
        query.Validate();
        var scope = await LoadScope(query.FacilityId);
        var currentMonday = MondayOf(LocalDate.FromDateOnly(scope.Today));
        var firstMonday = currentMonday.PlusWeeks(-(WeeksShown - 1));

        var perWeek = (await LoadSheets(scope.SelectedIds, scope.Today))
            .GroupBy(x => x.Week)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Billed));
        var weeks = Enumerable.Range(0, WeeksShown)
            .Select(i => firstMonday.PlusWeeks(i))
            .Select(w => new PortalWeekSpendModel { WeekStart = w, Amount = perWeek.GetValueOrDefault(w) })
            .ToList();
        return Page(weeks, query);
    }

    public async Task<PaginatedResponseModel<PortalUnitSpendModel>> ListUnits(FacilityPortalListQueryModel query)
    {
        query.Validate();
        var scope = await LoadScope(query.FacilityId);
        var sheets = await LoadSheets(scope.SelectedIds, scope.Today);

        var ids = sheets.Select(x => x.Id).ToList();
        var entries = (await _context.ShiftEntry.AsNoTracking().Where(x => ids.Contains(x.TimesheetId)).ToListAsync())
            .GroupBy(x => x.TimesheetId)
            .ToDictionary(g => g.Key, g => g.Effective()
                .Select(e => (Unit: string.IsNullOrWhiteSpace(e.Unit) ? NoUnit : e.Unit.Trim(), Minutes: FacilityCalendar.PaidMinutes(e.StartTimestamp, e.EndTimestamp, e.UnpaidBreakMinutes)))
                .ToList());

        var byUnit = new Dictionary<string, (int Minutes, decimal Amount)>(StringComparer.OrdinalIgnoreCase);
        foreach (var sheet in sheets)
        {
            var shifts = entries.GetValueOrDefault(sheet.Id) ?? [];
            var total = shifts.Sum(x => x.Minutes);
            if (total <= 0)
            {
                byUnit[NoUnit] = (byUnit.GetValueOrDefault(NoUnit).Minutes, byUnit.GetValueOrDefault(NoUnit).Amount + sheet.Billed);
                continue;
            }

            foreach (var g in shifts.GroupBy(x => x.Unit, StringComparer.OrdinalIgnoreCase))
            {
                var minutes = g.Sum(x => x.Minutes);
                var current = byUnit.GetValueOrDefault(g.Key);
                byUnit[g.Key] = (current.Minutes + minutes, current.Amount + Math.Round(sheet.Billed * minutes / total, 2));
            }
        }

        var units = byUnit
            .Select(x => new PortalUnitSpendModel { Unit = x.Key, Minutes = x.Value.Minutes, Amount = x.Value.Amount })
            .OrderByDescending(x => x.Amount).ThenBy(x => x.Unit)
            .ToList();
        return Page(units, query);
    }

    public async Task<PaginatedResponseModel<PortalInvoiceModel>> ListOpenInvoices(FacilityPortalListQueryModel query)
    {
        query.Validate();
        var scope = await LoadScope(query.FacilityId);
        return Page(OpenInvoices(await LoadInvoiceRows(scope.SelectedIds), scope.Today), query);
    }

    public async Task<PaginatedResponseModel<PortalInvoiceModel>> ListPaidInvoices(FacilityPortalListQueryModel query)
    {
        query.Validate();
        var scope = await LoadScope(query.FacilityId);
        return Page(PaidInvoices(await LoadInvoiceRows(scope.SelectedIds), scope.Today), query);
    }

    public async Task<PaginatedResponseModel<PortalClinicianModel>> ListClinicians(FacilityPortalListQueryModel query)
    {
        query.Validate();
        var scope = await LoadScope(query.FacilityId);
        return Page(await BuildClinicians(scope.Selected, scope.Today), query);
    }

    private async Task<Scope> LoadScope(Guid? facilityId)
    {
        var caller = await RequirePermission(PermissionConstants.FacilityPortalView);
        var facilitiesQuery = _context.Facility.AsNoTracking().Where(x => x.IsActive);
        if (caller.Role == UserRoleConstants.Approver)
        {
            var ids = await GetCallerFacilityIds();
            facilitiesQuery = facilitiesQuery.Where(x => ids.Contains(x.Id));
        }

        var facilities = await facilitiesQuery.OrderBy(x => x.Name).ToListAsync();
        if (facilityId is { } wanted && facilities.All(x => x.Id != wanted))
            throw new EntityNotFoundException(nameof(_context.Facility));

        var selected = (facilityId is { } one ? facilities.Where(x => x.Id == one) : facilities).ToList();
        return new Scope(facilities, selected, DateOnly.FromDateTime(_dateService.Today));
    }

    /// <summary>One page cut from a list that was worked out in memory.</summary>
    private static PaginatedResponseModel<T> Page<T>(List<T> all, PagingCriteriaModel query)
        where T : class, IModel
        => new()
        {
            Items = all.Skip((query.PageNumber - 1) * query.PageSize).Take(query.PageSize).ToList(),
            TotalItems = all.Count,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
            Search = query.Search,
            Order = query.Order,
            SortableFields = [],
        };

    private static LocalDate MondayOf(LocalDate date) => date.PlusDays(-((int)date.DayOfWeek - 1));

    /// <summary>The approved and invoiced timesheets of the last <see cref="WeeksShown"/> weeks, with what each billed and the week it counts in.</summary>
    private async Task<List<SheetSpend>> LoadSheets(List<Guid> facilityIds, DateOnly today)
    {
        var currentMonday = MondayOf(LocalDate.FromDateOnly(today));
        var firstMonday = currentMonday.PlusWeeks(-(WeeksShown - 1));
        var from = firstMonday.PlusDays(-3).ToDateOnly();

        return (await _context.Timesheet.AsNoTracking()
                .Where(x => facilityIds.Contains(x.Assignment.FacilityId) && x.WeekStart >= from
                    && (x.Status == TimesheetStatusConstants.Approved || x.Status == TimesheetStatusConstants.Invoiced))
                .Select(x => new { x.Id, x.WeekStart, Billed = x.CalculatedLineList.Sum(l => l.BillAmount) })
                .ToListAsync())
            .Select(x => new SheetSpend(x.Id, x.Billed, MondayOf(LocalDate.FromDateOnly(x.WeekStart).PlusDays(3))))
            .Where(x => x.Week >= firstMonday && x.Week <= currentMonday)
            .ToList();
    }

    private async Task<List<InvoiceRow>> LoadInvoiceRows(List<Guid> facilityIds)
        => await _context.Invoice.AsNoTracking()
            .Where(x => facilityIds.Contains(x.FacilityId) && (x.Status == InvoiceStatusConstants.Issued || x.Status == InvoiceStatusConstants.Paid))
            .Select(x => new InvoiceRow(
                x.Id, x.InvoiceNumber, x.Facility.Name, x.Status, x.PeriodStart, x.PeriodEnd, x.DueDate, x.PaidAmount, x.PaidTimestamp,
                x.InvoiceLineList.Sum(l => l.Amount)))
            .ToListAsync();

    private static PortalInvoiceModel MapInvoice(InvoiceRow x, decimal balance, DateOnly today) => new()
    {
        InvoiceId = x.Id,
        InvoiceNumber = x.InvoiceNumber,
        FacilityName = x.FacilityName,
        Status = x.Status,
        PeriodStart = LocalDate.FromDateOnly(x.PeriodStart),
        PeriodEnd = LocalDate.FromDateOnly(x.PeriodEnd),
        DueDate = x.DueDate is { } due ? LocalDate.FromDateOnly(due) : null,
        Total = x.Total,
        Balance = balance,
        IsOverdue = balance > 0 && x.DueDate is { } d && d < today,
    };

    /// <summary>Issued invoices with something still owed, oldest due date first.</summary>
    private static List<PortalInvoiceModel> OpenInvoices(List<InvoiceRow> rows, DateOnly today)
        => rows.Where(x => x.Status == InvoiceStatusConstants.Issued && x.Total > x.PaidAmount)
            .OrderBy(x => x.DueDate ?? DateOnly.MaxValue).ThenBy(x => x.InvoiceNumber)
            .Select(x => MapInvoice(x, x.Total - x.PaidAmount, today)).ToList();

    /// <summary>Paid invoices, the most recently paid first.</summary>
    private static List<PortalInvoiceModel> PaidInvoices(List<InvoiceRow> rows, DateOnly today)
        => rows.Where(x => x.Status == InvoiceStatusConstants.Paid || (x.Status == InvoiceStatusConstants.Issued && x.Total <= x.PaidAmount))
            .OrderByDescending(x => x.PaidTimestamp)
            .Select(x => MapInvoice(x, 0m, today)).ToList();

    private sealed record InvoiceRow(
        Guid Id, string? InvoiceNumber, string FacilityName, InvoiceStatusConstants Status, DateOnly PeriodStart, DateOnly PeriodEnd,
        DateOnly? DueDate, decimal PaidAmount, DateTime? PaidTimestamp, decimal Total);

    private async Task<List<PortalClinicianModel>> BuildClinicians(List<DbEntity.Facility> scope, DateOnly today)
    {
        var result = new List<PortalClinicianModel>();
        var facilityIds = scope.Select(x => x.Id).ToList();
        var assignments = await _context.Assignment.AsNoTracking()
            .Where(x => facilityIds.Contains(x.FacilityId) && x.Status == AssignmentStatusConstants.Active
                && x.StartDate <= today && x.EndDate >= today && x.Clinician.IsActive)
            .Select(x => new { x.Id, x.FacilityId, x.ClinicianId, x.Title, x.EndDate, x.Clinician.FirstName, x.Clinician.LastName })
            .ToListAsync();
        if (assignments.Count == 0)
            return result;

        var assignmentIds = assignments.Select(x => x.Id).ToList();
        var clinicianIds = assignments.Select(x => x.ClinicianId).Distinct().ToList();
        var requirements = await _context.CredentialRequirement.AsNoTracking()
            .Where(x => x.CredentialType.IsActive && ((x.FacilityId != null && facilityIds.Contains(x.FacilityId.Value)) || (x.AssignmentId != null && assignmentIds.Contains(x.AssignmentId.Value))))
            .Select(x => new { x.FacilityId, x.AssignmentId, Need = new CredentialNeed(x.CredentialTypeId, x.CredentialType.Name, x.CredentialType.RequiresState) })
            .ToListAsync();
        var held = (await _context.ClinicianCredential.AsNoTracking()
                .Where(x => clinicianIds.Contains(x.ClinicianId))
                .Select(x => new { x.ClinicianId, Held = new CredentialHeld(x.CredentialTypeId, x.State, x.IssuedDate, x.ExpiresDate) })
                .ToListAsync())
            .GroupBy(x => x.ClinicianId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Held).ToList());
        var facilities = scope.ToDictionary(x => x.Id);

        foreach (var a in assignments.OrderBy(x => x.LastName).ThenBy(x => x.FirstName))
        {
            var facility = facilities[a.FacilityId];
            var needs = requirements.Where(r => r.FacilityId == a.FacilityId || r.AssignmentId == a.Id).Select(r => r.Need).DistinctBy(n => n.TypeId).OrderBy(n => n.Name);
            var status = FacilityCredentialStatusConstants.Valid;
            string? detail = null;

            foreach (var need in needs)
            {
                var candidates = held.GetValueOrDefault(a.ClinicianId)?
                    .Where(h => h.TypeId == need.TypeId && (!need.RequiresState || string.Equals(h.State, facility.State, StringComparison.OrdinalIgnoreCase)))
                    .ToList() ?? [];
                var covering = candidates.Where(h => CredentialRules.Covers(h, today)).ToList();

                if (covering.Count == 0)
                {
                    status = FacilityCredentialStatusConstants.Attention;
                    detail = candidates.Count == 0 ? $"{need.Name} is not on file" : $"{need.Name} has expired";
                    break;
                }

                if (covering.Any(h => h.Expires is null))
                    continue;

                var expires = covering.Max(h => h.Expires)!.Value;
                if (expires.DayNumber - today.DayNumber <= ExpiringDays && status == FacilityCredentialStatusConstants.Valid)
                {
                    status = FacilityCredentialStatusConstants.Expiring;
                    detail = $"{need.Name} expires {expires.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture)}";
                }
            }

            result.Add(new PortalClinicianModel
            {
                ClinicianName = $"{a.FirstName} {a.LastName}",
                FacilityName = facility.Name,
                Title = string.IsNullOrWhiteSpace(a.Title) ? null : a.Title,
                AssignmentEnd = LocalDate.FromDateOnly(a.EndDate),
                CredentialStatus = status,
                CredentialDetail = detail,
            });
        }

        return result;
    }

    private async Task FillApprovals(FacilityPortalModel model, List<Guid> facilityIds, DateOnly today)
    {
        var waiting = await _context.Timesheet.AsNoTracking()
            .Where(x => x.Status == TimesheetStatusConstants.Submitted && facilityIds.Contains(x.Assignment.FacilityId))
            .Select(x => x.SubmittedTimestamp)
            .ToListAsync();
        model.AwaitingApproval = waiting.Count;
        model.OldestWaitingDays = waiting.Where(x => x != null).Select(x => today.DayNumber - DateOnly.FromDateTime(x!.Value).DayNumber).DefaultIfEmpty(-1).Max() is var days && days >= 0 ? days : null;
    }
}
