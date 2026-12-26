using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Models;

/// <summary>An assignment the clinician can clock in to today.</summary>
[ReadOnly(true)]
public class ClockChoiceModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid AssignmentId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Assignment.MaxLengthValues.Title)]
    public string? Title { get; internal set; }
}

/// <summary>One clock event with where it was made.</summary>
[ReadOnly(true)]
public class ClockPunchModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ClockPunchId { get; internal set; }

    [Required]
    public Guid AssignmentId { get; internal set; }

    [Required]
    [EnumDataType(typeof(ClockPunchKindConstants))]
    public ClockPunchKindConstants Kind { get; internal set; }

    /// <summary>The moment of the punch, as UTC wall-clock time.</summary>
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime PunchedUtc { get; internal set; }

    /// <summary>The same moment on the facility's wall clock.</summary>
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime PunchedLocal { get; internal set; }

    public decimal? Latitude { get; internal set; }

    public decimal? Longitude { get; internal set; }

    public int? AccuracyMeters { get; internal set; }

    [Required]
    [EnumDataType(typeof(ClockLocationConstants))]
    public ClockLocationConstants LocationStatus { get; internal set; }

    /// <summary>Meters from the facility's coordinates, when both are known.</summary>
    public int? DistanceMeters { get; internal set; }

    /// <summary>True when the punch was made outside the facility's geofence (an approver is shown these).</summary>
    [Required]
    public bool OutsideFence { get; internal set; }

    /// <summary>On a clock-out, the shift it produced.</summary>
    public Guid? ShiftEntryId { get; internal set; }
}

/// <summary>Whether the caller is clocked in, since when, and what they can clock in to. Every punch returns the new state.</summary>
[ReadOnly(true)]
public class ClockStatusModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool IsClockedIn { get; internal set; }

    public Guid? AssignmentId { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string? FacilityName { get; internal set; }

    /// <summary>When the open session began (UTC wall-clock time). The page counts up from here.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? ClockedInUtc { get; internal set; }

    /// <summary>The same moment on the facility's wall clock, for display.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? ClockedInLocal { get; internal set; }

    [Required]
    public bool OnBreak { get; internal set; }

    /// <summary>When the running break began (UTC wall-clock time).</summary>
    [LocalDateTimeRange]
    public LocalDateTime? BreakStartedUtc { get; internal set; }

    /// <summary>Whole minutes of break already taken in this session (a running break is not counted).</summary>
    [Required]
    public int BreakMinutes { get; internal set; }

    /// <summary>Where the clock-in was made. Null when not clocked in.</summary>
    [EnumDataType(typeof(ClockLocationConstants))]
    public ClockLocationConstants? LocationStatus { get; internal set; }

    /// <summary>Assignments that cover today and can be clocked in to.</summary>
    [Required]
    public List<ClockChoiceModel> Choices { get; internal set; } = [];

    /// <summary>The punch just recorded, on a punch call.</summary>
    public ClockPunchModel? LastPunch { get; internal set; }

    /// <summary>On a clock-out, the shift the session became.</summary>
    public ShiftEntryModel? ShiftEntry { get; internal set; }
}

/// <summary>A clock event as the browser sends it. The position is optional: without it the punch is recorded as "location not shared".</summary>
public class SaveClockPunchModel : IValidatableObject, IModel
{
    /// <summary>Required to clock in (unless the clinician has only one assignment today); ignored otherwise, since the open session decides.</summary>
    public Guid? AssignmentId { get; set; }

    [Required]
    [EnumDataType(typeof(ClockPunchKindConstants))]
    public ClockPunchKindConstants Kind { get; set; } = ClockPunchKindConstants.ClockIn;

    [Range(-90, 90)]
    public decimal? Latitude { get; set; }

    [Range(-180, 180)]
    public decimal? Longitude { get; set; }

    /// <summary>The device's own estimate of the position error, in meters.</summary>
    [Range(0, 1_000_000)]
    public int? AccuracyMeters { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(Kind) || Kind == ClockPunchKindConstants.Unknown)
            yield return new ValidationResult("Choose what to record.", [nameof(Kind)]);

        if (Latitude is null != Longitude is null)
            yield return new ValidationResult("Send both latitude and longitude, or neither.", [Latitude is null ? nameof(Latitude) : nameof(Longitude)]);
    }
}
