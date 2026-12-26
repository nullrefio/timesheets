using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>Create or update a facility.</summary>
public class SaveFacilityModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.TimeZoneId)]
    [AutoTrim]
    public string TimeZoneId { get; set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(DayOfWeekConstants))]
    public DayOfWeekConstants WeekStartDay { get; set; } = DayOfWeekConstants.Monday;

    [MaxLength(DbEntity.Facility.MaxLengthValues.AddressLine1)]
    [AutoTrim]
    public string? AddressLine1 { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.State)]
    [AutoTrim]
    public string? State { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.PostalCode)]
    [AutoTrim]
    public string? PostalCode { get; set; }

    /// <summary>Where the facility is. Leave both empty to have them looked up from the postal code (when a lookup is configured).</summary>
    [Range(-90, 90)]
    public decimal? Latitude { get; set; }

    [Range(-180, 180)]
    public decimal? Longitude { get; set; }

    /// <summary>How far from the coordinates (meters) a clock punch still counts as on site.</summary>
    [Range(50, 5000)]
    public int GeofenceMeters { get; set; } = 300;

    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactName)]
    [AutoTrim]
    public string? BillingContactName { get; set; }

    [EmailAddress]
    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactEmail)]
    [AutoTrim]
    public string? BillingContactEmail { get; set; }

    [Range(0, 365)]
    public int PaymentTermsDays { get; set; } = 30;

    /// <summary>The unpaid break a new shift row starts with in the week grid (minutes).</summary>
    [Range(0, 240)]
    public int DefaultBreakMinutes { get; set; } = 30;

    /// <summary>True when approvers must type their full name to approve.</summary>
    public bool ApproverAttestation { get; set; }

    /// <summary>Block a submit over a missing or expired required credential, or only warn. Null leaves it as it is.</summary>
    [EnumDataType(typeof(CredentialGateConstants))]
    public CredentialGateConstants? CredentialGate { get; set; }

    /// <summary>Let approvers approve by replying YES to the text. Null leaves it as it is.</summary>
    public bool? SmsReplyApproval { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.ExternalSource)]
    [AutoTrim]
    public string? ExternalSource { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.ExternalReference)]
    [AutoTrim]
    public string? ExternalReference { get; set; }

    public bool IsActive { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (DateTimeZoneProviders.Tzdb.GetZoneOrNull(TimeZoneId) is null)
            yield return new ValidationResult("Unknown IANA time zone id.", [nameof(TimeZoneId)]);

        if (Latitude is null != Longitude is null)
            yield return new ValidationResult("Enter both latitude and longitude, or neither.", [Latitude is null ? nameof(Latitude) : nameof(Longitude)]);

        if (!Enum.IsDefined(WeekStartDay) || WeekStartDay == DayOfWeekConstants.Unknown)
            yield return new ValidationResult("Choose a week start day.", [nameof(WeekStartDay)]);

        if (CredentialGate is { } gate && gate is not (CredentialGateConstants.Block or CredentialGateConstants.Warn))
            yield return new ValidationResult("Choose Block or Warn.", [nameof(CredentialGate)]);
    }
}
