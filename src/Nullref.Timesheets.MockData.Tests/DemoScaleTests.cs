using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;

namespace Nullref.Timesheets.MockData.Tests;

/// <summary>
/// The Demo scale with twelve clinicians instead of 140: generating into the in-memory provider scans whole tables on every query, so the full
/// seed (about 3,600 timesheets) is only practical on PostgreSQL. Facilities, weeks, invoice blocks and payroll batches are the Demo ones.
/// </summary>
public sealed class DemoGeneratedData : IAsyncLifetime
{
    public ServiceProvider Provider { get; private set; } = null!;
    public MockDataSummary Summary { get; private set; } = null!;

    public async Task InitializeAsync() => (Provider, Summary) = await GeneratedData.Generate(1, MockDataScale.Demo, clinicians: 12);

    public Task DisposeAsync()
    {
        Provider.Dispose();
        return Task.CompletedTask;
    }
}

public class DemoScaleTests : IClassFixture<DemoGeneratedData>
{
    private readonly DemoGeneratedData _data;

    public DemoScaleTests(DemoGeneratedData data)
    {
        _data = data;
    }

    [Fact]
    public void Shape_IsTheDemoShape()
    {
        var s = _data.Summary;

        Assert.Equal(30, s.Facilities);
        Assert.Equal(12, s.Clinicians);
        Assert.Equal(24, s.Assignments);
        Assert.True(s.Timesheets >= 250, $"{s.Timesheets} timesheets");
        Assert.True(s.PayrollBatches >= 10, $"{s.PayrollBatches} payroll batches");
    }

    [Theory]
    [InlineData(TimesheetStatusConstants.Draft)]
    [InlineData(TimesheetStatusConstants.Submitted)]
    [InlineData(TimesheetStatusConstants.Approved)]
    [InlineData(TimesheetStatusConstants.Rejected)]
    [InlineData(TimesheetStatusConstants.Invoiced)]
    public void EveryTimesheetStatus_IsPresent(TimesheetStatusConstants status)
        => Assert.True(_data.Summary.TimesheetsByStatus.GetValueOrDefault(status) > 0, status.ToString());

    [Theory]
    [InlineData(InvoiceStatusConstants.Draft)]
    [InlineData(InvoiceStatusConstants.Issued)]
    [InlineData(InvoiceStatusConstants.Paid)]
    public void EveryInvoiceStatus_IsPresent(InvoiceStatusConstants status)
        => Assert.True(_data.Summary.InvoicesByStatus.GetValueOrDefault(status) > 0, status.ToString());

    [Fact]
    public void Invoices_RunToMoreThanThreePages()
        => Assert.True(_data.Summary.InvoicesByStatus.Values.Sum() > 75, $"{_data.Summary.InvoicesByStatus.Values.Sum()} invoices");

    [Fact]
    public async Task Facilities_CoverTheStatesWithTheirOwnOvertimeRules()
    {
        await using var db = _data.Provider.CreateScope().ServiceProvider.GetRequiredService<DataContext>();

        var states = (await db.Facility.AsNoTracking().Select(f => f.State).ToListAsync()).Distinct().ToList();

        foreach (var state in new[] { "CA", "WA", "OR", "AK", "CO", "NV", "TX", "NY", "FL" })
            Assert.Contains(state, states);
    }

    [Fact]
    public async Task EveryNameIsUnique_SoEveryEmailIs()
    {
        await using var db = _data.Provider.CreateScope().ServiceProvider.GetRequiredService<DataContext>();

        var emails = await db.AppUser.AsNoTracking().Select(u => u.Email).ToListAsync();

        Assert.Equal(emails.Count, emails.Distinct().Count());
    }
}
