using System.Net;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Services;
using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 37: stipend rate lines, the GSA per diem table and its refresh, and the non-taxable flag on payroll lines.</summary>
public class StipendTests
{
    private static SaveRateCardModel Card(params SaveRateLineModel[] extra) => new()
    {
        Name = "Standard",
        EffectiveFrom = new LocalDate(2026, 9, 1),
        Lines = [new() { RateType = RateTypeConstants.Regular, PayRate = 50m, BillRate = 65m }, new() { RateType = RateTypeConstants.Overtime, PayRate = 75m, BillRate = 97.5m }, .. extra],
    };

    private static async Task SetCity(Scenario s, string city, string state)
    {
        s.Facility.City = city;
        s.Facility.State = state;
        await s.Context.SaveChangesAsync();
    }

    [Fact]
    public async Task RateCard_AStipendLineNeedsADayOrWeekUnit_AndOtherLinesKeepNone()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<IRateCardService>();
        var cardId = (await service.List(s.Assignment.Id)).Single().RateCardId;

        var missing = await Assert.ThrowsAsync<RequestValidationException>(() => service.Update(s.Assignment.Id, cardId,
            Card(new SaveRateLineModel { RateType = RateTypeConstants.MealsStipend, PayRate = 60m, BillRate = 75m })));
        var saved = await service.Update(s.Assignment.Id, cardId, Card(
            new SaveRateLineModel { RateType = RateTypeConstants.MealsStipend, PayRate = 60m, BillRate = 75m, StipendUnit = StipendUnitConstants.Day },
            new SaveRateLineModel { RateType = RateTypeConstants.HousingStipend, PayRate = 700m, BillRate = 875m, StipendUnit = StipendUnitConstants.Week }));
        var regularWithUnit = await service.Update(s.Assignment.Id, cardId, Card(new SaveRateLineModel { RateType = RateTypeConstants.PerDiem, PayRate = 150m, BillRate = 190m, StipendUnit = StipendUnitConstants.Day }));

        Assert.Contains(missing.Errors!.Keys, k => k.Contains("StipendUnit"));
        Assert.Equal(StipendUnitConstants.Day, saved.Lines.Single(x => x.RateType == RateTypeConstants.MealsStipend).StipendUnit);
        Assert.Equal(StipendUnitConstants.Week, saved.Lines.Single(x => x.RateType == RateTypeConstants.HousingStipend).StipendUnit);
        Assert.Null(saved.Lines.Single(x => x.RateType == RateTypeConstants.Regular).StipendUnit);
        Assert.Equal(StipendUnitConstants.Day, regularWithUnit.Lines.Single(x => x.RateType == RateTypeConstants.PerDiem).StipendUnit);
    }

    [Fact]
    public async Task Approval_PricesTheStipend_AndPayrollMarksItNonTaxable()
    {
        using var s = await Scenario.Create();
        s.Context.RateLine.Add(new RateLine { RateCardId = s.Context.RateCard.Single().Id, RateType = RateTypeConstants.MealsStipend, PayRate = 60m, BillRate = 75m, StipendUnit = StipendUnitConstants.Day });
        await s.Context.SaveChangesAsync();

        var timesheetId = await s.ApprovedWeek();

        var line = await s.Context.CalculatedLine.AsNoTracking().SingleAsync(x => x.TimesheetId == timesheetId && x.RateType == RateTypeConstants.MealsStipend);
        Assert.Equal(5m, line.Units);
        Assert.Equal(300m, line.PayAmount);
        Assert.Equal(375m, line.BillAmount);

        s.Harness.SignInAs(s.Payroll);
        var payroll = s.Harness.Get<IPayrollBatchService>();
        var draft = await payroll.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6), PayDate = new LocalDate(2026, 10, 23) });
        var lines = (await payroll.ListLines(draft.PayrollBatchId, new PayrollBatchLineQueryModel())).Items;
        Assert.True(lines.Single(x => x.RateType == RateTypeConstants.MealsStipend).NonTaxable);
        Assert.False(lines.Single(x => x.RateType == RateTypeConstants.Regular).NonTaxable);
    }

    [Fact]
    public async Task Limit_UsesTheSnapshotForAFacilityCity_AndTheLatestYearOnFile()
    {
        using var s = await Scenario.Create();
        await SetCity(s, "Chicago", "IL");
        s.Harness.SignInAs(s.Admin);

        // 14 October 2026 is in fiscal year 2027, which the snapshot does not hold: the newest earlier year answers.
        var october = await s.Harness.Get<IGsaPerDiemService>().Limit(s.Assignment.Id, new LocalDate(2026, 10, 14));
        var july = await s.Harness.Get<IGsaPerDiemService>().Limit(s.Assignment.Id, new LocalDate(2026, 7, 14));

        Assert.Equal("Chicago", october.Locality);
        Assert.Equal(223m, october.Lodging);
        Assert.Equal(92m, october.MealsAndIncidentals);
        Assert.False(october.IsStandardRate);
        Assert.Equal(202m, july.Lodging);
        Assert.Equal(2026, july.FiscalYear);
    }

    [Fact]
    public async Task Limit_FallsBackToTheStandardRate_ForAPlaceGsaNamesNothingFor()
    {
        using var s = await Scenario.Create();
        await SetCity(s, "Springfield", "IL");
        s.Harness.SignInAs(s.Admin);

        var limit = await s.Harness.Get<IGsaPerDiemService>().Limit(s.Assignment.Id, new LocalDate(2026, 7, 14));

        Assert.True(limit.IsStandardRate);
        Assert.Equal("Standard rate", limit.Locality);
        Assert.Equal(110m, limit.Lodging);
        Assert.Equal(68m, limit.MealsAndIncidentals);
    }

    [Fact]
    public async Task Limit_ATableRowReplacesTheSnapshot_ForItsFiscalYear()
    {
        using var s = await Scenario.Create();
        await SetCity(s, "Chicago", "IL");
        s.Context.GsaPerDiem.Add(Row(2027, "IL", "Chicago", 100m, 300m));
        await s.Context.SaveChangesAsync();
        s.Harness.SignInAs(s.Admin);

        var limit = await s.Harness.Get<IGsaPerDiemService>().Limit(s.Assignment.Id, new LocalDate(2026, 10, 14));

        Assert.Equal(2027, limit.FiscalYear);
        Assert.Equal(300m, limit.Lodging);
        Assert.Equal(100m, limit.MealsAndIncidentals);
    }

    [Fact]
    public async Task Limit_IsForStaffWhoManageRates()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);

        await Assert.ThrowsAsync<ForbiddenException>(() => s.Harness.Get<IGsaPerDiemService>().Limit(s.Assignment.Id, new LocalDate(2026, 10, 14)));
    }

    [Fact]
    public void FiscalYear_RunsOctoberToSeptember()
    {
        Assert.Equal(2026, GsaRates.FiscalYearOf(new LocalDate(2026, 9, 30)));
        Assert.Equal(2027, GsaRates.FiscalYearOf(new LocalDate(2026, 10, 1)));
        Assert.Equal(2027, GsaRates.FiscalYearOf(new LocalDate(2027, 1, 15)));
    }

    [Fact]
    public void Parse_ReadsTheV2Answer_AndSkipsTheStandardRate()
    {
        const string json = """
            {"rates":[{"rate":[
              {"months":{"month":[{"number":1,"value":150},{"number":2,"value":150},{"number":3,"value":150},{"number":4,"value":160},{"number":5,"value":160},{"number":6,"value":160},{"number":7,"value":170},{"number":8,"value":170},{"number":9,"value":170},{"number":10,"value":180},{"number":11,"value":180},{"number":12,"value":150}]},
               "meals":92,"zip":null,"county":"Sacramento","city":"Sacramento","standardRate":"false"},
              {"months":{"month":[{"number":1,"value":110}]},"meals":68,"county":"","city":"Standard Rate","standardRate":"true"}],
              "state":"CA","year":2027,"isOconus":"false"}]}
            """;

        var places = GsaClient.Parse(json, "CA", 2027);

        var place = Assert.Single(places);
        Assert.Equal("Sacramento", place.Locality);
        Assert.Equal(92m, place.MealsAndIncidentals);
        Assert.Equal(180m, place.LodgingFor(10));
        Assert.Equal(150m, place.LodgingFor(1));
    }

    [Fact]
    public async Task Client_AsksForTheCityWithTheKeyInTheHeader()
    {
        var handler = new RecordingHandler("""{"rates":[]}""");
        var client = new GsaClient(new GsaSettings { ApiKey = "secret-key" }, new SingleClientFactory(handler));

        var places = await client.Fetch("St. Mary's-Bay", "ak", 2027);

        Assert.Empty(places);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://api.gsa.gov/travel/perdiem/v2/rates/city/st%20mary%20s%20bay/state/AK/year/2027", request.RequestUri!.AbsoluteUri);
        Assert.Equal("secret-key", request.Headers.GetValues("x-api-key").Single());
    }

    [Fact]
    public async Task Client_AFailureAnswerIsAnError()
    {
        var client = new GsaClient(new GsaSettings { ApiKey = "k" }, new SingleClientFactory(new RecordingHandler("{}", HttpStatusCode.Forbidden)));

        await Assert.ThrowsAsync<HttpRequestException>(() => client.Fetch("Chicago", "IL", 2027));
    }

    [Fact]
    public async Task Refresh_StoresTheFacilityCities_ForThisYearAndNext_AndASecondRunChangesNothing()
    {
        var fake = new FakeGsaClient();
        using var s = await Scenario.Create(configure: services => services.AddScoped<IGsaClient>(_ => fake));
        await SetCity(s, "Chicago", "IL");
        s.OtherFacility.City = "Boston";
        s.OtherFacility.State = "MA";
        await s.Context.SaveChangesAsync();
        fake.Answers[("Chicago", "IL", 2027)] = [Rates(2027, "IL", "Chicago", 95m, 230m), Rates(2027, "IL", "Evanston", 90m, 200m)];
        fake.Answers[("Chicago", "IL", 2028)] = [Rates(2028, "IL", "Chicago", 98m, 240m)];
        fake.Failures.Add(("Boston", "MA"));

        var refresher = s.Harness.Get<IGsaRefresher>();
        var first = await refresher.Refresh();
        var second = await refresher.Refresh();

        var rows = await s.Context.GsaPerDiem.AsNoTracking().OrderBy(x => x.FiscalYear).ToListAsync();
        Assert.Equal(2, first);
        Assert.Equal(0, second);
        Assert.Equal(["Chicago", "Chicago"], rows.Select(x => x.Locality));
        Assert.Equal([2027, 2028], rows.Select(x => x.FiscalYear));
        Assert.Equal(230m, rows[0].LodgingOct);
        Assert.Equal(95m, rows[0].MealsAndIncidentals);
    }

    [Fact]
    public async Task RefreshJob_DoesNothingWithoutAKey_AndRefreshesWithOne()
    {
        var refresher = new CountingRefresher();
        using var s = await Scenario.Create();
        var configuration = s.Harness.Get<IServiceConfiguration>();

        await new GsaRefreshJob(configuration, refresher, new GsaSettings()).Process();
        Assert.Equal(0, refresher.Calls);

        await new GsaRefreshJob(configuration, refresher, new GsaSettings { ApiKey = "k" }).Process();
        Assert.Equal(1, refresher.Calls);
    }

    private static GsaPerDiem Row(int year, string state, string locality, decimal meals, decimal lodging) => new()
    {
        FiscalYear = year, State = state, Locality = locality, MealsAndIncidentals = meals,
        LodgingJan = lodging, LodgingFeb = lodging, LodgingMar = lodging, LodgingApr = lodging, LodgingMay = lodging, LodgingJun = lodging,
        LodgingJul = lodging, LodgingAug = lodging, LodgingSep = lodging, LodgingOct = lodging, LodgingNov = lodging, LodgingDec = lodging,
    };

    private static GsaRates Rates(int year, string state, string locality, decimal meals, decimal lodging)
        => new(year, state, locality, null, meals, Enumerable.Repeat(lodging, 12).ToList());

    private sealed class FakeGsaClient : IGsaClient
    {
        public Dictionary<(string City, string State, int Year), IReadOnlyList<GsaRates>> Answers { get; } = [];
        public HashSet<(string City, string State)> Failures { get; } = [];

        public Task<IReadOnlyList<GsaRates>> Fetch(string city, string state, int fiscalYear, CancellationToken cancellationToken = default)
        {
            if (Failures.Contains((city, state)))
                throw new HttpRequestException("GSA is down");
            return Task.FromResult(Answers.GetValueOrDefault((city, state, fiscalYear)) ?? []);
        }
    }

    private sealed class CountingRefresher : IGsaRefresher
    {
        public int Calls { get; private set; }

        public Task<int> Refresh(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(0);
        }
    }

    private sealed class RecordingHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
