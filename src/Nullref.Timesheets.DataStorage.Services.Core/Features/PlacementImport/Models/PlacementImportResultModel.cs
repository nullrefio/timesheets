using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Models;

/// <summary>What the import did with one placement. A skip is a normal answer, not an error: <see cref="Code"/> says why.</summary>
[ReadOnly(true)]
public class PlacementImportResultModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(PlacementImportOutcomeConstants))]
    public PlacementImportOutcomeConstants Outcome { get; internal set; }

    /// <summary>
    /// Empty unless skipped: <c>clinician_unknown</c>, <c>facility_unknown</c>, <c>cancelled_before_import</c>, <c>not_imported</c>,
    /// <c>assignment_closed</c>, <c>has_timesheets</c> or <c>timesheets_outside_dates</c>. Match on the code, never on the text.
    /// </summary>
    [MaxLength(60)]
    public string? Code { get; internal set; }

    [MaxLength(300)]
    public string? Message { get; internal set; }

    /// <summary>The draft or existing assignment, when there is one.</summary>
    public Guid? AssignmentId { get; internal set; }
}
