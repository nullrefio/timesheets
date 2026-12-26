using System.Globalization;
using System.Text;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Services;

public interface IAuditService
{
    [QueryMethod]
    Task<PaginatedResponseModel<AuditEntryModel>> List(AuditQueryModel query);
    [QueryMethod]
    Task<AuditCsvModel> Export(AuditQueryModel query);
}

/// <summary>
/// The audit trail: a time-ordered union of the histories the system already keeps (approval events, signatures, overtime rule changes, payments)
/// and <c>audit_event</c>, which records the changes that had no history of their own (rate cards, invoice issue and void, payroll exports,
/// account administration, assignment and facility edits). Needs <c>AuditView</c>.
/// </summary>
/// <remarks>
/// Each source is read newest first, cut to the rows the requested page could contain, and merged, so a page costs a few small indexed reads
/// whatever the size of the history. The sources are never copied: an approval is shown from the row that records it.
/// </remarks>
[ScopedLifetime]
public class AuditService : ServiceBase, IAuditService
{
    /// <summary>The most rows one export holds.</summary>
    public const int ExportLimit = 10000;

    public AuditService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    private sealed record Row(
        string Id, DateTime Timestamp, string ActorName, UserRoleConstants? ActorRole, string? IpAddress, AuditSourceConstants Source,
        AuditEntityKindConstants Kind, Guid EntityId, string Action, string Summary, List<AuditChange> Changes);

    public async Task<PaginatedResponseModel<AuditEntryModel>> List(AuditQueryModel query)
    {
        query.Validate();
        await RequirePermission(PermissionConstants.AuditView);

        var skip = (query.PageNumber - 1) * query.PageSize;
        var (rows, total) = await Collect(query, skip + query.PageSize);

        return new PaginatedResponseModel<AuditEntryModel>
        {
            Items = rows.Skip(skip).Take(query.PageSize).Select(ToModel).ToList(),
            TotalItems = total,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
            Search = query.Search,
            Order = query.Order,
            SortableFields = [],
        };
    }

    public async Task<AuditCsvModel> Export(AuditQueryModel query)
    {
        query.Validate();
        await RequirePermission(PermissionConstants.AuditView);

        var (rows, total) = await Collect(query, ExportLimit);
        rows = rows.Take(ExportLimit).ToList();

        var csv = new StringBuilder();
        csv.Append(CsvFormat.Row("When (UTC)", "Who", "Role", "IP address", "Source", "Record", "Record id", "What", "Details", "Changes"));

        foreach (var row in rows)
        {
            csv.Append(CsvFormat.Row(
                CsvFormat.Text(row.Timestamp.ToLocalDateTime().ToString("uuuu-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                CsvFormat.Text(row.ActorName),
                CsvFormat.Text(row.ActorRole is null ? string.Empty : AuditText.Enum(row.ActorRole.Value)),
                CsvFormat.Text(row.IpAddress),
                CsvFormat.Text(AuditText.Enum(row.Source)),
                CsvFormat.Text(AuditText.Enum(row.Kind)),
                CsvFormat.Text(row.EntityId.ToString()),
                CsvFormat.Text(row.Action),
                CsvFormat.Text(row.Summary),
                CsvFormat.Text(string.Join("; ", row.Changes.Select(x => $"{x.Field}: {x.Before ?? "(none)"} -> {x.After ?? "(none)"}")))));
        }

        return new AuditCsvModel
        {
            FileName = $"audit-trail-{_dateService.CurrentDate.ToLocalDate().ToString("uuuu-MM-dd", CultureInfo.InvariantCulture)}.csv",
            Content = CsvFormat.ToBytes(csv.ToString()),
            Truncated = total > rows.Count,
        };
    }

    /// <summary>The newest <paramref name="take"/> rows across every source that can match, newest first, and how many rows match in all.</summary>
    private async Task<(List<Row> Rows, int Total)> Collect(AuditQueryModel query, int take)
    {
        var relational = _context.Database.IsRelational();
        var from = query.From?.AtMidnight().ToDateTimeUnspecified();
        var before = query.To?.PlusDays(1).AtMidnight().ToDateTimeUnspecified();
        if (from is not null) from = DateTime.SpecifyKind(from.Value, DateTimeKind.Utc);
        if (before is not null) before = DateTime.SpecifyKind(before.Value, DateTimeKind.Utc);

        bool Wants(AuditSourceConstants source, AuditEntityKindConstants kind)
            => (query.Source is null || query.Source == source) && (query.EntityKind is null || query.EntityKind == kind);

        var rows = new List<Row>();
        var total = 0;

        if (Wants(AuditSourceConstants.Approval, AuditEntityKindConstants.Timesheet))
        {
            var q = _context.ApprovalEvent.AsNoTracking()
                .WhereNotNull(query.EntityId, v => x => x.TimesheetId == v)
                .WhereNotNull(from, v => x => x.OccurredTimestamp >= v)
                .WhereNotNull(before, v => x => x.OccurredTimestamp < v)
                .WhereContainsCi(relational, query.Search, x => x.ActorName, x => x.Reason);
            total += await q.CountAsync();

            rows.AddRange((await q.OrderByDescending(x => x.OccurredTimestamp).ThenByDescending(x => x.Id).Take(take).ToListAsync()).Select(x =>
            {
                var action = AuditText.Enum(x.EventType);
                var summary = string.IsNullOrWhiteSpace(x.Reason) ? action : $"{action}: {x.Reason}";
                return new Row($"approval:{x.Id}", x.OccurredTimestamp, x.ActorName, null, null, AuditSourceConstants.Approval,
                    AuditEntityKindConstants.Timesheet, x.TimesheetId, action, x.ViaApprovalLink ? summary + " (from the emailed link)" : summary, []);
            }));
        }

        if (Wants(AuditSourceConstants.Attestation, AuditEntityKindConstants.Timesheet))
        {
            var q = _context.TimesheetAttestation.AsNoTracking()
                .WhereNotNull(query.EntityId, v => x => x.TimesheetId == v)
                .WhereNotNull(from, v => x => x.AttestedTimestamp >= v)
                .WhereNotNull(before, v => x => x.AttestedTimestamp < v)
                .WhereContainsCi(relational, query.Search, x => x.TypedName);
            total += await q.CountAsync();

            rows.AddRange((await q.OrderByDescending(x => x.AttestedTimestamp).ThenByDescending(x => x.Id).Take(take).ToListAsync()).Select(x =>
            {
                var clinician = x.Role == AttestationRoleConstants.Clinician;
                var summary = $"{x.TypedName} signed as the {(clinician ? "clinician" : "approver")} (submission {x.SubmissionNumber}){(x.ViaApprovalLink ? ", from the emailed link" : string.Empty)}.";
                return new Row($"signature:{x.Id}", x.AttestedTimestamp, x.TypedName, clinician ? UserRoleConstants.Clinician : UserRoleConstants.Approver,
                    x.IpAddress, AuditSourceConstants.Attestation, AuditEntityKindConstants.Timesheet, x.TimesheetId,
                    clinician ? "Signed at submit" : "Signed at approval", summary, []);
            }));
        }

        if (Wants(AuditSourceConstants.RuleChange, AuditEntityKindConstants.Assignment))
        {
            var q = _context.AssignmentRuleChange.AsNoTracking()
                .WhereNotNull(query.EntityId, v => x => x.AssignmentId == v)
                .WhereNotNull(from, v => x => x.ChangedTimestamp >= v)
                .WhereNotNull(before, v => x => x.ChangedTimestamp < v)
                .WhereContainsCi(relational, query.Search, x => x.ChangedByName, x => x.Reason);
            total += await q.CountAsync();

            rows.AddRange((await q.OrderByDescending(x => x.ChangedTimestamp).ThenByDescending(x => x.Id).Take(take).ToListAsync()).Select(x =>
            {
                var to = AuditText.Enum(x.ToRule);
                var first = x.FromRule == OvertimeRuleConstants.Unknown;
                var summary = first ? $"Overtime rule set to {to}: {x.Reason}" : $"Overtime rule changed from {AuditText.Enum(x.FromRule)} to {to}: {x.Reason}";
                List<AuditChange> changes = [new AuditChange("Overtime rule", first ? null : AuditText.Enum(x.FromRule), to), new AuditChange("Reason", null, x.Reason)];
                return new Row($"rule:{x.Id}", x.ChangedTimestamp, x.ChangedByName ?? "System", null, null, AuditSourceConstants.RuleChange,
                    AuditEntityKindConstants.Assignment, x.AssignmentId, "Overtime rule", summary, changes);
            }));
        }

        // Payments entered by hand are written to audit_event (which outlives a deleted payment); only the ones a payment provider reported are read here.
        if (Wants(AuditSourceConstants.Payment, AuditEntityKindConstants.Invoice))
        {
            var q = _context.InvoicePayment.AsNoTracking()
                .Where(x => x.Source != InvoicePaymentSourceConstants.Manual)
                .WhereNotNull(query.EntityId, v => x => x.InvoiceId == v)
                .WhereNotNull(from, v => x => x.CreatedTimestamp >= v)
                .WhereNotNull(before, v => x => x.CreatedTimestamp < v)
                .WhereContainsCi(relational, query.Search, x => x.RecordedByName, x => x.Reference);
            total += await q.CountAsync();

            rows.AddRange((await q.OrderByDescending(x => x.CreatedTimestamp).ThenByDescending(x => x.Id).Take(take).ToListAsync()).Select(x =>
            {
                var reference = string.IsNullOrWhiteSpace(x.Reference) ? string.Empty : $" ({x.Reference})";
                var summary = $"Recorded a {AuditText.Money(x.Amount)} payment received {AuditText.Date(x.ReceivedDate)} by {AuditText.Enum(x.Method)}{reference}.";
                return new Row($"payment:{x.Id}", x.CreatedTimestamp, x.RecordedByName, null, null, AuditSourceConstants.Payment,
                    AuditEntityKindConstants.Invoice, x.InvoiceId, "Payment recorded", summary, []);
            }));
        }

        if (query.Source is null or AuditSourceConstants.Change)
        {
            var q = _context.AuditEvent.AsNoTracking()
                .WhereNotNull(query.EntityId is null ? query.EntityKind : null, v => x => x.EntityKind == v)
                .WhereNotNull(from, v => x => x.OccurredTimestamp >= v)
                .WhereNotNull(before, v => x => x.OccurredTimestamp < v)
                .WhereContainsCi(relational, query.Search, x => x.ActorName, x => x.Summary);

            // An assignment's trail also holds the changes made to its rate cards.
            if (query.EntityId is { } id)
                q = query.EntityKind == AuditEntityKindConstants.Assignment ? q.Where(x => x.EntityId == id || x.AssignmentId == id) : q.Where(x => x.EntityId == id);

            total += await q.CountAsync();

            rows.AddRange((await q.OrderByDescending(x => x.OccurredTimestamp).ThenByDescending(x => x.Id).Take(take).ToListAsync()).Select(x =>
                new Row($"change:{x.Id}", x.OccurredTimestamp, x.ActorName, x.ActorRole, x.IpAddress, AuditSourceConstants.Change,
                    x.EntityKind, x.EntityId, AuditText.Enum(x.Action), x.Summary, AuditRecorder.Parse(x.ChangesJson))));
        }

        return (rows.OrderByDescending(x => x.Timestamp).ThenByDescending(x => x.Id).Take(take).ToList(), total);
    }

    private static AuditEntryModel ToModel(Row row) => new()
    {
        EntryId = row.Id,
        OccurredUtc = row.Timestamp.ToLocalDateTime(),
        ActorName = row.ActorName,
        ActorRole = row.ActorRole,
        IpAddress = row.IpAddress,
        Source = row.Source,
        EntityKind = row.Kind,
        EntityId = row.EntityId,
        Action = row.Action,
        Summary = row.Summary,
        Changes = row.Changes.Select(x => new AuditChangeModel { Field = x.Field, Before = x.Before, After = x.After }).ToList(),
    };
}
