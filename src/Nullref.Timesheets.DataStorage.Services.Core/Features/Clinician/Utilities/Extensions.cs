using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Utilities;

public static class Extensions
{
    public static ClinicianModel ToModel(this DbEntity.Clinician item) => new()
    {
        ClinicianId = item.Id,
        AppUserId = item.AppUserId,
        FirstName = item.FirstName,
        LastName = item.LastName,
        Email = item.Email,
        Phone = item.Phone,
        Npi = item.Npi,
        PayrollFileNumber = item.PayrollFileNumber,
        WorkerType = item.WorkerType,
        IsActive = item.IsActive,
    };
}
