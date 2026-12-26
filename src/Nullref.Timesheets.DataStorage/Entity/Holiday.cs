namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A day a facility treats as a holiday; shifts starting on it are paid at the holiday rate where one exists.
/// </summary>
public class Holiday : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "HolidayFacilityDate", columnIndex: 0, isUnique: true)]
    public Guid FacilityId { get; set; }

    [Required]
    [Indexed(name: "HolidayFacilityDate", columnIndex: 1, isUnique: true)]
    public DateOnly Date { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    // Navigation properties
    public virtual Facility Facility { get; set; }
}
