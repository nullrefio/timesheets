using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Utilities;

public static class Extensions
{
    public static AssignmentModel ToModel(this DbEntity.Assignment item) => new()
    {
        AssignmentId = item.Id,
        ClinicianId = item.ClinicianId,
        ClinicianName = item.Clinician.FirstName + " " + item.Clinician.LastName,
        FacilityId = item.FacilityId,
        FacilityName = item.Facility.Name,
        StartDate = LocalDate.FromDateOnly(item.StartDate),
        EndDate = LocalDate.FromDateOnly(item.EndDate),
        OvertimeRule = item.OvertimeRule,
        PeriodAnchorDate = item.PeriodAnchorDate is { } anchor ? LocalDate.FromDateOnly(anchor) : null,
        Status = item.Status,
        Title = item.Title,
        ExternalSource = item.ExternalSource,
        ExternalReference = item.ExternalReference,
        Notes = item.Notes,
        AccountManagerUserId = item.AccountManagerUserId,
        AccountManagerName = item.AccountManager?.DisplayName,
    };

    public static void Apply(this DbEntity.Assignment item, SaveAssignmentModel model)
    {
        item.ClinicianId = model.ClinicianId;
        item.FacilityId = model.FacilityId;
        item.StartDate = model.StartDate.ToDateOnly();
        item.EndDate = model.EndDate.ToDateOnly();
        item.OvertimeRule = model.OvertimeRule;
        item.PeriodAnchorDate = Nullref.Timesheets.Infrastructure.PayEngine.OvertimeRules.NeedsPeriodAnchor(model.OvertimeRule) ? model.PeriodAnchorDate?.ToDateOnly() : null;
        item.Status = model.Status;
        item.Title = model.Title;
        item.ExternalSource = model.ExternalSource;
        item.ExternalReference = model.ExternalReference;
        item.Notes = model.Notes;
        item.AccountManagerUserId = model.AccountManagerUserId;
    }
}
