namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// The federal (GSA) per diem maximums for one place in one fiscal year: lodging for each calendar month and the daily meals and incidentals (M&amp;IE) rate.
/// The rate card editor shows these next to the stipend fields and warns above them. Rows come from the GSA Per Diem API (<c>GsaRefreshJob</c>);
/// a row here replaces the built-in snapshot for the same year, state and place.
/// </summary>
public class GsaPerDiem : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int State = 2;
        public const int Locality = 200;
        public const int Counties = 400;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The federal fiscal year: October to September, named for the year it ends in (October 2025 is in 2026).</summary>
    [Required]
    public int FiscalYear { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.State)]
    public string State { get; set; } = string.Empty;

    /// <summary>The place GSA names, e.g. "Sacramento", "Boston / Cambridge".</summary>
    [Required]
    [MaxLength(MaxLengthValues.Locality)]
    public string Locality { get; set; } = string.Empty;

    /// <summary>The counties the rate covers, as GSA lists them.</summary>
    [MaxLength(MaxLengthValues.Counties)]
    public string? Counties { get; set; }

    /// <summary>Dollars per day.</summary>
    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal MealsAndIncidentals { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingJan { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingFeb { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingMar { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingApr { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingMay { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingJun { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingJul { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingAug { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingSep { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingOct { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingNov { get; set; }

    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal LodgingDec { get; set; }

    /// <summary>When the Per Diem API was last asked.</summary>
    public DateTime? RefreshedTimestamp { get; set; }
}
