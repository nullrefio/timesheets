using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

/// <summary>One shift to change in a bulk save.</summary>
public class SaveShiftEntryItemModel : IValidatableObject, IModel
{
    [Required]
    public Guid ShiftEntryId { get; set; }

    [Required]
    public SaveShiftEntryModel Entry { get; set; } = new();

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(Entry, new ValidationContext(Entry), results, validateAllProperties: true);
        return results;
    }
}

/// <summary>
/// Everything a week grid changes, in one request: shifts to add, shifts to change and shifts to delete. It is all or nothing: if any row
/// is refused, nothing is saved and the error names the row.
/// </summary>
public class SaveShiftEntriesModel : IValidatableObject, IModel
{
    public const int MaxRows = 100;

    public List<SaveShiftEntryModel> Add { get; set; } = [];
    public List<SaveShiftEntryItemModel> Update { get; set; } = [];
    public List<Guid> DeleteIds { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Add.Count + Update.Count + DeleteIds.Count > MaxRows)
            yield return new ValidationResult($"A bulk save changes at most {MaxRows} shifts.", [nameof(Add)]);

        var touched = Update.Select(x => x.ShiftEntryId).Concat(DeleteIds).ToList();
        if (touched.Distinct().Count() != touched.Count)
            yield return new ValidationResult("A shift can be changed or deleted once per save.", [nameof(Update)]);
    }
}

[ReadOnly(true)]
public class BulkShiftEntryResultModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<ShiftEntryModel> Added { get; internal set; } = [];

    [Required]
    public List<ShiftEntryModel> Updated { get; internal set; } = [];

    [Required]
    public List<Guid> DeletedIds { get; internal set; } = [];
}

/// <summary>A row from last week that was not copied, and why.</summary>
[ReadOnly(true)]
public class CopySkippedModel : AbstractValidatableModel, IModel
{
    /// <summary>Where the row would have landed this week.</summary>
    [Required]
    public LocalDateTime Start { get; internal set; }

    [Required]
    [MaxLength(300)]
    public string Reason { get; internal set; } = string.Empty;
}

[ReadOnly(true)]
public class CopyPreviousResultModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<ShiftEntryModel> Copied { get; internal set; } = [];

    [Required]
    public List<CopySkippedModel> Skipped { get; internal set; } = [];

    /// <summary>The previous week had no shifts to copy.</summary>
    [Required]
    public bool NothingToCopy { get; internal set; }
}
