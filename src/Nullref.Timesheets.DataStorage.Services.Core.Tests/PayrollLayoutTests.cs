using System.Text;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The payroll layouts (Step 41): fixed batches written to exact text, the refusals that name names, and the export flow.</summary>
public class PayrollLayoutTests
{
    private static readonly Guid BatchId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static T WithId<T>(T entity, Guid id) where T : class
    {
        typeof(T).GetProperty("Id")!.SetValue(entity, id);
        return entity;
    }

    private static Clinician Person(string first, string last, WorkerTypeConstants type, string? file, int n)
        => WithId(new Clinician { FirstName = first, LastName = last, WorkerType = type, PayrollFileNumber = file }, new Guid($"0000000{n}-0000-0000-0000-000000000000"));

    private static PayrollBatchLine Line(Clinician c, int order, PayrollLineKindConstants kind, RateTypeConstants? rate, int minutes, decimal payRate, decimal amount,
        string description, Guid? expense = null, Guid? timesheet = null, bool nonTaxable = false, decimal units = 0)
        => new()
        {
            SortOrder = order, Kind = kind, ClinicianId = c.Id, RateType = rate, Minutes = minutes, PayRate = payRate, Amount = amount, Description = description,
            ExpenseId = expense, TimesheetId = timesheet, NonTaxable = nonTaxable, Units = units, AssignmentId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"),
        };

    private static readonly Guid TimesheetA = Guid.Parse("22222222-0000-0000-0000-000000000001");
    private static readonly Guid ExpenseA = Guid.Parse("33333333-0000-0000-0000-000000000001");

    private static PayrollExportSettings Settings(string company = "NRF", string prefix = "TS", Dictionary<string, string>? codes = null)
        => new(company, prefix, string.Empty, string.Empty,
            codes ?? PayrollExportDefaults.Codes.ToDictionary(x => x.Key, x => x.DefaultCode));

    private static PayrollExportContext Context(IEnumerable<Clinician> people, IEnumerable<PayrollBatchLine> lines, PayrollExportSettings? settings = null)
    {
        var batch = WithId(new PayrollBatch { PeriodStart = new DateOnly(2026, 10, 5), PeriodEnd = new DateOnly(2026, 10, 18), PayDate = new DateOnly(2026, 10, 23) }, BatchId);
        return new PayrollExportContext(
            batch,
            lines.OrderBy(x => x.SortOrder).ToList(),
            people.ToDictionary(x => x.Id),
            new Dictionary<Guid, DateOnly> { [TimesheetA] = new DateOnly(2026, 10, 5) },
            new Dictionary<Guid, ExpenseTypeConstants> { [ExpenseA] = ExpenseTypeConstants.Mileage },
            new Dictionary<Guid, string> { [Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001")] = "ICU RN at Lakeside" },
            settings ?? Settings());
    }

    private static string Text(PayrollExportTable table) => Encoding.UTF8.GetString(table.ToCsv()).TrimStart('﻿');

    private static readonly Clinician Alice = Person("Alice", "Adams", WorkerTypeConstants.W2, "1001", 1);
    private static readonly Clinician Bob = Person("Bob", "Brown", WorkerTypeConstants.W2, "1002", 2);
    private static readonly Clinician Carl = Person("Carl", "Cole", WorkerTypeConstants.Contractor1099, null, 3);

    private static List<PayrollBatchLine> MixedLines() =>
    [
        Line(Alice, 0, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 2400, 50m, 2000m, "Alice, regular", timesheet: TimesheetA),
        Line(Alice, 1, PayrollLineKindConstants.Time, RateTypeConstants.Overtime, 300, 75m, 375m, "Alice, overtime", timesheet: TimesheetA),
        Line(Alice, 2, PayrollLineKindConstants.Time, RateTypeConstants.Holiday, 480, 75m, 600m, "Alice, holiday", timesheet: TimesheetA),
        Line(Alice, 3, PayrollLineKindConstants.Expense, null, 0, 0m, 12.34m, "Alice, mileage", expense: ExpenseA, timesheet: TimesheetA),
        Line(Bob, 4, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 2160, 45m, 1620m, "Bob, regular"),
        Line(Bob, 5, PayrollLineKindConstants.Time, RateTypeConstants.DoubleTime, 120, 90m, 180m, "Bob, double time"),
        Line(Bob, 6, PayrollLineKindConstants.Time, RateTypeConstants.FlatShift, 0, 100m, 100m, "Bob, flat shift", units: 1),
        Line(Bob, 7, PayrollLineKindConstants.Time, RateTypeConstants.HousingStipend, 0, 150m, 150m, "Bob, housing", nonTaxable: true, units: 1),
        Line(Carl, 8, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 1200, 60m, 1200m, "Carl, regular", timesheet: TimesheetA),
        Line(Carl, 9, PayrollLineKindConstants.Expense, null, 0, 0m, 20m, "Carl, mileage", expense: ExpenseA, timesheet: TimesheetA),
    ];

    [Fact]
    public void AdpWorkforceNow_WritesOneRowPerEmployee_WithCodedHoursAndEarnings_AndLeavesContractorsOut()
    {
        var table = new AdpWorkforceNowLayout().Build(Context([Alice, Bob, Carl], MixedLines()));

        Assert.Empty(table.Problems);
        Assert.Equal("PRNRFEPI.csv", table.FileName);
        Assert.Equal(
            "Co Code,Batch ID,File #,Employee Name,Temp Rate,Reg Hours,O/T Hours,Hours 3 Code,Hours 3 Amount,Hours 4 Code,Hours 4 Amount,Earnings 3 Code,Earnings 3 Amount,Earnings 4 Code,Earnings 4 Amount,Earnings 5 Code,Earnings 5 Amount\r\n"
            + "NRF,TS1018,1001,\"Adams, Alice\",50.00,40.00,5.00,HOL,8.00,,,MIL,12.34,,,,\r\n"
            + "NRF,TS1018,1002,\"Brown, Bob\",45.00,36.00,,DT,2.00,,,FLS,100.00,HSG,150.00,,\r\n",
            Text(table));
        Assert.Single(table.Warnings);
        Assert.Contains("Cole, Carl", table.Warnings[0]);
        Assert.Contains("2 lines", table.Warnings[0]);
    }

    [Fact]
    public void AdpWorkforceNow_PadsATwoCharacterCompanyCode_AndCreditsAreNegative()
    {
        var lines = new List<PayrollBatchLine>
        {
            Line(Alice, 0, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 2400, 50m, 2000m, "regular"),
            Line(Alice, 1, PayrollLineKindConstants.Adjustment, RateTypeConstants.Regular, -90, 50m, -75m, "credit"),
        };

        var table = new AdpWorkforceNowLayout().Build(Context([Alice], lines, Settings(company: "ab")));

        Assert.Equal("PRAB_EPI.csv", table.FileName);
        Assert.Contains("AB,TS1018,1001,\"Adams, Alice\",50.00,38.50,", Text(table));
    }

    [Fact]
    public void AdpWorkforceNow_RefusesByName_WhenAFileNumberACodeOrTheCompanyIsMissing()
    {
        var noNumber = Person("Dana", "Dunn", WorkerTypeConstants.W2, null, 4);
        var codes = PayrollExportDefaults.Codes.ToDictionary(x => x.Key, x => x.DefaultCode);
        codes["Rate:Holiday"] = string.Empty;
        var lines = new List<PayrollBatchLine>
        {
            Line(Alice, 0, PayrollLineKindConstants.Time, RateTypeConstants.Holiday, 480, 75m, 600m, "holiday"),
            Line(noNumber, 1, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 600, 50m, 500m, "regular"),
        };

        var table = new AdpWorkforceNowLayout().Build(Context([Alice, noNumber], lines, Settings(company: "", codes: codes)));

        Assert.False(table.CanExport);
        Assert.Contains(table.Problems, x => x.Contains("company code"));
        Assert.Contains(table.Problems, x => x.Contains("No ADP file number for: Dunn, Dana"));
        Assert.Contains(table.Problems, x => x.Contains("No ADP code for: Holiday hours"));
    }

    [Fact]
    public void AdpWorkforceNow_ContinuesOnASecondRow_WhenAClinicianHasMoreCodesThanTheFileHolds()
    {
        var lines = new List<PayrollBatchLine>
        {
            Line(Alice, 0, PayrollLineKindConstants.Time, RateTypeConstants.Holiday, 60, 75m, 75m, "h"),
            Line(Alice, 1, PayrollLineKindConstants.Time, RateTypeConstants.OnCall, 60, 10m, 10m, "o"),
            Line(Alice, 2, PayrollLineKindConstants.Time, RateTypeConstants.CallBack, 60, 90m, 90m, "c"),
        };

        var table = new AdpWorkforceNowLayout().Build(Context([Alice], lines));

        Assert.Empty(table.Problems);
        Assert.Equal(
            "NRF,TS1018,1001,\"Adams, Alice\",,,,CALL,1.00,HOL,1.00,,,,,,\r\n"
            + "NRF,TS1018,1001,\"Adams, Alice\",,,,ONC,1.00,,,,,,,,\r\n",
            string.Join(string.Empty, Text(table).Split("\r\n").Skip(1).Where(x => x.Length > 0).Select(x => x + "\r\n")));
        Assert.Contains(table.Warnings, x => x.Contains("Adams, Alice takes 2 rows"));
    }

    [Fact]
    public void AdpWorkforceNow_WithOnlyContractors_HasNothingToWrite()
    {
        var table = new AdpWorkforceNowLayout().Build(Context([Carl], MixedLines().Where(x => x.ClinicianId == Carl.Id)));

        Assert.Contains(table.Problems, x => x.Contains("no W-2 lines"));
    }

    [Fact]
    public void AdpWorkforceNow_LeavesTheRateBlank_WhenRegularRatesDiffer()
    {
        var lines = new List<PayrollBatchLine>
        {
            Line(Alice, 0, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 600, 50m, 500m, "a"),
            Line(Alice, 1, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 600, 55m, 550m, "b"),
        };

        var table = new AdpWorkforceNowLayout().Build(Context([Alice], lines));

        Assert.Contains("\"Adams, Alice\",,20.00,", Text(table));
        Assert.Contains(table.Warnings, x => x.Contains("more than one regular pay rate"));
    }

    [Fact]
    public void ContractorPayments_WritesOneBillPerContractor_WithAMemoOfTheWeekAndAssignment()
    {
        var table = new ContractorPaymentsLayout().Build(Context([Alice, Bob, Carl], MixedLines()));

        Assert.Empty(table.Problems);
        Assert.Equal("contractor-bills-20261005-20261018.csv", table.FileName);
        Assert.Equal(
            "BillNo,Vendor,BillDate,DueDate,Memo,Account,LineDescription,LineAmount\r\n"
            + "TS-20261018-001,Carl Cole,2026-10-23,2026-10-23,Week of 2026-10-05; ICU RN at Lakeside,Contract Labor,\"Carl, regular\",1200.00\r\n"
            + "TS-20261018-001,Carl Cole,2026-10-23,2026-10-23,Week of 2026-10-05; ICU RN at Lakeside,Reimbursed Expenses,\"Carl, mileage\",20.00\r\n",
            Text(table));
        Assert.Contains(table.Warnings, x => x.Contains("W-2"));
    }

    [Fact]
    public void ContractorPayments_UsesTheAccountsStaffSet()
    {
        var settings = new PayrollExportSettings("", "ACME", "Subcontractors", "Travel Costs", new Dictionary<string, string>());

        var text = Text(new ContractorPaymentsLayout().Build(Context([Carl], MixedLines().Where(x => x.ClinicianId == Carl.Id), settings)));

        Assert.Contains("ACME-20261018-001", text);
        Assert.Contains(",Subcontractors,", text);
        Assert.Contains(",Travel Costs,", text);
    }

    [Fact]
    public void Generic_KeepsItsColumns_AndCoversEveryone()
    {
        var table = new GenericPayrollLayout().Build(Context([Alice, Bob, Carl], MixedLines()));

        Assert.Equal(10, table.Rows.Count);
        Assert.StartsWith(
            "batch_id,period_start,period_end,pay_date,clinician_id,last_name,first_name,worker_type,line_kind,week_start,description,rate_type,minutes,hours,units,pay_rate,gross_amount,non_taxable\r\n"
            + "11111111-1111-1111-1111-111111111111,2026-10-05,2026-10-18,2026-10-23,00000001-0000-0000-0000-000000000000,Adams,Alice,W2,Time,2026-10-05,\"Alice, regular\",Regular,2400,40.0000,0.0000,50.00,2000.00,false\r\n",
            Text(table));
    }

    [Theory]
    [InlineData(PayrollExportLayouts.Generic)]
    [InlineData(PayrollExportLayouts.AdpWorkforceNow)]
    [InlineData(PayrollExportLayouts.ContractorPayments)]
    public void EveryLayout_NeutralisesTextThatASpreadsheetWouldRunAsAFormula(string key)
    {
        var worker = key == PayrollExportLayouts.ContractorPayments ? WorkerTypeConstants.Contractor1099 : WorkerTypeConstants.W2;
        var evil = Person("=cmd|' /C calc'!A0", "@Attacker", worker, "+99", 5);
        var lines = new List<PayrollBatchLine> { Line(evil, 0, PayrollLineKindConstants.Time, RateTypeConstants.Regular, 60, 50m, -50m, "-2+3") };

        var table = PayrollExportLayouts.Find(key)!.Build(Context([evil], lines));
        var cells = table.Rows.SelectMany(x => x).ToList();

        Assert.DoesNotContain(cells, c => c.Length > 0 && "=+@\t\r".Contains(c[0]));
        Assert.DoesNotContain(cells.Where(c => c.StartsWith('-')), c => !decimal.TryParse(c, out _));
    }

    // ---- through the service -----------------------------------------------------------------------------------

    private static CreatePayrollBatchModel Period() => new() { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) };

    [Fact]
    public async Task Preview_ShowsTheFirstRows_AndWhatStopsTheExport()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var batches = s.Harness.Get<IPayrollBatchService>();
        var draft = await batches.CreateDraft(Period());

        var preview = await batches.GetPreview(draft.PayrollBatchId, PayrollExportLayouts.AdpWorkforceNow);

        Assert.Equal(17, preview.Columns.Count);
        Assert.Contains(preview.Problems, x => x.Contains("company code"));
        Assert.Contains(preview.Problems, x => x.Contains("Nurse, Casey"));
        Assert.Equal(1, preview.TotalRows);
        Assert.Equal("PR___EPI.csv", preview.FileName);
    }

    [Fact]
    public async Task ExportInAnotherLayout_NeedsTheSettings_ThenLocksTheBatchAndNamesTheFile()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var batches = s.Harness.Get<IPayrollBatchService>();
        var draft = await batches.CreateDraft(Period());

        var refused = await Assert.ThrowsAsync<RequestValidationException>(() => batches.Export(draft.PayrollBatchId, PayrollExportLayouts.AdpWorkforceNow));
        Assert.Contains("company code", string.Join(" ", refused.Errors!.Values.SelectMany(v => v).Select(v => v.Message)));
        Assert.Equal(PayrollBatchStatusConstants.Draft, (await s.Context.PayrollBatch.AsNoTracking().SingleAsync()).Status);
        Assert.Null((await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).PayrollBatchId);

        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IClinicianService>().Update(s.Clinician.Id, new SaveClinicianModel
        {
            AppUserId = s.Clinician.AppUserId, FirstName = s.Clinician.FirstName, LastName = s.Clinician.LastName, Email = s.Clinician.Email,
            WorkerType = WorkerTypeConstants.W2, IsActive = true, PayrollFileNumber = " 4471 ",
        });
        s.Harness.SignInAs(s.Payroll);
        await s.Harness.Get<IPayrollExportSettingService>().Save(new SavePayrollExportSettingModel { CompanyCode = "nr1", BatchIdPrefix = "ts" });

        var exported = await batches.Export(draft.PayrollBatchId, PayrollExportLayouts.AdpWorkforceNow);
        var csv = await batches.GetCsv(draft.PayrollBatchId, PayrollExportLayouts.AdpWorkforceNow);

        Assert.Equal("PRNR1EPI.csv", exported.ExportFileName);
        Assert.Equal("PRNR1EPI.csv", csv.FileName);
        Assert.Contains("NR1,TS1011,4471,\"Nurse, Casey\",50.00,40.00,", Encoding.UTF8.GetString(csv.Content));
        Assert.Equal(draft.PayrollBatchId, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).PayrollBatchId);
    }

    [Fact]
    public async Task AnUnknownLayout_IsRefused_AndTheLayoutListNamesThemAll()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var batches = s.Harness.Get<IPayrollBatchService>();
        var draft = await batches.CreateDraft(Period());

        await Assert.ThrowsAsync<RequestValidationException>(() => batches.GetPreview(draft.PayrollBatchId, "Paychex"));
        Assert.Equal(["Generic", "AdpWorkforceNow", "ContractorPayments"], (await batches.ListLayouts()).Select(x => x.Key));
    }

    [Fact]
    public async Task TheSettings_StartWithBuiltInCodes_AndKeepWhatStaffSave()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Payroll);
        var service = s.Harness.Get<IPayrollExportSettingService>();

        var first = await service.Get();
        Assert.Equal("HOL", first.Codes.Single(x => x.Key == "Rate:Holiday").Code);
        Assert.Equal(string.Empty, first.CompanyCode);

        var saved = await service.Save(new SavePayrollExportSettingModel
        {
            CompanyCode = "ab", Codes = [new SavePayrollCodeModel { Key = "Rate:Holiday", Code = "hd" }, new SavePayrollCodeModel { Key = "Expense:Mileage", Code = "" }],
        });

        Assert.Equal("AB", saved.CompanyCode);
        Assert.Equal("HD", saved.Codes.Single(x => x.Key == "Rate:Holiday").Code);
        Assert.Equal("HOL", saved.Codes.Single(x => x.Key == "Rate:Holiday").DefaultCode);
        Assert.Equal(string.Empty, saved.Codes.Single(x => x.Key == "Expense:Mileage").Code);
        Assert.Equal("DT", saved.Codes.Single(x => x.Key == "Rate:DoubleTime").Code);

        await Assert.ThrowsAsync<RequestValidationException>(() => service.Save(new SavePayrollExportSettingModel { Codes = [new SavePayrollCodeModel { Key = "Rate:Nonsense", Code = "X" }] }));
        Assert.Throws<RequestValidationException>(() => new SavePayrollExportSettingModel { CompanyCode = "TOOLONG" }.Validate());
    }

    [Fact]
    public async Task OnlyPayrollManageCanSaveTheSettings_AndAFileNumberBelongsToOneClinician()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Approver);
        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IPayrollExportSettingService>().Save(new SavePayrollExportSettingModel()));

        s.Harness.SignInAs(s.Admin);
        var clinicians = s.Harness.Get<IClinicianService>();
        var model = new SaveClinicianModel { FirstName = "Other", LastName = "Person", WorkerType = WorkerTypeConstants.W2, IsActive = true, PayrollFileNumber = "A-1" };
        await clinicians.Create(model);

        await Assert.ThrowsAsync<RequestValidationException>(() => clinicians.Create(new SaveClinicianModel
        {
            FirstName = "Third", LastName = "Person", WorkerType = WorkerTypeConstants.W2, IsActive = true, PayrollFileNumber = "A-1",
        }));
    }
}
