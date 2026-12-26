using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>A client facility: where assignments are worked, in which time zone, and who gets the invoice.</summary>
[ReadOnly(true)]
public class FacilityModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>IANA zone id. Decides which local day and week a shift is filed under.</summary>
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.TimeZoneId)]
    public string TimeZoneId { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(DayOfWeekConstants))]
    public DayOfWeekConstants WeekStartDay { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; internal set; }

    /// <summary>Where the facility is, for the clock-in geofence. Null until entered or looked up.</summary>
    [Range(-90, 90)]
    public decimal? Latitude { get; internal set; }

    [Range(-180, 180)]
    public decimal? Longitude { get; internal set; }

    /// <summary>How far from the coordinates (meters) a clock punch still counts as on site.</summary>
    [Required]
    public int GeofenceMeters { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactName)]
    public string? BillingContactName { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactEmail)]
    public string? BillingContactEmail { get; internal set; }

    [Required]
    public int PaymentTermsDays { get; internal set; }

    /// <summary>The unpaid break a new shift row starts with in the week grid (minutes).</summary>
    [Required]
    public int DefaultBreakMinutes { get; internal set; }

    /// <summary>True when approvers must type their full name to approve.</summary>
    [Required]
    public bool ApproverAttestation { get; internal set; }

    /// <summary>What happens when time is submitted for a day a required credential did not cover.</summary>
    [Required]
    [EnumDataType(typeof(CredentialGateConstants))]
    public CredentialGateConstants CredentialGate { get; internal set; }

    /// <summary>True when approvers may reply YES to the approval text to approve.</summary>
    [Required]
    public bool SmsReplyApproval { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.ExternalSource)]
    public string? ExternalSource { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.ExternalReference)]
    public string? ExternalReference { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
