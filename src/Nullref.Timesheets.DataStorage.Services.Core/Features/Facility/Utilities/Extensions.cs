using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;

public static class Extensions
{
    public static FacilityModel ToModel(this DbEntity.Facility item) => new()
    {
        FacilityId = item.Id,
        Name = item.Name,
        TimeZoneId = item.TimeZoneId,
        WeekStartDay = item.WeekStartDay,
        AddressLine1 = item.AddressLine1,
        City = item.City,
        State = item.State,
        PostalCode = item.PostalCode,
        Latitude = item.Latitude,
        Longitude = item.Longitude,
        GeofenceMeters = item.GeofenceMeters,
        BillingContactName = item.BillingContactName,
        BillingContactEmail = item.BillingContactEmail,
        PaymentTermsDays = item.PaymentTermsDays,
        DefaultBreakMinutes = item.DefaultBreakMinutes,
        ApproverAttestation = item.ApproverAttestation,
        CredentialGate = item.CredentialGate,
        SmsReplyApproval = item.SmsReplyApproval,
        ExternalSource = item.ExternalSource,
        ExternalReference = item.ExternalReference,
        IsActive = item.IsActive,
    };

    public static void Apply(this DbEntity.Facility item, SaveFacilityModel model)
    {
        item.Name = model.Name;
        item.TimeZoneId = model.TimeZoneId;
        item.WeekStartDay = model.WeekStartDay;
        item.AddressLine1 = model.AddressLine1;
        item.City = model.City;
        item.State = model.State;
        item.PostalCode = model.PostalCode;
        item.Latitude = model.Latitude;
        item.Longitude = model.Longitude;
        item.GeofenceMeters = model.GeofenceMeters;
        item.BillingContactName = model.BillingContactName;
        item.BillingContactEmail = model.BillingContactEmail;
        item.PaymentTermsDays = model.PaymentTermsDays;
        item.DefaultBreakMinutes = model.DefaultBreakMinutes;
        item.ApproverAttestation = model.ApproverAttestation;
        item.CredentialGate = model.CredentialGate ?? item.CredentialGate;
        item.SmsReplyApproval = model.SmsReplyApproval ?? item.SmsReplyApproval;
        item.ExternalSource = model.ExternalSource;
        item.ExternalReference = model.ExternalReference;
        item.IsActive = model.IsActive;
    }

    public static HolidayModel ToModel(this DbEntity.Holiday item) => new()
    {
        HolidayId = item.Id,
        Date = LocalDate.FromDateOnly(item.Date),
        Name = item.Name,
    };
}
