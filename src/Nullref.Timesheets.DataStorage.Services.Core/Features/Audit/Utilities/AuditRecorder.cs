using System.Text.Json;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;

/// <summary>One field that changed: what it was and what it became, both as the text a person would read.</summary>
public sealed record AuditChange(string Field, string? Before, string? After)
{
    /// <summary>The fields whose text differs between two snapshots. A field only on one side counts as changed to or from nothing.</summary>
    public static List<AuditChange> Diff(IReadOnlyDictionary<string, string?> before, IReadOnlyDictionary<string, string?> after)
    {
        var fields = before.Keys.Concat(after.Keys).Distinct().ToList();
        var changes = new List<AuditChange>();

        foreach (var field in fields)
        {
            before.TryGetValue(field, out var was);
            after.TryGetValue(field, out var now);

            if (!string.Equals(was, now, StringComparison.Ordinal))
                changes.Add(new AuditChange(field, was, now));
        }

        return changes;
    }

    /// <summary>Every field of a snapshot as a change from nothing, for an entry that creates something.</summary>
    public static List<AuditChange> Created(IReadOnlyDictionary<string, string?> after)
        => after.Where(x => x.Value is not null).Select(x => new AuditChange(x.Key, null, x.Value)).ToList();

    /// <summary>Every field of a snapshot as a change to nothing, for an entry that removes something.</summary>
    public static List<AuditChange> Removed(IReadOnlyDictionary<string, string?> before)
        => before.Where(x => x.Value is not null).Select(x => new AuditChange(x.Key, x.Value, null)).ToList();
}

/// <summary>
/// Writes <c>audit_event</c> rows. The row joins the caller's unit of work: nothing is saved here, so the entry and the change it describes
/// commit together or not at all.
/// </summary>
public static class AuditRecorder
{
    private sealed record Stored(string Field, string? Before, string? After);

    /// <summary>The longest text kept for one side of a change; longer values are cut so the entry always fits.</summary>
    internal const int MaxValueLength = 300;

    public static DbEntity.AuditEvent Add(
        DataContext context, IUserContextService userContext, DateTime now, DbEntity.AppUser? actor,
        AuditEntityKindConstants kind, Guid entityId, AuditActionConstants action, string summary,
        IReadOnlyCollection<AuditChange>? changes = null, Guid? assignmentId = null)
    {
        var (ip, _) = AttestationRules.Origin(userContext);

        var row = new DbEntity.AuditEvent
        {
            OccurredTimestamp = now,
            ActorUserId = actor?.Id,
            ActorName = Cut(actor?.DisplayName ?? "System", DbEntity.AuditEvent.MaxLengthValues.ActorName)!,
            ActorRole = actor?.Role,
            IpAddress = ip,
            EntityKind = kind,
            EntityId = entityId,
            AssignmentId = assignmentId,
            Action = action,
            Summary = Cut(summary, DbEntity.AuditEvent.MaxLengthValues.Summary)!,
            ChangesJson = Serialize(changes),
        };

        context.AuditEvent.Add(row);
        return row;
    }

    /// <summary>The changes of an entry as stored, read back. A bad or empty value reads as no changes.</summary>
    public static List<AuditChange> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return (JsonSerializer.Deserialize<List<Stored>>(json) ?? [])
                .Select(x => new AuditChange(x.Field, x.Before, x.After))
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? Serialize(IReadOnlyCollection<AuditChange>? changes)
    {
        if (changes is null || changes.Count == 0)
            return null;

        var items = changes.Select(x => new Stored(x.Field, Cut(x.Before, MaxValueLength), Cut(x.After, MaxValueLength))).ToList();
        var json = JsonSerializer.Serialize(items);

        // Drop trailing fields rather than store broken JSON when an entry is unusually large.
        while (json.Length > DbEntity.AuditEvent.MaxLengthValues.ChangesJson && items.Count > 1)
        {
            items.RemoveAt(items.Count - 1);
            json = JsonSerializer.Serialize(items);
        }

        return json;
    }

    private static string? Cut(string? value, int max)
        => value is null || value.Length <= max ? value : value[..(max - 1)] + "…";
}

/// <summary>How values are written into an audit entry, so every service words a date or an amount the same way.</summary>
public static class AuditText
{
    public static string Date(DateOnly? value) => value is null ? "none" : value.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public static string Money(decimal value) => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    public static string YesNo(bool value) => value ? "yes" : "no";

    /// <summary>The enum member's <c>[Description]</c> sentence, or its name when it has none.</summary>
    public static string Describe<T>(T value) where T : struct, System.Enum
        => value.GetType().GetField(value.ToString())?.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
            .OfType<System.ComponentModel.DescriptionAttribute>().FirstOrDefault()?.Description ?? value.ToString();

    public static string Enum<T>(T value) where T : struct, System.Enum => Name(value);

    /// <summary>
    /// The enum member's display name as words a person would read: "Weekly40" becomes "Weekly 40" and "CorrectionSubmitted" becomes
    /// "Correction submitted". Display names that already read as words are left alone.
    /// </summary>
    public static string Name(System.Enum value)
    {
        var name = value.GetType().GetField(value.ToString())?.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.DisplayAttribute), false)
            .OfType<System.ComponentModel.DataAnnotations.DisplayAttribute>().FirstOrDefault()?.Name ?? value.ToString();
        var spaced = System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z0-9])|(?<=[0-9])(?=[A-Za-z])", " ");
        var words = spaced.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return string.Join(' ', words.Select((w, i) => i == 0 || w.All(c => char.IsUpper(c) || char.IsDigit(c)) ? w : char.ToLowerInvariant(w[0]) + w[1..]));
    }
}

/// <summary>Reads an entity's own columns into a snapshot for <see cref="AuditChange.Diff"/>, for entities with too many settings to list by hand.</summary>
public static class AuditSnapshot
{
    private static readonly HashSet<string> s_skip = new(StringComparer.Ordinal)
    {
        "Id", "CreatedBy", "CreatedTimestamp", "ModifiedBy", "ModifiedTimestamp", "SecurityStamp", "PasswordHash",
    };

    /// <summary>Every simple column of the entity, with the property name split into words ("PaymentTermsDays" becomes "Payment terms days").</summary>
    public static Dictionary<string, string?> Of(object entity)
    {
        var values = new Dictionary<string, string?>();

        foreach (var property in entity.GetType().GetProperties())
        {
            if (s_skip.Contains(property.Name) || property.GetIndexParameters().Length > 0)
                continue;

            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var simple = type == typeof(string) || type == typeof(bool) || type == typeof(int) || type == typeof(decimal) || type == typeof(double)
                || type == typeof(DateOnly) || type == typeof(Guid) || type.IsEnum;
            if (!simple)
                continue;

            values[Words(property.Name)] = Format(property.GetValue(entity));
        }

        return values;
    }

    private static string? Format(object? value) => value switch
    {
        null => null,
        bool b => AuditText.YesNo(b),
        decimal d => AuditText.Money(d),
        DateOnly d => AuditText.Date(d),
        Enum e => AuditText.Name(e),
        IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    private static string Words(string name)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z0-9])(?=[A-Z])", " ");
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..].ToLowerInvariant();
    }
}
