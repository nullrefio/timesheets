using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Utilities;

/// <summary>Builds the weekly digest from the overview figures. Internal: not an API operation.</summary>
public interface IDigestBuilder
{
    /// <summary>The digest as a person of <paramref name="role"/> sees it, about the last full week before today.</summary>
    Task<DigestModel> Build(UserRoleConstants role);
}

/// <summary>
/// One page of the Overview: the key figures for the last full week, what is waiting on approval or invoicing, the cash expected, the five best and
/// five weakest facilities by margin over the last four weeks, and credentials about to expire. The figures are the ones <see cref="IReportSummarySource"/>
/// produces, so the digest and the Overview agree, and a role that cannot see a side of the money (bill or pay) gets neither its figures nor a zero in their place.
/// </summary>
[ScopedLifetime]
public class DigestBuilder : ServiceBase, IDigestBuilder
{
    public const int MarginWeeks = 4;
    public const int MarginRows = 5;

    private readonly IReportSummarySource _report;
    private readonly ApprovalLinkSettings _links;

    public DigestBuilder(IServiceConfiguration serviceConfiguration, IReportSummarySource report, ApprovalLinkSettings links)
        : base(serviceConfiguration)
    {
        _report = report.ThrowIfArgumentNull();
        _links = links.ThrowIfArgumentNull();
    }

    // One build per role per scope: a Monday run sends the same page to every administrator.
    private readonly Dictionary<UserRoleConstants, DigestModel> _built = [];

    public async Task<DigestModel> Build(UserRoleConstants role)
    {
        if (_built.TryGetValue(role, out var cached))
            return cached;

        return _built[role] = await BuildNew(role);
    }

    private async Task<DigestModel> BuildNew(UserRoleConstants role)
    {
        var summary = await _report.Summarize(MarginWeeks, role);

        // The last row is the week in progress; on a Monday it is empty, so the digest is about the one before it.
        var last = summary.Weeks.Count >= 2 ? summary.Weeks[^2] : summary.Weeks[^1];
        var model = new DigestModel
        {
            WeekLabel = NotificationFormat.Week(last.WeekStart.ToDateOnly()),
            MarginPeriodLabel = $"last {MarginWeeks} weeks",
            OverviewUrl = _links.WebsiteBaseUrl.TrimEnd('/') + "/",
        };

        var minutes = last.RegularMinutes + last.OvertimeMinutes + last.DoubleTimeMinutes + last.OnCallCallBackMinutes;
        model.Kpis.Add(Line("Hours worked (approved)", (minutes / 60m).ToString("N1", CultureInfo.InvariantCulture)));
        if (last.BilledAmount is { } billed)
            model.Kpis.Add(Line("Billed", NotificationFormat.Money(billed)));
        if (last.PayAmount is { } pay)
            model.Kpis.Add(Line("Clinician pay", NotificationFormat.Money(pay)));
        if (last.BilledAmount is { } b && last.PayAmount is { } p && b > 0)
            model.Kpis.Add(Line("Margin", $"{NotificationFormat.Money(b - p)} ({((b - p) / b * 100m).ToString("0.0", CultureInfo.InvariantCulture)}%)"));

        var waiting = summary.StatusTotals.FirstOrDefault(x => x.Status == TimesheetStatusConstants.Submitted)?.Count ?? 0;
        model.Kpis.Add(Line("Timesheets waiting for approval", waiting.ToString(CultureInfo.InvariantCulture)));

        if (summary.Receivables is { } receivables)
        {
            model.Kpis.Add(Line("Overdue invoices", $"{NotificationFormat.Money(receivables.Overdue.Amount)} ({receivables.Overdue.Count})"));
            if (summary.Dso?.Days is { } dso)
                model.Kpis.Add(Line("Days to get paid (DSO)", dso.ToString("0", CultureInfo.InvariantCulture)));
        }

        if (summary.RevenueAtRisk is { } risk)
        {
            foreach (var stage in risk.Stages.Where(x => x.Count > 0))
                model.RevenueAtRisk.Add(Line(Display(stage.Stage), $"{NotificationFormat.Money(stage.Amount)} ({stage.Count})"));

            if (risk.WaitingOnApproversAmount > 0)
                model.RevenueAtRisk.Add(Line("Held by facility approvers", $"{NotificationFormat.Money(risk.WaitingOnApproversAmount)} ({risk.WaitingOnApproversCount} approver{(risk.WaitingOnApproversCount == 1 ? string.Empty : "s")})"));
        }

        if (summary.CashForecast is { } cash)
        {
            // Three past buckets then three future ones, 30 days each.
            var future = cash.Buckets.Where(x => x.StartDay >= 0).OrderBy(x => x.StartDay).ToList();
            var running = 0m;
            foreach (var bucket in future)
            {
                running += bucket.OpenInvoices + bucket.ApprovedNotInvoiced + bucket.SubmittedWeighted;
                model.CashForecast.Add(Line($"Expected within {bucket.EndDay + 1} days", NotificationFormat.Money(running)));
            }

            var collected = cash.Buckets.Where(x => x.EndDay < 0).Sum(x => x.Collected);
            model.CashForecast.Add(Line("Collected in the last 90 days", NotificationFormat.Money(collected)));
        }

        if (summary.Margin is { } margin)
        {
            var rows = margin.ByFacility.Where(x => x.BilledAmount > 0).OrderByDescending(x => x.MarginAmount).ToList();
            var (top, bottom) = Split(rows);
            model.TopMargin = top.Select(Margin).ToList();
            model.BottomMargin = bottom.Select(Margin).ToList();
        }

        if (summary.CredentialsExpiring is { Count: > 0 } credentials)
        {
            if (credentials.ExpiredCount > 0)
                model.Credentials.Add(Line("Already expired", credentials.ExpiredCount.ToString(CultureInfo.InvariantCulture)));

            foreach (var item in credentials.Items.Take(MarginRows))
                model.Credentials.Add(Line($"{item.ClinicianName}: {item.CredentialType}", item.DaysLeft < 0 ? "expired" : item.DaysLeft == 0 ? "today" : $"in {item.DaysLeft} day{(item.DaysLeft == 1 ? string.Empty : "s")}"));

            if (credentials.Count > MarginRows)
                model.Credentials.Add(Line("Others expiring soon", (credentials.Count - MarginRows).ToString(CultureInfo.InvariantCulture)));
        }

        return model;
    }

    /// <summary>
    /// The best five rows (best first) and the weakest five (weakest first) of rows already sorted best to worst. A row is on one list only,
    /// so with eight rows the bottom list holds the last three.
    /// </summary>
    public static (List<T> Top, List<T> Bottom) Split<T>(IReadOnlyList<T> sortedBestFirst)
        => (sortedBestFirst.Take(MarginRows).ToList(),
            sortedBestFirst.Skip(Math.Max(MarginRows, sortedBestFirst.Count - MarginRows)).Reverse().ToList());

    /// <summary>The sentences the email carries: the figures that matter most, in words. The PDF holds the rest.</summary>
    public static (string Intro, string Preheader, string Highlights) Words(DigestModel digest)
    {
        string? Kpi(string label) => digest.Kpis.FirstOrDefault(x => x.Label == label)?.Value;

        var billed = Kpi("Billed");
        var intro = billed is null
            ? $"Here is the week of {digest.WeekLabel}: {Kpi("Hours worked (approved)")} approved hours."
            : $"Last week ({digest.WeekLabel}) {billed} was billed on {Kpi("Hours worked (approved)")} approved hours.";

        var atRisk = digest.RevenueAtRisk.FirstOrDefault(x => x.Label == "Held by facility approvers")?.Value;
        var pieces = new List<string>
        {
            $"{Kpi("Timesheets waiting for approval")} timesheet(s) are waiting for approval.",
        };
        if (Kpi("Overdue invoices") is { } overdue)
            pieces.Add($"Overdue invoices: {overdue}.");
        if (atRisk is not null)
            pieces.Add($"Held by facility approvers: {atRisk}.");
        if (digest.CashForecast.FirstOrDefault() is { } cash)
            pieces.Add($"{cash.Label}: {cash.Value}.");
        if (digest.Credentials.Count > 0)
            pieces.Add("Credentials are about to expire; the attached page lists them.");

        var preheader = billed is null ? "Your week at a glance." : $"{billed} billed last week.";
        return (intro, preheader, string.Join(" ", pieces));
    }

    private static DigestLineModel Line(string label, string value) => new() { Label = label, Value = value };

    private static DigestMarginModel Margin(ReportMarginRowModel row) => new()
    {
        Name = row.Name,
        Billed = NotificationFormat.Money(row.BilledAmount),
        Margin = NotificationFormat.Money(row.MarginAmount),
        MarginPercent = row.MarginPercent is { } percent ? percent.ToString("0.0", CultureInfo.InvariantCulture) + "%" : string.Empty,
    };

    private static string Display(Enum value)
        => value.GetType().GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name ?? value.ToString();
}
