using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Models;

/// <summary>One shift the reader suggests from the scan. Only a suggestion: nothing becomes a shift until the clinician saves the week.</summary>
[ReadOnly(true)]
public class SuggestedShiftModel : AbstractValidatableModel, IModel
{
    [Required]
    public LocalDate Date { get; internal set; }

    /// <summary>24-hour HH:mm.</summary>
    [Required]
    [MaxLength(5)]
    public string Start { get; internal set; } = string.Empty;

    /// <summary>24-hour HH:mm. At or before the start means the shift ends the next day.</summary>
    [Required]
    [MaxLength(5)]
    public string End { get; internal set; } = string.Empty;

    [Range(0, 720)]
    public int? BreakMinutes { get; internal set; }

    [MaxLength(100)]
    public string? Unit { get; internal set; }

    [Required]
    [Range(0, 1)]
    public double Confidence { get; internal set; }

    /// <summary>Which of date, start, end, break, unit the reader could not read clearly.</summary>
    [Required]
    public List<string> UncertainFields { get; internal set; } = [];
}

[ReadOnly(true)]
public class SuggestedTimesheetModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<SuggestedShiftModel> Shifts { get; internal set; } = [];

    [MaxLength(200)]
    public string? SignerName { get; internal set; }

    [MaxLength(500)]
    public string? Notes { get; internal set; }
}

/// <summary>A scan attached to a timesheet, with what the reader made of it.</summary>
[ReadOnly(true)]
public class TimesheetDocumentModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid DocumentId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.TimesheetDocument.MaxLengthValues.FileName)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.TimesheetDocument.MaxLengthValues.ContentType)]
    public string ContentType { get; internal set; } = string.Empty;

    [Required]
    public int SizeBytes { get; internal set; }

    [Required]
    [EnumDataType(typeof(DocumentExtractionStatusConstants))]
    public DocumentExtractionStatusConstants ExtractionStatus { get; internal set; }

    /// <summary>A sentence for the clinician about what happened to the scan.</summary>
    [MaxLength(DbEntity.TimesheetDocument.MaxLengthValues.ExtractionMessage)]
    public string? ExtractionMessage { get; internal set; }

    /// <summary>Present only when the reader succeeded.</summary>
    public SuggestedTimesheetModel? Suggestion { get; internal set; }
}

[ReadOnly(true)]
public class TimesheetDocumentContentModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.TimesheetDocument.MaxLengthValues.FileName)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.TimesheetDocument.MaxLengthValues.ContentType)]
    public string ContentType { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];
}

public class AddTimesheetDocumentModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.TimesheetDocument.MaxLengthValues.FileName)]
    [AutoTrim]
    public string FileName { get; set; } = string.Empty;

    /// <summary>The declared type; may be blank (some browsers send none for HEIC). The service checks it against the file's own signature.</summary>
    [MaxLength(DbEntity.TimesheetDocument.MaxLengthValues.ContentType)]
    [AutoTrim]
    public string? ContentType { get; set; }

    [Required]
    [MinLength(1)]
    [MaxLength(Utilities.DocumentFiles.MaxBytes)]
    public byte[] Content { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
