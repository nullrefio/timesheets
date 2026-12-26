using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Services;

public interface IPlacementImportService
{
    /// <summary>Creates a draft assignment for a new placement, or brings an imported one up to date. Idempotent on (source, reference).</summary>
    [CommandMethod]
    Task<PlacementImportResultModel> Import(SavePlacementModel model);
}

/// <summary>Not a CQRS service: only the pollers call this, so no controller can reach it and it has no generated request.</summary>
public interface IPlacementChangeApplier
{
    /// <summary>
    /// Applies a change the sender reported for a placement already imported (an extension, an early end, a cancellation). No clinician or
    /// facility is needed because the assignment already has them. 
    /// </summary>
    Task<PlacementImportResultModel> ApplyChange(string source, string reference, LocalDate startDate, LocalDate endDate, bool cancelled);
}

/// <summary>
/// Turns a placement made on another platform into a draft assignment (PLAN.md D4, step 17). System-to-system: the caller is the
/// integration key checked at the API edge, or an internal poller, so there is no signed-in user and no permission check here.
/// </summary>
/// <remarks>
/// Never creates clinicians or facilities (a clinician is an account staff vouch for; a facility carries the billing contact and time zone).
/// A placement whose clinician or facility is not set up yet is skipped with a code, and the sender can send it again later.
/// Never touches pay: a draft has no rate card, so nothing can be approved until staff finish it and set it Active.
/// </remarks>
[ScopedLifetime]
public class PlacementImportService : ServiceBase, IPlacementImportService, IPlacementChangeApplier
{
    public const string ImportedNote = "Imported from {0}. Add a rate card, set the overtime rule, then make it Active.";

    public PlacementImportService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PlacementImportResultModel> Import(SavePlacementModel model)
    {
        model.Validate();

        var existing = await Find(model.Source, model.Reference);
        if (existing is not null)
            return await Apply(existing, model.StartDate, model.EndDate, model.Cancelled);

        if (model.Cancelled)
            return Skipped("cancelled_before_import", "The placement was cancelled before it was ever imported.");

        var email = model.ClinicianEmail.ToLowerInvariant();
        var clinician = await _context.Clinician
            .AsNoTracking()
            .Where(x => x.Email != null && x.Email.ToLower() == email)
            .Select(x => new { x.Id })
            .FirstOrDefaultAsync();
        if (clinician is null)
            return Skipped("clinician_unknown", "No clinician with that email is set up here yet.");

        var facility = await _context.Facility
            .AsNoTracking()
            .Where(x => x.ExternalSource == model.Source && x.ExternalReference == model.FacilityReference)
            .Select(x => new { x.Id, x.DefaultBreakMinutes, x.State })
            .FirstOrDefaultAsync();
        if (facility is null)
            return Skipped("facility_unknown", "No facility carries that external reference yet.");

        var (defaultRule, defaultReason) = await Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Utilities.StateOvertimeDefaults.Resolve(_context, facility.State);
        var entity = new DbEntity.Assignment
        {
            ClinicianId = clinician.Id,
            FacilityId = facility.Id,
            StartDate = model.StartDate.ToDateOnly(),
            EndDate = model.EndDate.ToDateOnly(),
            OvertimeRule = defaultRule,
            Status = AssignmentStatusConstants.Draft,
            Title = model.Title,
            ExternalSource = model.Source,
            ExternalReference = model.Reference,
            Notes = string.Format(ImportedNote, model.Source),
        };

        _context.Assignment.Add(entity);
        _context.AssignmentRuleChange.Add(new DbEntity.AssignmentRuleChange
        {
            AssignmentId = entity.Id,
            FromRule = OvertimeRuleConstants.Unknown,
            ToRule = defaultRule,
            Reason = $"Imported from {model.Source}. {defaultReason}"[..Math.Min(500, $"Imported from {model.Source}. {defaultReason}".Length)],
            ChangedByName = model.Source,
            ChangedTimestamp = _dateService.CurrentDate,
        });

        // TODO(next-phase): HireHub's change feed has no shift text, so only the integration endpoint seeds a pattern today.
        var shift = ShiftTextParser.Parse(model.ShiftText);
        if (shift is not null)
        {
            _context.ShiftTemplate.Add(new DbEntity.ShiftTemplate
            {
                AssignmentId = entity.Id,
                Name = shift.Name,
                StartMinute = shift.StartMinute,
                DurationMinutes = shift.DurationMinutes,
                UnpaidBreakMinutes = Math.Min(facility.DefaultBreakMinutes, shift.DurationMinutes - 1),
                ShiftType = ShiftTypeConstants.Regular,
            });
        }

        await _context.SaveChangesAsync();
        _logger.LogInformation("Imported placement {Source}/{Reference} as draft assignment {AssignmentId}", model.Source, model.Reference, entity.Id);

        return Result(PlacementImportOutcomeConstants.Created, entity.Id);
    }

    public async Task<PlacementImportResultModel> ApplyChange(string source, string reference, LocalDate startDate, LocalDate endDate, bool cancelled)
    {
        var existing = await Find(source, reference);
        return existing is null
            ? Skipped("not_imported", "This placement has not been imported; the sending platform has to report it with the clinician and facility first.")
            : await Apply(existing, startDate, endDate, cancelled);
    }

    private Task<DbEntity.Assignment?> Find(string source, string reference)
        => _context.Assignment.FirstOrDefaultAsync(x => x.ExternalSource == source && x.ExternalReference == reference);

    private async Task<PlacementImportResultModel> Apply(DbEntity.Assignment assignment, LocalDate start, LocalDate end, bool cancelled)
    {
        if (assignment.Status is AssignmentStatusConstants.Completed or AssignmentStatusConstants.Cancelled)
        {
            // A closed assignment is a finished fact here. Cancelling an already cancelled one is simply done.
            return cancelled && assignment.Status == AssignmentStatusConstants.Cancelled
                ? Result(PlacementImportOutcomeConstants.Unchanged, assignment.Id)
                : Skipped("assignment_closed", "The assignment is already completed or cancelled here.", assignment.Id);
        }

        var hasTimesheets = await _context.Timesheet.AnyAsync(x => x.AssignmentId == assignment.Id);

        if (cancelled)
        {
            if (hasTimesheets)
                return Skipped("has_timesheets", "The assignment has timesheets, so it cannot be cancelled by import. Staff decide.", assignment.Id);

            assignment.Status = AssignmentStatusConstants.Cancelled;
            await _context.SaveChangesAsync();
            return Result(PlacementImportOutcomeConstants.Updated, assignment.Id);
        }

        var newStart = start.ToDateOnly();
        var newEnd = end.ToDateOnly();
        if (assignment.StartDate == newStart && assignment.EndDate == newEnd)
            return Result(PlacementImportOutcomeConstants.Unchanged, assignment.Id);

        // Moving the dates must not strand a week that already has a timesheet.
        var stranded = await _context.Timesheet.AnyAsync(x =>
            x.AssignmentId == assignment.Id && (x.WeekStart > newEnd || x.WeekStart.AddDays(6) < newStart));
        if (stranded)
            return Skipped("timesheets_outside_dates", "A timesheet already exists outside the new dates. Staff decide.", assignment.Id);

        assignment.StartDate = newStart;
        assignment.EndDate = newEnd;
        await _context.SaveChangesAsync();
        return Result(PlacementImportOutcomeConstants.Updated, assignment.Id);
    }

    private static PlacementImportResultModel Result(PlacementImportOutcomeConstants outcome, Guid assignmentId)
        => new() { Outcome = outcome, AssignmentId = assignmentId };

    private static PlacementImportResultModel Skipped(string code, string message, Guid? assignmentId = null)
        => new() { Outcome = PlacementImportOutcomeConstants.Skipped, Code = code, Message = message, AssignmentId = assignmentId };
}
