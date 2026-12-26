namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A scan or photo of the facility's own paper timesheet, kept with the timesheet as backup. The shifts a reader suggested from it are
/// stored as the JSON that passed validation, so reopening the page shows them again; they become shifts only when the clinician saves.
/// </summary>
public class TimesheetDocument : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FileName = 260;
        public const int ContentType = 100;
        public const int ExtractionMessage = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid TimesheetId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.FileName)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.ContentType)]
    public string ContentType { get; set; } = string.Empty;

    [Required]
    public int SizeBytes { get; set; }

    [Required]
    [MaxLengthUnbounded]
    public byte[] Content { get; set; } = [];

    /// <summary>The uploading account. A bare Guid with no FK, so the record outlives the account.</summary>
    public Guid? UploadedByUserId { get; set; }

    [Required]
    [EnumConstraint(typeof(DocumentExtractionStatusConstants))]
    public DocumentExtractionStatusConstants ExtractionStatus { get; set; } = DocumentExtractionStatusConstants.NotAttempted;

    /// <summary>What the clinician is told about the reading, when there is something to tell.</summary>
    [MaxLength(MaxLengthValues.ExtractionMessage)]
    public string? ExtractionMessage { get; set; }

    /// <summary>The reader's answer after it passed validation. Null unless the status is Succeeded.</summary>
    [MaxLengthUnbounded]
    public string? ExtractionJson { get; set; }

    public DateTime? ExtractedTimestamp { get; set; }

    // Navigation properties
    public virtual Timesheet Timesheet { get; set; }
}
