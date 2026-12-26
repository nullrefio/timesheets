using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Models;

/// <summary>One labelled figure or sentence in the digest.</summary>
[ReadOnly(true)]
public class DigestLineModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(200)]
    public string Label { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string Value { get; internal set; } = string.Empty;
}

/// <summary>One facility on the top or bottom margin list.</summary>
[ReadOnly(true)]
public class DigestMarginModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string Billed { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string Margin { get; internal set; } = string.Empty;

    /// <summary>Margin as a share of billed, for example <c>18.5%</c>. Empty when nothing was billed.</summary>
    [Required]
    [MaxLength(20)]
    public string MarginPercent { get; internal set; } = string.Empty;
}

/// <summary>
/// The Monday summary of the business as one person's role sees it: the figures the Overview page shows, cut down to one page.
/// Lists are empty, rather than zero-filled, for what the role cannot see.
/// </summary>
[ReadOnly(true)]
public class DigestModel : AbstractValidatableModel, IModel
{
    /// <summary>The week the digest is about, for example <c>Oct 12-18</c>.</summary>
    [Required]
    [MaxLength(40)]
    public string WeekLabel { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string MarginPeriodLabel { get; internal set; } = string.Empty;

    [Required]
    public List<DigestLineModel> Kpis { get; internal set; } = [];

    [Required]
    public List<DigestLineModel> RevenueAtRisk { get; internal set; } = [];

    [Required]
    public List<DigestLineModel> CashForecast { get; internal set; } = [];

    [Required]
    public List<DigestMarginModel> TopMargin { get; internal set; } = [];

    [Required]
    public List<DigestMarginModel> BottomMargin { get; internal set; } = [];

    [Required]
    public List<DigestLineModel> Credentials { get; internal set; } = [];

    /// <summary>Where the digest's email links to: the Overview page.</summary>
    [Required]
    [MaxLength(500)]
    public string OverviewUrl { get; internal set; } = string.Empty;
}
