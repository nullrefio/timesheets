namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What became of the attempt to read a facility's paper timesheet. Stored as its underlying <c>int</c>; the values are contractual.
/// </summary>
public enum DocumentExtractionStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Stored only")]
    [Description("No reader is configured on this server, so the scan is kept as backup and the hours are typed in.")]
    NotAttempted = 1,

    [Display(Name = "Cannot be read automatically")]
    [Description("The file type or size cannot be sent to the reader. The scan is kept as backup.")]
    Unsupported = 2,

    [Display(Name = "Read")]
    [Description("The reader returned shifts that passed the checks. They are only suggestions until the clinician saves them.")]
    Succeeded = 3,

    [Display(Name = "Reading failed")]
    [Description("The reader failed or returned something that did not pass the checks. The scan is kept as backup.")]
    Failed = 4,
}
