using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Models;

/// <summary>The federal maximums for the place and month an assignment works in.</summary>
[ReadOnly(true)]
public class GsaLimitModel : AbstractValidatableModel, IModel
{
    [Required]
    public int FiscalYear { get; internal set; }

    /// <summary>The place GSA names, or "Standard rate" where it has no rate of its own.</summary>
    [Required]
    [MaxLength(DbEntity.GsaPerDiem.MaxLengthValues.Locality)]
    public string Locality { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.GsaPerDiem.MaxLengthValues.State)]
    public string? State { get; internal set; }

    /// <summary>Dollars per night, for the month of the date asked about.</summary>
    [Required]
    public decimal Lodging { get; internal set; }

    /// <summary>Dollars per day.</summary>
    [Required]
    public decimal MealsAndIncidentals { get; internal set; }

    [Required]
    public bool IsStandardRate { get; internal set; }
}
