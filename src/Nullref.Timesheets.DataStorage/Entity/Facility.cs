namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A client facility that clinicians are placed at, whose managers approve time and who is invoiced.
/// </summary>
public class Facility : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 200;
        public const int TimeZoneId = 60;
        public const int AddressLine1 = 200;
        public const int City = 100;
        public const int State = 2;
        public const int PostalCode = 10;
        public const int BillingContactName = 200;
        public const int BillingContactEmail = 254;
        public const int ExternalSource = 40;
        public const int ExternalReference = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed]
    public string Name { get; set; } = string.Empty;

    /// <summary>IANA time-zone id, e.g. America/Chicago. Every day and week of this facility is a local date in this zone.</summary>
    [Required]
    [MaxLength(MaxLengthValues.TimeZoneId)]
    public string TimeZoneId { get; set; } = string.Empty;

    /// <summary>First day of a timesheet week.</summary>
    [Required]
    [EnumConstraint(typeof(DayOfWeekConstants))]
    public DayOfWeekConstants WeekStartDay { get; set; } = DayOfWeekConstants.Monday;

    [MaxLength(MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [MaxLength(MaxLengthValues.State)]
    public string? State { get; set; }

    [MaxLength(MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    [MaxLength(MaxLengthValues.BillingContactName)]
    public string? BillingContactName { get; set; }

    [MaxLength(MaxLengthValues.BillingContactEmail)]
    public string? BillingContactEmail { get; set; }

    /// <summary>Days from issue to due date on an invoice.</summary>
    [Required]
    public int PaymentTermsDays { get; set; } = 30;

    /// <summary>The unpaid break a new shift row starts with in the week grid (minutes).</summary>
    [Required]
    public int DefaultBreakMinutes { get; set; } = 30;

    /// <summary>When true, an approver must type their full name to approve (an approval is then a signed attestation). Otherwise the approval is recorded under the account name.</summary>
    [Required]
    public bool ApproverAttestation { get; set; }

    /// <summary>Percent added to the pay amount of a billable non-mileage expense to get what the facility is billed.</summary>
    [Required]
    [Column(TypeName = "numeric(5,2)")]
    public decimal ExpenseMarkupPercent { get; set; }

    /// <summary>What happens when time is submitted for a day a required credential did not cover: block it, or let it through with a warning.</summary>
    [Required]
    [EnumConstraint(typeof(CredentialGateConstants))]
    public CredentialGateConstants CredentialGate { get; set; } = CredentialGateConstants.Block;

    /// <summary>When true, an approver may reply YES to the text message to approve the one timesheet it is about. Off by default.</summary>
    [Required]
    public bool SmsReplyApproval { get; set; }

    /// <summary>Whether the billing contacts get a reminder before an invoice is due and after it is overdue.</summary>
    [Required]
    public bool InvoiceReminders { get; set; } = true;

    /// <summary>The facility's customer id in the accounting system once it has been synced.</summary>
    [MaxLength(100)]
    public string? AccountingCustomerId { get; set; }

    /// <summary>Where the facility is (degrees). Entered by hand or looked up from the postal code; the geofence is drawn around it.</summary>
    [Column(TypeName = "numeric(9,6)")]
    public decimal? Latitude { get; set; }

    [Column(TypeName = "numeric(9,6)")]
    public decimal? Longitude { get; set; }

    /// <summary>How far from the coordinates (meters) a clock punch still counts as on site.</summary>
    [Required]
    public int GeofenceMeters { get; set; } = 300;

    /// <summary>Where the facility came from (Hirehub or another platform), when imported.</summary>
    [MaxLength(MaxLengthValues.ExternalSource)]
    public string? ExternalSource { get; set; }

    [MaxLength(MaxLengthValues.ExternalReference)]
    public string? ExternalReference { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual ICollection<FacilityApprover> FacilityApproverList { get; set; } = [];
    public virtual ICollection<Assignment> AssignmentList { get; set; } = [];
    public virtual ICollection<Holiday> HolidayList { get; set; } = [];
    public virtual ICollection<ExpensePolicy> ExpensePolicyList { get; set; } = [];
    public virtual ICollection<CredentialRequirement> CredentialRequirementList { get; set; } = [];
    public virtual ICollection<Invoice> InvoiceList { get; set; } = [];
    public virtual ICollection<FacilityBillingContact> FacilityBillingContactList { get; set; } = [];
}
