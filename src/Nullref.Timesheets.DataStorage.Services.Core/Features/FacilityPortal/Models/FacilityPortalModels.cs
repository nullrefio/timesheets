using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Models;

public class FacilityPortalQueryModel : AbstractValidatableModel, IModel
{
    /// <summary>One of the caller's facilities, or empty for all of them.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>One page of one of the facility home's grids (weeks, units, invoices or clinicians), for one of the caller's facilities or all of them.</summary>
public class FacilityPortalListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    /// <summary>One of the caller's facilities, or empty for all of them.</summary>
    public Guid? FacilityId { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

[ReadOnly(true)]
public class PortalFacilityModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;
}

/// <summary>What was billed for one week (the Monday that holds most of the facility's week). The grid shows the last 12 weeks, oldest first, empty weeks included.</summary>
[ReadOnly(true)]
public class PortalWeekSpendModel : AbstractValidatableModel, IModel
{
    [Required]
    [LocalDateRange]
    public LocalDate WeekStart { get; internal set; }

    [Required]
    public decimal Amount { get; internal set; }
}

/// <summary>The last 12 weeks by unit, largest first. A timesheet's bill is shared across its units by paid minutes.</summary>
[ReadOnly(true)]
public class PortalUnitSpendModel : AbstractValidatableModel, IModel
{
    /// <summary>The unit the shifts were worked in, or <c>No unit</c> for shifts with none.</summary>
    [Required]
    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.Unit)]
    public string Unit { get; internal set; } = string.Empty;

    [Required]
    public int Minutes { get; internal set; }

    [Required]
    public decimal Amount { get; internal set; }
}

[ReadOnly(true)]
public class PortalInvoiceModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid InvoiceId { get; internal set; }

    [MaxLength(50)]
    public string? InvoiceNumber { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(InvoiceStatusConstants))]
    public InvoiceStatusConstants Status { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate PeriodStart { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate PeriodEnd { get; internal set; }

    [LocalDateRange]
    public LocalDate? DueDate { get; internal set; }

    [Required]
    public decimal Total { get; internal set; }

    /// <summary>What is still owed. Zero for a paid invoice.</summary>
    [Required]
    public decimal Balance { get; internal set; }

    [Required]
    public bool IsOverdue { get; internal set; }
}

/// <summary>A clinician with an active assignment today, with their credential standing.</summary>
[ReadOnly(true)]
public class PortalClinicianModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName + DbEntity.Clinician.MaxLengthValues.LastName + 1)]
    public string ClinicianName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; } = string.Empty;

    [MaxLength(200)]
    public string? Title { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate AssignmentEnd { get; internal set; }

    [Required]
    [EnumDataType(typeof(FacilityCredentialStatusConstants))]
    public FacilityCredentialStatusConstants CredentialStatus { get; internal set; }

    /// <summary>The credential behind a status other than Valid, for example <c>BLS expires Nov 3, 2026</c>. No documents or numbers.</summary>
    [MaxLength(300)]
    public string? CredentialDetail { get; internal set; }
}

/// <summary>
/// The facility home page's figures, for the facilities the caller belongs to. The grids (weeks, units, invoices, clinicians) are separate paged
/// reads, so this holds only the totals. Bill amounts only; pay is never read.
/// </summary>
[ReadOnly(true)]
public class FacilityPortalModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<PortalFacilityModel> Facilities { get; internal set; } = [];

    /// <summary>The facility the figures are for, or null for all of the caller's facilities.</summary>
    public Guid? FacilityId { get; internal set; }

    [Required]
    public decimal TotalSpend { get; internal set; }

    /// <summary>How many issued invoices still have something owed.</summary>
    [Required]
    public int OpenInvoiceCount { get; internal set; }

    [Required]
    public decimal OpenBalance { get; internal set; }

    /// <summary>Submitted timesheets waiting for a decision.</summary>
    [Required]
    public int AwaitingApproval { get; internal set; }

    /// <summary>Days the oldest waiting timesheet has waited. Null when none are waiting.</summary>
    public int? OldestWaitingDays { get; internal set; }
}
