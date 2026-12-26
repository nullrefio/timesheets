using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Utilities;

public static class Extensions
{
    public static MileageRateModel ToModel(this DbEntity.MileageRate item, string? facilityName, string? label) => new()
    {
        MileageRateId = item.Id,
        Scope = item.Scope,
        FacilityId = item.FacilityId,
        FacilityName = facilityName,
        AssignmentId = item.AssignmentId,
        AssignmentLabel = label,
        EffectiveFrom = LocalDate.FromDateOnly(item.EffectiveFrom),
        CentsPerMile = item.CentsPerMile,
    };
}
