namespace Nullref.Timesheets.Integrations.Hirehub.Models;

/// <summary>One placement from HireHub's change feed (<c>GET /api/v1/assignments</c>). No facility, no rates: HireHub never sends them.</summary>
public sealed class HirehubPlacement
{
    /// <summary>The sender's id for the application the placement came from; this is the reference a placement is imported under.</summary>
    public string ApplicationExternalId { get; set; } = string.Empty;
    public string? CandidateExternalId { get; set; }
    public string? JobExternalId { get; set; }

    /// <summary>Scheduled, Active, Completed, EndedEarly or Cancelled.</summary>
    public string Status { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    /// <summary>Last day, inclusive. Moves later on an extension and earlier on an early end.</summary>
    public DateOnly EndDate { get; set; }

    public int ExtensionCount { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsCancelled => string.Equals(Status, "Cancelled", StringComparison.OrdinalIgnoreCase);
}

public sealed class HirehubFeed
{
    public List<HirehubPlacement> Items { get; set; } = [];
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalItems { get; set; }
    public bool HasMore { get; set; }
    public DateTimeOffset? NextUpdatedSince { get; set; }
}

/// <summary>What one poll did. Counts add up to <see cref="Examined"/>; a failure stops the poll and says why in <see cref="Error"/>.</summary>
public sealed record HirehubSyncResult
{
    public int Examined { get; init; }
    public int Updated { get; init; }
    public int Unchanged { get; init; }

    /// <summary>Placements HireHub reports that were never reported here with their clinician and facility.</summary>
    public int NotImported { get; init; }

    public int Skipped { get; init; }
    public bool NotConfigured { get; init; }
    public string? Error { get; init; }
    public bool Succeeded => Error is null;

    public static HirehubSyncResult Off => new() { NotConfigured = true };
}
