namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A clinician placed at a facility between two dates. Carries the overtime rule and owns the rate cards.
/// </summary>
public class Assignment : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Title = 200;
        public const int ExternalSource = 40;
        public const int ExternalReference = 100;
        public const int Notes = 2000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "AssignmentClinicianStart", columnIndex: 0)]
    public Guid ClinicianId { get; set; }

    [Required]
    [Indexed(name: "AssignmentFacilityStart", columnIndex: 0)]
    public Guid FacilityId { get; set; }

    [Required]
    [Indexed(name: "AssignmentClinicianStart", columnIndex: 1)]
    [Indexed(name: "AssignmentFacilityStart", columnIndex: 1)]
    public DateOnly StartDate { get; set; }

    /// <summary>Last day of the assignment, inclusive.</summary>
    [Required]
    public DateOnly EndDate { get; set; }

    [Required]
    [EnumConstraint(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants OvertimeRule { get; set; } = OvertimeRuleConstants.None;

    /// <summary>
    /// The first day of one 14-day overtime period, for a rule that counts regular hours over 14 days (8/80). Must be the first day of one of the
    /// facility's weeks, so a period is two whole timesheet weeks. Null for every other rule.
    /// </summary>
    public DateOnly? PeriodAnchorDate { get; set; }

    [Required]
    [EnumConstraint(typeof(AssignmentStatusConstants))]
    [Indexed]
    public AssignmentStatusConstants Status { get; set; } = AssignmentStatusConstants.Draft;

    /// <summary>Role or specialty worked, shown on the invoice.</summary>
    [MaxLength(MaxLengthValues.Title)]
    public string? Title { get; set; }

    /// <summary>Hirehub or another platform, when the assignment was imported (PLAN.md D4).</summary>
    [MaxLength(MaxLengthValues.ExternalSource)]
    [Indexed(name: "AssignmentExternal", columnIndex: 0)]
    public string? ExternalSource { get; set; }

    [MaxLength(MaxLengthValues.ExternalReference)]
    [Indexed(name: "AssignmentExternal", columnIndex: 1)]
    public string? ExternalReference { get; set; }

    [MaxLength(MaxLengthValues.Notes)]
    public string? Notes { get; set; }

    /// <summary>The staff member who owns the relationship, for "margin by account manager". Null when nobody is assigned.</summary>
    [Indexed]
    public Guid? AccountManagerUserId { get; set; }

    // Navigation properties
    public virtual AppUser? AccountManager { get; set; }
    public virtual Clinician Clinician { get; set; }
    public virtual Facility Facility { get; set; }
    public virtual ICollection<RateCard> RateCardList { get; set; } = [];
    public virtual ICollection<Timesheet> TimesheetList { get; set; } = [];
    public virtual ICollection<ShiftTemplate> ShiftTemplateList { get; set; } = [];
    public virtual ICollection<CredentialRequirement> CredentialRequirementList { get; set; } = [];
    public virtual ICollection<ClockPunch> ClockPunchList { get; set; } = [];
    public virtual ICollection<AssignmentRuleChange> RuleChangeList { get; set; } = [];
}
