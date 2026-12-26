using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;

public static class Extensions
{
    public static CredentialModel ToModel(this DbEntity.ClinicianCredential x, DateOnly today) => new()
    {
        CredentialId = x.Id,
        ClinicianId = x.ClinicianId,
        ClinicianName = x.Clinician.FirstName + " " + x.Clinician.LastName,
        CredentialTypeId = x.CredentialTypeId,
        TypeName = x.CredentialType.Name,
        RequiresState = x.CredentialType.RequiresState,
        State = x.State,
        Number = x.Number,
        IssuedDate = x.IssuedDate is { } i ? LocalDate.FromDateOnly(i) : null,
        ExpiresDate = x.ExpiresDate is { } e ? LocalDate.FromDateOnly(e) : null,
        DaysToExpiry = x.ExpiresDate is { } d ? d.DayNumber - today.DayNumber : null,
        HasDocument = x.SizeBytes != null,
        FileName = x.FileName,
        VerifiedByName = x.VerifiedByName,
        VerifiedUtc = x.VerifiedTimestamp is { } v ? v.ToLocalDateTime() : null,
    };

    public static CredentialTypeModel ToModel(this DbEntity.CredentialType x) => new()
    {
        CredentialTypeId = x.Id,
        Name = x.Name,
        RequiresState = x.RequiresState,
        IsActive = x.IsActive,
    };
}
