using Nullref.Common.ModelBases;
using Nullref.Timesheets.DataStorage.Services.Core;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.MockData;

public sealed class MockDataOptions
{
    /// <summary>Seeds every random choice: the same seed on the same day gives the same data.</summary>
    public int Seed { get; set; } = 20260101;

    /// <summary>How much data to generate. <see cref="MockDataScale.Small"/> is the original shape the charts and most tests are built around.</summary>
    public MockDataScale Scale { get; set; } = MockDataScale.Small;

    /// <summary>Called with a short line at the start of each phase (the harness prints them; a Demo run takes a while).</summary>
    public Action<string>? Progress { get; set; }

    /// <summary>
    /// Overrides the number of clinicians the scale would create (five in seven are W-2). Everything else about the scale stays: the facilities,
    /// the weeks, the invoice and payroll blocks. For tests and quick runs: the full Demo seed is several thousand timesheets.
    /// </summary>
    public int? ClinicianCount { get; set; }
}

public enum MockDataScale
{
    /// <summary>10 facilities, 28 clinicians, 40 assignments, 12 weeks.</summary>
    Small = 0,

    /// <summary>30 facilities in 19 states, 140 clinicians, 180 assignments, 26 weeks: enough rows that every list pages.</summary>
    Demo = 1,
}

/// <summary>
/// Clears the database, then fills it with
/// status, issued / paid / void invoices and two exported payroll batches. Everything goes through the real services as the
/// person who would do it, so calculated lines, invoice numbers and payroll lines are the engine's, not hand-written.
/// All dates are relative to the clock's today, so the data is always "the last twelve weeks".
/// </summary>
public sealed class MockDataGenerator
{
    /// <summary>The one password every generated account uses (documented in the harness and the website's README).</summary>
    public const string DemoPassword = "Demo-pass-2026";

    private int Weeks = 12;

    private readonly IServiceProvider _root;

    public MockDataGenerator(IServiceProvider root)
    {
        _root = root;
    }

    private sealed record Person(AppUser User);

    private sealed class FacilityInfo
    {
        public Guid Id;
        public FacilityModel Model = null!;
        public MockDataCatalog.FacilitySeed Seed = null!;
        public AppUser Approver = null!;
        public int Index;
        public bool IsCalifornia => Seed.State == "CA";
        public DayOfWeekConstants WeekStart => Seed.WeekStart;
    }

    private sealed class AssignmentInfo
    {
        public Guid Id;
        public int Index;
        public FacilityInfo Facility = null!;
        public ClinicianInfo Clinician = null!;
        public LocalDate Start, End;
        public OvertimeRuleConstants Rule;
    }

    private sealed class ClinicianInfo
    {
        public Guid Id;
        public AppUser User = null!;
        public WorkerTypeConstants Type;
        public string Name = string.Empty;
    }

    private sealed class SheetInfo
    {
        public Guid Id;
        public AssignmentInfo Assignment = null!;
        public int WeeksAgo;
        public LocalDate WeekStart;
        public TimesheetStatusConstants Target;
    }

    /// <summary>Empties every table (not the migrations history) so each run starts from a fresh database.</summary>
    private static async Task ClearAll(DataContext context)
    {
        if (!context.Database.IsRelational())
        {
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
            return;
        }

        var tables = context.Model.GetEntityTypes()
            .Select(x => (Table: x.GetTableName(), Schema: x.GetSchema()))
            .Where(x => !string.IsNullOrEmpty(x.Table) && x.Table != "__EFMigrationsHistory")
            .Distinct()
            .Select(x => x.Schema is null ? $"\"{x.Table}\"" : $"\"{x.Schema}\".\"{x.Table}\"")
            .ToList();
        if (tables.Count == 0) return;
#pragma warning disable EF1002
        await context.Database.ExecuteSqlRawAsync($"TRUNCATE TABLE {string.Join(", ", tables)} RESTART IDENTITY CASCADE");
#pragma warning restore EF1002
        context.ChangeTracker.Clear();
    }

    public async Task<MockDataSummary> Generate(MockDataOptions? options = null)    {
        options ??= new MockDataOptions();
        using var scope = _root.CreateScope();
        var sp = scope.ServiceProvider;
        var context = sp.GetRequiredService<DataContext>();
        await ClearAll(context);

        var demo = options.Scale == MockDataScale.Demo;
        Weeks = demo ? 26 : 12;
        var facilityCount = demo ? MockDataCatalog.Facilities.Length : 10;
        var clinicianCount = options.ClinicianCount ?? (demo ? 140 : 28);
        var w2Count = clinicianCount * 5 / 7;
        var rotatingCount = Math.Min(clinicianCount, demo ? 40 : 12);
        var progress = options.Progress ?? (_ => { });
        var random = new Random(options.Seed);
        var today = LocalDate.FromDateTime(sp.GetRequiredService<IDateService>().CurrentDate);
        var userContext = sp.GetRequiredService<UserContextModel>();
        void As(AppUser user) => userContext.UserId = user.Id;

        var summary = new MockDataSummary { Password = DemoPassword };
        var holidays = UsHolidays(today, Weeks).Select(x => x.Date).ToHashSet();

        // ---- accounts -------------------------------------------------------------------------------------------------
        var hash = PasswordHasher.Hash(DemoPassword);
        var now = sp.GetRequiredService<IDateService>().CurrentDate;
        AppUser NewUser(UserRoleConstants role, string email, string name, int? phoneIndex = null, bool textConsent = true)
        {
            var user = new AppUser { Email = email, DisplayName = name, Role = role, IsActive = true, PasswordHash = hash };
            if (phoneIndex is { } number)
            {
                // 555-0100 to 555-0199 are the numbers reserved for fiction, so no seeded person can be texted for real.
                user.PhoneE164 = $"+1202555{100 + number:D4}";
                if (textConsent)
                {
                    user.SmsOptInTimestamp = DateTime.SpecifyKind(now, DateTimeKind.Utc);
                    user.SmsConsentText = NotificationDefaults.SmsConsentText;
                }
            }

            context.AppUser.Add(user);
            return user;
        }

        var admin = NewUser(UserRoleConstants.Admin, "admin@example.test", "Alex Admin");
        var billing = NewUser(UserRoleConstants.Billing, "billing@example.test", "Bailey Billing");
        var payroll = NewUser(UserRoleConstants.Payroll, "payroll@example.test", "Pat Payroll");

        // The weekly digest goes to administrators by default; billing opts in so the demo has both kinds of recipient.
        context.NotificationPreference.Add(new NotificationPreference { AppUserId = billing.Id, Kind = NotificationKindConstants.WeeklyDigest, EmailOn = true });
        var accountManagers = new[]
        {
            NewUser(UserRoleConstants.AccountManager, "accountmanager1@example.test", "Avery Accounts"),
            NewUser(UserRoleConstants.AccountManager, "accountmanager2@example.test", "Sam Manager"),
            NewUser(UserRoleConstants.AccountManager, "accountmanager3@example.test", "Riley Relationship"),
        };
        summary.Accounts.AddRange([admin.Email, billing.Email, payroll.Email, accountManagers[0].Email, "approver1@example.test (one per facility)", "<first>.<last>@example.test (clinicians)"]);

        progress("accounts");
        // ---- facilities -------------------------------------------------------------------------------------------------
        var facilities = new List<FacilityInfo>();
        var facilityService = sp.GetRequiredService<IFacilityService>();
        As(admin);
        await context.SaveChangesAsync();

        // ---- account states: two people invited who have not chosen a password, one locked account, a recent reset request ----
        var userService = sp.GetRequiredService<IUserService>();
        await userService.Create(new CreateUserModel { Email = "invited.staff@example.test", DisplayName = "Jamie Invitee", Role = UserRoleConstants.Billing });
        await userService.Create(new CreateUserModel { Email = "invited.approver@example.test", DisplayName = "Morgan Newapprover", Role = UserRoleConstants.Approver });
        var locked = NewUser(UserRoleConstants.Viewer, "locked.viewer@example.test", "Lee Locked");
        locked.LockedUntilTimestamp = DateTime.SpecifyKind(now, DateTimeKind.Utc).AddDays(7);
        await context.SaveChangesAsync();
        await sp.GetRequiredService<IAccountService>().RequestPasswordReset(new RequestPasswordResetModel { Email = billing.Email });
        for (var i = 0; i < facilityCount; i++)
        {
            var seed = MockDataCatalog.Facilities[i];
            var approver = NewUser(UserRoleConstants.Approver, $"approver{i + 1}@example.test", $"Approver {seed.City}", 200 + i);
            await context.SaveChangesAsync();
            var created = await facilityService.Create(new SaveFacilityModel
            {
                Name = seed.Name,
                TimeZoneId = seed.TimeZoneId,
                WeekStartDay = seed.WeekStart,
                City = seed.City,
                State = seed.State,
                PostalCode = seed.PostalCode,
                AddressLine1 = $"{100 + i * 17} Main Street",
                PaymentTermsDays = seed.PaymentTermsDays,
                DefaultBreakMinutes = i % 3 == 0 ? 45 : 30,
                Latitude = MockDataCatalog.CoordinatesOf(seed.City).Latitude,
                Longitude = MockDataCatalog.CoordinatesOf(seed.City).Longitude,
                GeofenceMeters = i % 4 == 3 ? 500 : 300,
                ApproverAttestation = i % 2 == 0,
                SmsReplyApproval = i % 3 == 1,
                BillingContactName = $"Accounts Payable, {seed.City}",
                BillingContactEmail = $"ap{i + 1}@example.test",
            });
            // Every third facility copies a second person on its invoices; every fifth also has a separate contact who gets her own email.
            if (i % 3 == 0)
                context.FacilityBillingContact.Add(new Nullref.Timesheets.DataStorage.Entity.FacilityBillingContact { FacilityId = created.FacilityId, Name = $"Controller, {seed.City}", Email = $"controller{i + 1}@example.test", IsCc = true });
            if (i % 5 == 0)
                context.FacilityBillingContact.Add(new Nullref.Timesheets.DataStorage.Entity.FacilityBillingContact { FacilityId = created.FacilityId, Name = $"Purchasing, {seed.City}", Email = $"purchasing{i + 1}@example.test", IsCc = false });
            await context.SaveChangesAsync();
            await facilityService.AddApprover(created.FacilityId, new AddFacilityApproverModel { AppUserId = approver.Id });
            if (i % 2 == 1)
            {
                // A backup approver: asked only after the primary has not answered for four days.
                var backup = NewUser(UserRoleConstants.Approver, $"backup{i + 1}@example.test", $"Backup {seed.City}", 300 + i);
                await context.SaveChangesAsync();
                await facilityService.AddApprover(created.FacilityId, new AddFacilityApproverModel { AppUserId = backup.Id, IsBackup = true });
                summary.BackupApprovers++;
            }
            foreach (var (date, name) in UsHolidays(today, Weeks))
                await facilityService.AddHoliday(created.FacilityId, new SaveHolidayModel { Date = date, Name = name });
            facilities.Add(new FacilityInfo { Id = created.FacilityId, Model = created, Seed = seed, Approver = approver, Index = i });
        }
        // The first approver is out of office next week, covered by the second.
        if (facilities.Count > 1)
        {
            context.ApproverDelegation.Add(new ApproverDelegation
            {
                FromUserId = facilities[0].Approver.Id,
                ToUserId = facilities[1].Approver.Id,
                StartDate = DateOnly.FromDateTime(today.PlusDays(7).ToDateTimeUnspecified()),
                EndDate = DateOnly.FromDateTime(today.PlusDays(11).ToDateTimeUnspecified()),
            });
            await context.SaveChangesAsync();
            summary.Delegations++;
        }
        summary.Facilities = facilities.Count;
        summary.TimeZones = facilities.Select(x => x.Seed.TimeZoneId).Distinct().Count();

        progress("clinicians");
        // ---- clinicians (20 W-2 hourly, 8 1099 locums physicians) -------------------------------------------------------
        var clinicianService = sp.GetRequiredService<IClinicianService>();
        var clinicians = new List<ClinicianInfo>();
        for (var i = 0; i < clinicianCount; i++)
        {
            var type = i < w2Count ? WorkerTypeConstants.W2 : WorkerTypeConstants.Contractor1099;
            var first = MockDataCatalog.FirstNames[i % MockDataCatalog.FirstNames.Length];
            var last = MockDataCatalog.LastNames[(i * 5 + 3 + i / MockDataCatalog.FirstNames.Length * 11) % MockDataCatalog.LastNames.Length];
            var email = $"{first}.{last}@example.test".ToLowerInvariant();
            var user = NewUser(UserRoleConstants.Clinician, email, $"{first} {last}", i, textConsent: i % 5 != 4);
            await context.SaveChangesAsync();
            var model = await clinicianService.Create(new SaveClinicianModel
            {
                AppUserId = user.Id,
                FirstName = first,
                LastName = last,
                Email = email,
                WorkerType = type,
                Phone = $"555-01{i % 100:D2}",
                Npi = type == WorkerTypeConstants.Contractor1099 ? $"1{random.Next(100000000, 999999999)}" : null,
                PayrollFileNumber = type == WorkerTypeConstants.W2 ? $"{100000 + i}" : null,
            });
            clinicians.Add(new ClinicianInfo { Id = model.ClinicianId, User = user, Type = type, Name = $"{first} {last}" });
        }
        summary.Clinicians = clinicians.Count;

        // The payroll file's company, so a demo batch exports in the ADP layout straight away. Demonstration values, not a real ADP code.
        context.PayrollExportSetting.Add(new PayrollExportSetting { CompanyCode = "NRF", BatchIdPrefix = "TS", PayFrequency = PayFrequencyConstants.Weekly, PayAnchorDate = MondayOf(today).PlusDays(4).ToDateOnly() });
        await context.SaveChangesAsync();

        progress("assignments");
        // ---- assignments (40) with rate cards ---------------------------------------------------------------------------
        var assignmentService = sp.GetRequiredService<IAssignmentService>();
        var rateCardService = sp.GetRequiredService<IRateCardService>();
        var shiftTemplateService = sp.GetRequiredService<IShiftTemplateService>();
        var monday12 = MondayOf(today.PlusWeeks(-Weeks));
        var assignments = new List<AssignmentInfo>();

        async Task AddAssignment(ClinicianInfo clinician, LocalDate start, LocalDate end)
        {
            var facility = facilities[(assignments.Count * 7 + 3) % facilities.Count];
            // W2 assignments start with the facility's state default, as an assignment made in the app does; 1099 work has no overtime.
            var rule = clinician.Type == WorkerTypeConstants.W2
                ? DataStorage.Services.Core.Features.OvertimeRule.Utilities.StateOvertimeDefaults.BuiltInRule(facility.Seed.State)
                : facility.IsCalifornia ? OvertimeRuleConstants.CaliforniaDaily : OvertimeRuleConstants.None;
            var title = clinician.Type == WorkerTypeConstants.W2
                ? MockDataCatalog.NurseTitles[assignments.Count % MockDataCatalog.NurseTitles.Length]
                : MockDataCatalog.PhysicianTitles[assignments.Count % MockDataCatalog.PhysicianTitles.Length];
            var model = await assignmentService.Create(new SaveAssignmentModel
            {
                ClinicianId = clinician.Id,
                FacilityId = facility.Id,
                StartDate = start,
                EndDate = end,
                OvertimeRule = rule,
                Status = AssignmentStatusConstants.Active,
                Title = title,
                Notes = $"Mock assignment {assignments.Count + 1}",
                // One account manager per facility, so a relationship has one owner; every eleventh assignment has none yet.
                AccountManagerUserId = assignments.Count % 11 == 10 ? null : accountManagers[facilities.IndexOf(facility) % accountManagers.Length].Id,
            });
            var info = new AssignmentInfo { Id = model.AssignmentId, Index = assignments.Count, Facility = facility, Clinician = clinician, Start = start, End = end, Rule = rule };
            assignments.Add(info);
            if (clinician.Type == WorkerTypeConstants.W2)
            {
                await shiftTemplateService.Create(model.AssignmentId, new SaveShiftTemplateModel { Name = "Days 7a-7p", StartMinute = 7 * 60, DurationMinutes = 12 * 60, UnpaidBreakMinutes = facility.Model.DefaultBreakMinutes });
                await shiftTemplateService.Create(model.AssignmentId, new SaveShiftTemplateModel { Name = "Nights 7p-7a", StartMinute = 19 * 60, DurationMinutes = 12 * 60, UnpaidBreakMinutes = facility.Model.DefaultBreakMinutes });
            }
            else
            {
                await shiftTemplateService.Create(model.AssignmentId, new SaveShiftTemplateModel { Name = "Clinic 8a-5p", StartMinute = 8 * 60, DurationMinutes = 9 * 60, UnpaidBreakMinutes = 60 });
            }
            await AddRateCards(rateCardService, info, random, monday12.PlusWeeks(Weeks / 2));
        }

        // Clinicians 0-11 rotate: a first assignment that ends part way through, then a second elsewhere. The rest have one long assignment.
        for (var i = 0; i < clinicians.Count; i++)
        {
            if (i < rotatingCount)
            {
                var split = monday12.PlusWeeks(Weeks / 2 - 1 + i % 3);
                await AddAssignment(clinicians[i], monday12.PlusWeeks(i % 2).PlusDays(-14), split.PlusDays(-1));
                await AddAssignment(clinicians[i], split, today.PlusWeeks(8));
            }
            else
            {
                await AddAssignment(clinicians[i], monday12.PlusWeeks(i % 4).PlusDays(-21), today.PlusWeeks(6 + i % 5));
            }
        }
        summary.Assignments = assignments.Count;
        summary.W2Assignments = assignments.Count(x => x.Clinician.Type == WorkerTypeConstants.W2);
        summary.Contractor1099Assignments = assignments.Count - summary.W2Assignments;

        progress("credentials");
        // ---- credentials: every clinician holds what their facilities require, valid through the data window; a few expire in the coming weeks ----
        As(admin);
        summary.Credentials = await AddCredentials(sp.GetRequiredService<ICredentialService>(), facilities, clinicians, assignments, today);

        progress("timesheets and shifts");
        // ---- twelve weeks of timesheets ---------------------------------------------------------------------------------
        var timesheetService = sp.GetRequiredService<ITimesheetService>();
        var entryService = sp.GetRequiredService<IShiftEntryService>();
        var expenseService = sp.GetRequiredService<IExpenseService>();
        var approvalService = sp.GetRequiredService<IApprovalService>();
        var documentService = sp.GetRequiredService<ITimesheetDocumentService>();
        var sheets = new List<SheetInfo>();

        foreach (var assignment in assignments)
        {
            for (var k = Weeks; k >= 1; k--)
            {
                var weekStart = WeekStartFor(today, k, assignment.Facility.WeekStart);
                if (weekStart < assignment.Start || weekStart.PlusDays(6) > assignment.End) continue;

                As(assignment.Clinician.User);
                var sheet = await timesheetService.Open(new OpenTimesheetModel { AssignmentId = assignment.Id, Date = weekStart });
                foreach (var shift in BuildWeek(assignment, weekStart, random, holidays))
                    await entryService.Add(sheet.TimesheetId, shift);
                summary.ShiftEntries += (await timesheetService.Get(sheet.TimesheetId)).Entries.Count;

                // Some of the recent weeks were clocked: the punches stand behind the shifts, mostly on site, a few elsewhere or with no location.
                if (k <= 3 && assignment.Index % 5 < 2)
                    summary.ClockPunches += await AddClockPunches(context, sheet.TimesheetId, assignment, random);

                // A few recent weeks carry a photo of the facility's paper timesheet. The demo has no reader, so each is stored for typing beside.
                if (k <= 2 && (assignment.Index + k) % 6 == 0)
                {
                    await documentService.Add(sheet.TimesheetId, new AddTimesheetDocumentModel
                    {
                        FileName = "facility-timesheet.png",
                        ContentType = "image/png",
                        Content = MockReceiptImage.Png(random.Next()),
                    });
                    summary.TimesheetScans++;
                }

                if ((assignment.Index + k) % 7 == 0)
                {
                    await AddExpense(expenseService, sheet.TimesheetId, assignment, weekStart, random);
                    summary.Expenses++;
                }

                sheets.Add(new SheetInfo { Id = sheet.TimesheetId, Assignment = assignment, WeeksAgo = k, WeekStart = weekStart, Target = TargetStatus(assignment.Index, k) });
                context.ChangeTracker.Clear(); // one long-lived context otherwise re-scans every tracked row on each save
            }
        }
        summary.Timesheets = sheets.Count;

        progress("submitting and approving");
        // Submit everything that is not meant to stay a draft; reject some and let the clinician resubmit the old ones.
        foreach (var sheet in sheets.Where(x => x.Target != TimesheetStatusConstants.Draft))
        {
            As(sheet.Assignment.Clinician.User);
            await timesheetService.Submit(sheet.Id, new SubmitTimesheetModel { Certified = true, FullName = sheet.Assignment.Clinician.User.DisplayName });

            if (sheet.Target == TimesheetStatusConstants.Rejected)
            {
                As(sheet.Assignment.Facility.Approver);
                await approvalService.Reject(sheet.Id, new RejectModel { Reason = "Tuesday's shift end looks wrong; please check against the unit schedule." });
            }
            else if (sheet.Target is TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced)
            {
                As(sheet.Assignment.Facility.Approver);
                if (sheet.WeeksAgo >= 6 && (sheet.Assignment.Index + sheet.WeeksAgo) % 11 == 0)
                {
                    // A rejected-then-fixed week in the old data, so the event history is not all straight-through.
                    await approvalService.Reject(sheet.Id, new RejectModel { Reason = "Missing the on-call hours; please add them and resubmit." });
                    As(sheet.Assignment.Clinician.User);
                    await timesheetService.Submit(sheet.Id, new SubmitTimesheetModel { Certified = true, FullName = sheet.Assignment.Clinician.User.DisplayName });
                    As(sheet.Assignment.Facility.Approver);
                }
                // Facilities that ask approvers to sign get a typed name; the others approve under the account name.
                await approvalService.Approve(sheet.Id, new ApproveTimesheetModel { FullName = sheet.Assignment.Facility.Model.ApproverAttestation ? sheet.Assignment.Facility.Approver.DisplayName : null });
            }
            context.ChangeTracker.Clear();
        }

        progress("invoices and payroll");
        // ---- invoices and payroll: oldest four weeks, then the next four ------------------------------------------------
        var invoiceService = sp.GetRequiredService<IInvoiceService>();
        var payrollService = sp.GetRequiredService<IPayrollBatchService>();
        var correctionService = sp.GetRequiredService<ICorrectionService>();
        var expenseCorrectionService = sp.GetRequiredService<IExpenseCorrectionService>();

        // Blocks of weeks, oldest first. Each block is invoiced per facility and then paid out in one payroll batch. Small: two four-week
        // blocks (the older one paid). Demo: two-week blocks back to week 5 (the older half paid, a few facilities left overdue).
        var blocks = new List<(int From, int To)>();
        if (demo)
            for (var from = Weeks; from - 1 >= 5; from -= 2) blocks.Add((from, from - 1));
        else
            blocks.AddRange([(12, 9), (8, 5)]);

        bool IsPaid(int blockIndex, FacilityInfo facility) => demo
            ? blockIndex < blocks.Count / 2 && facility.Index % 7 != 0
            : blockIndex == 0;

        for (var blockIndex = 0; blockIndex < blocks.Count; blockIndex++)
        {
            var (from, to) = blocks[blockIndex];
            foreach (var facility in facilities)
            {
                TryPeriod(facility, today, from, to, out var start, out var end);
                As(billing);
                var draft = await TryCreateInvoiceDraft(invoiceService, facility.Id, start, end);
                if (draft is null) continue;
                var issued = await invoiceService.Issue(draft.InvoiceId, new IssueInvoiceModel());
                if (IsPaid(blockIndex, facility))
                {
                    // Most are paid in one go; every fifth facility pays in two parts, and the method varies.
                    var method = facility.Index % 3 == 0 ? InvoicePaymentMethodConstants.Ach : facility.Index % 3 == 1 ? InvoicePaymentMethodConstants.Check : InvoicePaymentMethodConstants.Wire;
                    var reference = method == InvoicePaymentMethodConstants.Check ? $"Check {1000 + blockIndex * 31 + facility.Index}" : $"{method} {blockIndex + 1}-{facility.Index + 1}";
                    var first = facility.Index % 5 == 2 ? decimal.Round(issued.Total * 0.6m, 2) : issued.Total;
                    await invoiceService.RecordPayment(issued.InvoiceId, new SaveInvoicePaymentModel { Amount = first, ReceivedDate = today, Method = method, Reference = reference });
                    if (first < issued.Total)
                        await invoiceService.RecordPayment(issued.InvoiceId, new SaveInvoicePaymentModel { Amount = issued.Total - first, ReceivedDate = today, Method = method, Reference = reference + "b" });
                }
                else if (blockIndex == 0 && facility.Index % 4 == 1)
                {
                    // Part paid and still owing, so the invoice list shows an amount due.
                    await invoiceService.RecordPayment(issued.InvoiceId, new SaveInvoicePaymentModel { Amount = decimal.Round(issued.Total * 0.4m, 2), ReceivedDate = today, Method = InvoicePaymentMethodConstants.Check, Reference = $"Check {2000 + facility.Index}" });
                }
                else if (facility.Index == 5 && blockIndex % 3 == 1)
                {
                    await invoiceService.Void(issued.InvoiceId, new VoidInvoiceModel { Reason = "Facility asked for separate invoices per unit; reissuing." });
                    // The released weeks are re-billed as a draft so the list shows a void invoice and its replacement.
                    await TryCreateInvoiceDraft(invoiceService, facility.Id, start, end);
                }
            }

            As(payroll);
            var batch = await payrollService.CreateDraft(new CreatePayrollBatchModel
            {
                PeriodStart = MondayOf(today.PlusWeeks(-from)).PlusDays(-1),
                PeriodEnd = MondayOf(today.PlusWeeks(-(to - 1))).PlusDays(-7),
                PayDate = MondayOf(today.PlusWeeks(-(to - 1))).PlusDays(4),
            });
            await payrollService.Export(batch.PayrollBatchId);

            if (blockIndex != 0) continue;

            // Corrections after invoicing and payment: one approved (becomes a credit and a pay adjustment), one pending, one rejected.
            var corrected = sheets.Where(x => x.WeeksAgo <= from && x.WeeksAgo >= to && x.Target is TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced)
                .Where(x => x.WeeksAgo <= from && x.WeeksAgo >= to)
                .Take(60).Where((_, i) => i % 9 == 0).Take(3).ToList();
            for (var i = 0; i < corrected.Count; i++)
            {
                var sheet = corrected[i];
                As(sheet.Assignment.Clinician.User);
                var detail = await timesheetService.Get(sheet.Id);
                var target = detail.Entries.Where(e => e.ShiftType == ShiftTypeConstants.Regular).OrderBy(e => e.Start).FirstOrDefault();
                if (target is null) continue;
                await correctionService.Request(sheet.Id, new RequestCorrectionModel
                {
                    AdjustsEntryId = target.ShiftEntryId,
                    Start = target.Start,
                    End = target.End.PlusHours(-2),
                    UnpaidBreakMinutes = target.UnpaidBreakMinutes,
                    ShiftType = target.ShiftType,
                    Unit = target.Unit,
                    Reason = "Left two hours early; the original entry was the scheduled end.",
                });
                summary.CorrectionsRequested++;

                var pending = (await timesheetService.Get(sheet.Id)).Entries.First(e => e.AdjustsEntryId == target.ShiftEntryId);
                As(sheet.Assignment.Facility.Approver);
                if (i == 0) await correctionService.Approve(sheet.Id, pending.ShiftEntryId);
                else if (i == 1) await correctionService.Reject(sheet.Id, pending.ShiftEntryId, new RejectModel { Reason = "Unit schedule shows the full shift was worked." });
                // i == 2 stays pending
            }

            // Expense corrections after invoicing and payment: one approved (a credit on the next invoice and an adjustment in the next
            // payroll batch), one still waiting for the approver.
            var blockSheets = sheets.Where(x => x.WeeksAgo <= from && x.WeeksAgo >= to).ToDictionary(x => x.Id);
            var blockIds = blockSheets.Keys.ToList();
            context.ChangeTracker.Clear();
            // Ids are random, so the pick is ordered by the sheets' own (seeded) order to keep a seed's data the same every run.
            var sheetOrder = sheets.Select((x, index) => (x.Id, index)).ToDictionary(x => x.Id, x => x.index);
            var expensesToCorrect = (await context.Expense.AsNoTracking()
                    .Where(x => blockIds.Contains(x.TimesheetId) && x.CorrectionStatus == CorrectionStatusConstants.NotApplicable
                        && (x.Timesheet.Status == TimesheetStatusConstants.Approved || x.Timesheet.Status == TimesheetStatusConstants.Invoiced))
                    .ToListAsync())
                .OrderBy(x => sheetOrder[x.TimesheetId]).ThenBy(x => x.ExpenseDate).ThenBy(x => x.Description)
                .Take(2)
                .ToList();
            for (var i = 0; i < expensesToCorrect.Count; i++)
            {
                var expense = expensesToCorrect[i];
                var sheet = blockSheets[expense.TimesheetId];
                var isMileage = expense.ExpenseType == ExpenseTypeConstants.Mileage;
                As(sheet.Assignment.Clinician.User);
                var requested = await expenseCorrectionService.Request(sheet.Id, expense.Id, new RequestExpenseCorrectionModel
                {
                    ExpenseType = expense.ExpenseType,
                    ExpenseDate = LocalDate.FromDateOnly(expense.ExpenseDate),
                    Description = expense.Description,
                    Miles = isMileage ? Math.Round(expense.Miles!.Value * 0.9m, 1) : null,
                    Amount = isMileage ? null : expense.PayAmount - 12m,
                    FromText = expense.FromText,
                    ToText = expense.ToText,
                    IsBillable = expense.IsBillable,
                    Reason = isMileage ? "The trip was shorter than first entered." : "The receipt shows a lower rate than first entered.",
                });
                summary.CorrectionsRequested++;

                As(sheet.Assignment.Facility.Approver);
                if (i == 0) await expenseCorrectionService.Approve(sheet.Id, requested.ExpenseId);
                // i == 1 stays pending
            }
        }

        if (demo)
        {
            // One batch still being prepared, so the payroll list shows a draft beside the exported ones.
            As(payroll);
            await payrollService.CreateDraft(new CreatePayrollBatchModel
            {
                PeriodStart = MondayOf(today.PlusWeeks(-4)).PlusDays(-1),
                PeriodEnd = MondayOf(today.PlusWeeks(-2)).PlusDays(-7),
                PayDate = MondayOf(today.PlusWeeks(-2)).PlusDays(4),
            });
        }

        // A draft invoice for the first facility's approved-but-uninvoiced weeks 4..3.
        if (TryPeriod(facilities[0], today, 4, 3, out var draftStart, out var draftEnd))
        {
            As(billing);
            await TryCreateInvoiceDraft(invoiceService, facilities[0].Id, draftStart, draftEnd);
        }

        progress("messages");
        // ---- the inbox reads like the history it came from -------------------------------------------------------------
        context.ChangeTracker.Clear();
        await BackdateMessages(context, now);

        // ---- summary -----------------------------------------------------------------------------------------------------
        context.ChangeTracker.Clear();
        summary.TimesheetsByStatus = await context.Timesheet.GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        summary.InvoicesByStatus = await context.Invoice.GroupBy(x => x.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        summary.PayrollBatches = await context.PayrollBatch.CountAsync();
        summary.InvoicedTotal = (await context.InvoiceLine.Where(l => l.Invoice.Status == InvoiceStatusConstants.Issued || l.Invoice.Status == InvoiceStatusConstants.Paid).Select(l => l.Amount).ToListAsync()).Sum();
        summary.PayrollTotal = (await context.PayrollBatchLine.Select(l => l.Amount).ToListAsync()).Sum();
        return summary;
    }

    // ---- messages -------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The services stamp a message with the clock at the moment it is generated, which is "now" for every one. Moves each message to when its history
    /// would have produced it: a request the Monday after the week, its reminder three days on, a decision a day after the request, an invoice
    /// notice a few days after its period. Offsets come from the id, so they are stable. Older messages are marked read.
    /// </summary>
    // A minimal valid PDF header is enough for the stored document; nothing in the app renders its pages.
    private static readonly byte[] CredentialPdf = "%PDF-1.4\n1 0 obj<</Type/Catalog>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF"u8.ToArray();

    private static async Task<int> AddCredentials(
        ICredentialService service, List<FacilityInfo> facilities, List<ClinicianInfo> clinicians, List<AssignmentInfo> assignments, LocalDate today)
    {
        var licence = (await service.CreateType(new SaveCredentialTypeModel { Name = "Clinical licence", RequiresState = true })).CredentialTypeId;
        var bls = (await service.CreateType(new SaveCredentialTypeModel { Name = "BLS" })).CredentialTypeId;
        var acls = (await service.CreateType(new SaveCredentialTypeModel { Name = "ACLS" })).CredentialTypeId;
        var tb = (await service.CreateType(new SaveCredentialTypeModel { Name = "TB test" })).CredentialTypeId;
        await service.CreateType(new SaveCredentialTypeModel { Name = "Flu shot" });

        // Every facility needs a licence and BLS; every third also needs ACLS, every fourth a TB test. Every fifth only warns about a gap.
        foreach (var facility in facilities)
        {
            var needed = new List<Guid> { licence, bls };
            if (facility.Index % 3 == 0) needed.Add(acls);
            if (facility.Index % 4 == 0) needed.Add(tb);
            await service.SaveFacilityRequirements(facility.Id, new SaveCredentialRequirementsModel
            {
                CredentialTypeIds = needed,
                CredentialGate = facility.Index % 5 == 4 ? CredentialGateConstants.Warn : CredentialGateConstants.Block,
            });
        }

        var count = 0;
        for (var i = 0; i < clinicians.Count; i++)
        {
            var clinician = clinicians[i];
            var placed = assignments.Where(a => a.Clinician == clinician).ToList();
            var states = placed.Select(a => a.Facility.Seed.State).Distinct().Order().ToList();
            var issued = today.PlusYears(-3);

            async Task Add(Guid typeId, string? state, LocalDate expires, bool document, bool verified)
            {
                var added = await service.Add(clinician.Id, new SaveCredentialModel
                {
                    CredentialTypeId = typeId,
                    State = state,
                    Number = $"{(state ?? "ID")}-{100000 + i * 37 + count % 17}",
                    IssuedDate = issued,
                    ExpiresDate = expires,
                });
                if (document) await service.AddDocument(added.CredentialId, new AddCredentialDocumentModel { FileName = "credential.pdf", ContentType = "application/pdf", Content = CredentialPdf });
                if (document && verified) await service.Verify(added.CredentialId);
                count++;
            }

            // Most are valid for years. Every ninth clinician's BLS and every thirteenth clinician's licence runs out within the next few weeks,
            // after the last timesheet, so the overview has something to show without blocking any seeded week.
            var blsSoon = i % 9 == 0;
            await Add(bls, null, today.PlusDays(blsSoon ? 9 + i % 14 : 400 + i % 300), document: true, verified: i % 11 != 5);
            foreach (var state in states)
                await Add(licence, state, today.PlusDays(i % 13 == 0 ? 20 + i % 5 : 500 + i % 400), document: i % 17 != 3, verified: i % 7 != 2);
            if (i % 3 == 0 || placed.Any(a => a.Facility.Index % 3 == 0)) await Add(acls, null, today.PlusDays(300 + i % 200), document: true, verified: true);
            if (i % 4 == 0 || placed.Any(a => a.Facility.Index % 4 == 0)) await Add(tb, null, today.PlusDays(200 + i % 150), document: true, verified: true);
        }

        return count;
    }

    private static async Task BackdateMessages(DataContext context, DateTime now)
    {
        var messages = await context.NotificationMessage.ToListAsync();
        var sheetIds = messages.Where(x => x.RelatedEntityType == "Timesheet" && x.RelatedEntityId != null).Select(x => x.RelatedEntityId!.Value).Distinct().ToList();
        var weeks = await context.Timesheet.AsNoTracking().Where(x => sheetIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.WeekStart);
        var invoiceIds = messages.Where(x => x.RelatedEntityType == "Invoice" && x.RelatedEntityId != null).Select(x => x.RelatedEntityId!.Value).Distinct().ToList();
        var periods = await context.Invoice.AsNoTracking().Where(x => invoiceIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.PeriodEnd);

        static int Jitter(Guid id, int modulo) => (int)(BitConverter.ToUInt32(id.ToByteArray(), 0) % (uint)modulo);

        foreach (var message in messages)
        {
            if (message.RelatedEntityId is not { } relatedId)
                continue;

            DateTime? at = null;
            if (message.RelatedEntityType == "Timesheet" && weeks.TryGetValue(relatedId, out var weekStart))
            {
                var submitted = weekStart.AddDays(7).ToDateTime(new TimeOnly(14, 0)).AddMinutes(Jitter(relatedId, 360));
                at = message.Kind switch
                {
                    NotificationKindConstants.ApprovalRequested => submitted,
                    NotificationKindConstants.ApprovalReminder => submitted.AddDays(3),
                    NotificationKindConstants.TimesheetApproved or NotificationKindConstants.TimesheetRejected => submitted.AddHours(20 + Jitter(relatedId, 18)),
                    NotificationKindConstants.CorrectionRequested => submitted.AddDays(10),
                    NotificationKindConstants.CorrectionDecided => submitted.AddDays(11),
                    _ => submitted,
                };
            }
            else if (message.RelatedEntityType == "Invoice" && periods.TryGetValue(relatedId, out var periodEnd))
            {
                at = periodEnd.AddDays(3).ToDateTime(new TimeOnly(16, 0)).AddMinutes(Jitter(relatedId, 120));
            }

            if (at is null)
                continue;

            var stamp = DateTime.SpecifyKind(at.Value > now ? now.AddMinutes(-1 - Jitter(message.Id, 90)) : at.Value, DateTimeKind.Utc);
            message.QueuedTimestamp = stamp;
            message.ReadTimestamp = stamp < now.AddDays(-2) ? stamp.AddMinutes(5 + Jitter(message.Id, 600)) : null;
        }

        // Whatever the date, each person's three newest messages are still unread, so every demo inbox opens with something new in it.
        foreach (var inbox in messages.Where(x => x.RecipientUserId != null).GroupBy(x => x.RecipientUserId))
            foreach (var newest in inbox.OrderByDescending(x => x.QueuedTimestamp).Take(3))
                newest.ReadTimestamp = null;

        await context.SaveChangesAsync();
    }

    // ---- scheduling helpers -------------------------------------------------------------------------------------------

    private static LocalDate MondayOf(LocalDate date) => date.PlusDays(-((int)date.DayOfWeek - 1));

    /// <summary>The start of the facility's week that contains the day <paramref name="weeksAgo"/> weeks before today.</summary>
    private static LocalDate WeekStartFor(LocalDate today, int weeksAgo, DayOfWeekConstants weekStartDay)
    {
        var monday = MondayOf(today.PlusWeeks(-weeksAgo));
        return weekStartDay == DayOfWeekConstants.Sunday ? monday.PlusDays(-1) : monday;
    }

    private static bool TryPeriod(FacilityInfo facility, LocalDate today, int fromWeeksAgo, int toWeeksAgo, out LocalDate start, out LocalDate end)
    {
        start = WeekStartFor(today, fromWeeksAgo, facility.WeekStart);
        end = WeekStartFor(today, toWeeksAgo, facility.WeekStart).PlusDays(6);
        return true;
    }

    /// <summary>The status each timesheet is driven to. Deterministic by assignment and age so every status is always present.</summary>
    private static TimesheetStatusConstants TargetStatus(int assignmentIndex, int weeksAgo) => weeksAgo switch
    {
        >= 5 => TimesheetStatusConstants.Approved,
        >= 3 => assignmentIndex % 4 == 0 ? TimesheetStatusConstants.Submitted : TimesheetStatusConstants.Approved,
        2 => assignmentIndex % 5 == 0 ? TimesheetStatusConstants.Draft : TimesheetStatusConstants.Submitted,
        _ => (assignmentIndex % 3) switch { 0 => TimesheetStatusConstants.Draft, 1 => TimesheetStatusConstants.Submitted, _ => TimesheetStatusConstants.Rejected },
    };

    private static async Task<InvoiceModel?> TryCreateInvoiceDraft(IInvoiceService service, Guid facilityId, LocalDate start, LocalDate end)
    {
        try
        {
            return await service.CreateDraft(new CreateInvoiceDraftModel { FacilityId = facilityId, PeriodStart = start, PeriodEnd = end });
        }
        catch (Nullref.Common.ModelBases.Exceptions.RequestValidationException)
        {
            return null; // nothing billable in that period for this facility
        }
    }

    private static IEnumerable<(LocalDate Date, string Name)> UsHolidays(LocalDate today, int weeks)
    {
        var from = today.PlusWeeks(-(weeks + 3));
        var to = today.PlusWeeks(4);
        foreach (var year in new[] { today.Year - 1, today.Year })
        {
            var list = new List<(LocalDate, string)>
            {
                (new LocalDate(year, 1, 1), "New Year's Day"),
                (Nth(year, 1, IsoDayOfWeek.Monday, 3), "Martin Luther King Jr. Day"),
                (Last(year, 5, IsoDayOfWeek.Monday), "Memorial Day"),
                (new LocalDate(year, 6, 19), "Juneteenth"),
                (new LocalDate(year, 7, 4), "Independence Day"),
                (Nth(year, 9, IsoDayOfWeek.Monday, 1), "Labor Day"),
                (Nth(year, 11, IsoDayOfWeek.Thursday, 4), "Thanksgiving Day"),
                (new LocalDate(year, 12, 25), "Christmas Day"),
            };
            foreach (var h in list.Where(h => h.Item1 >= from && h.Item1 <= to)) yield return h;
        }
    }

    private static LocalDate Nth(int year, int month, IsoDayOfWeek day, int n)
    {
        var d = new LocalDate(year, month, 1);
        while (d.DayOfWeek != day) d = d.PlusDays(1);
        return d.PlusWeeks(n - 1);
    }

    private static LocalDate Last(int year, int month, IsoDayOfWeek day)
    {
        var d = new LocalDate(year, month, 1).PlusMonths(1).PlusDays(-1);
        while (d.DayOfWeek != day) d = d.PlusDays(-1);
        return d;
    }

    // ---- rate cards -----------------------------------------------------------------------------------------------------

    private static async Task AddRateCards(IRateCardService service, AssignmentInfo a, Random random, LocalDate changeDate)
    {
        var w2 = a.Clinician.Type == WorkerTypeConstants.W2;
        var basePay = w2 ? 46m + random.Next(0, 27) : 185m + random.Next(0, 9) * 10;
        var markup = 1.25m + random.Next(0, 9) / 100m;

        List<SaveRateLineModel> Lines(decimal pay)
        {
            decimal Bill(decimal p) => Math.Round(p * markup, 2, MidpointRounding.AwayFromZero);
            var lines = new List<SaveRateLineModel> { Line(RateTypeConstants.Regular, pay, Bill(pay)) };
            if (w2)
            {
                lines.Add(Line(RateTypeConstants.Overtime, Math.Round(pay * 1.5m, 2), Bill(Math.Round(pay * 1.5m, 2))));
                if (a.Facility.IsCalifornia) lines.Add(Line(RateTypeConstants.DoubleTime, Math.Round(pay * 2m, 2), Bill(Math.Round(pay * 2m, 2))));
                lines.Add(Line(RateTypeConstants.OnCall, 8m, 12m));
                lines.Add(Line(RateTypeConstants.CallBack, Math.Round(pay * 1.5m, 2), Bill(Math.Round(pay * 1.5m, 2))));
            }
            else
            {
                lines.Add(Line(RateTypeConstants.OnCall, Math.Round(pay * 0.2m, 2), Math.Round(pay * 0.28m, 2)));
                lines.Add(Line(RateTypeConstants.CallBack, Math.Round(pay * 1.25m, 2), Bill(Math.Round(pay * 1.25m, 2))));
                lines.Add(Line(RateTypeConstants.FlatShift, Math.Round(pay * 8m, 2), Bill(Math.Round(pay * 8m, 2))));
            }
            lines.Add(Line(RateTypeConstants.Holiday, Math.Round(pay * 1.5m, 2), Bill(Math.Round(pay * 1.5m, 2))));
            // Every third W-2 placement is a traveller: meals by the day and housing by the week, under the federal standard maximums ($68 a day, $110 x 7 a week).
            if (w2 && a.Index % 3 == 0)
            {
                lines.Add(new SaveRateLineModel { RateType = RateTypeConstants.MealsStipend, PayRate = 55m, BillRate = 55m, StipendUnit = StipendUnitConstants.Day });
                lines.Add(new SaveRateLineModel { RateType = RateTypeConstants.HousingStipend, PayRate = 700m, BillRate = 700m, StipendUnit = StipendUnitConstants.Week });
            }

            return lines;
        }

        static SaveRateLineModel Line(RateTypeConstants type, decimal pay, decimal bill) => new() { RateType = type, PayRate = pay, BillRate = bill };

        // One assignment in five gets a raise part way through, so rate changes inside a week-aligned history are in the data.
        if (a.Index % 5 == 2 && changeDate > a.Start && changeDate < a.End)
        {
            await service.Create(a.Id, new SaveRateCardModel { Name = "Initial", EffectiveFrom = a.Start, EffectiveTo = changeDate.PlusDays(-1), Lines = Lines(basePay) });
            await service.Create(a.Id, new SaveRateCardModel { Name = "Renewal", EffectiveFrom = changeDate, Lines = Lines(basePay + 3m) });
        }
        else
        {
            await service.Create(a.Id, new SaveRateCardModel { Name = "Standard", EffectiveFrom = a.Start, Lines = Lines(basePay) });
        }
    }

    // ---- a week of work -------------------------------------------------------------------------------------------------

    private static List<SaveShiftEntryModel> BuildWeek(AssignmentInfo a, LocalDate weekStart, Random random, HashSet<LocalDate> holidays)
    {
        var shifts = new List<SaveShiftEntryModel>();
        var unit = MockDataCatalog.Units[(a.Index + weekStart.DayOfYear) % MockDataCatalog.Units.Length];

        SaveShiftEntryModel Shift(LocalDate date, int hour, int hours, ShiftTypeConstants type = ShiftTypeConstants.Regular, int unpaid = 0)
        {
            var start = date.At(new LocalTime(hour, 0));
            return new SaveShiftEntryModel { Start = start, End = start.PlusHours(hours), UnpaidBreakMinutes = unpaid, ShiftType = type, Unit = unit };
        }

        if (a.Clinician.Type == WorkerTypeConstants.W2)
        {
            var pattern = (a.Index + weekStart.DayOfYear / 7) % 4;
            var nights = a.Index % 3 == 0;
            switch (pattern)
            {
                case 0: // three twelves (thirteens in California, so the double-time tier is exercised)
                    foreach (var d in new[] { 0, 2, 4 }) shifts.Add(Shift(weekStart.PlusDays(d), nights ? 19 : 6, a.Facility.IsCalifornia ? 13 : 12, unpaid: 30));
                    break;
                case 1: // five eights
                    for (var d = 1; d <= 5; d++) shifts.Add(Shift(weekStart.PlusDays(d), 7, 8, unpaid: 30));
                    break;
                case 2: // four tens
                    for (var d = 0; d < 4; d++) shifts.Add(Shift(weekStart.PlusDays(d), 6, 10, unpaid: 30));
                    break;
                default: // a long week that crosses the overtime thresholds
                    for (var d = 0; d < 5; d++) shifts.Add(Shift(weekStart.PlusDays(d), 7, 11, unpaid: 30));
                    shifts.Add(Shift(weekStart.PlusDays(5), 7, 8));
                    break;
            }
            if (random.Next(0, 6) == 0) shifts.Add(Shift(weekStart.PlusDays(6), 8, 4, ShiftTypeConstants.CallBack));
        }
        else
        {
            for (var d = 0; d < 5; d++) shifts.Add(Shift(weekStart.PlusDays(d), 7, 10, unpaid: 30));
            if (a.Index % 2 == 0)
            {
                shifts.Add(Shift(weekStart.PlusDays(5), 0, 12, ShiftTypeConstants.OnCall));
                shifts.Add(Shift(weekStart.PlusDays(5), 14, 2, ShiftTypeConstants.CallBack));
            }
            if (a.Index % 3 == 0) shifts.Add(Shift(weekStart.PlusDays(6), 8, 8, ShiftTypeConstants.FlatShift));
        }

        // Work a holiday when one falls in the week (every other assignment), so holiday pay is in the data.
        foreach (var holiday in Enumerable.Range(0, 7).Select(weekStart.PlusDays).Where(holidays.Contains))
        {
            if (a.Index % 2 != 0) continue;
            var candidate = Shift(holiday, 7, 8);
            if (!shifts.Any(x => x.Start < candidate.End && candidate.Start < x.End))
                shifts.Add(candidate);
        }
        return shifts;
    }

    /// <summary>Writes a clock-in and a clock-out for each shift of the week, as the time clock would have, and returns how many punches that is.</summary>
    private static async Task<int> AddClockPunches(DataContext context, Guid timesheetId, AssignmentInfo a, Random random)
    {
        var entries = await context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == timesheetId).OrderBy(x => x.StartTimestamp).ToListAsync();
        var facility = a.Facility.Model;
        var count = 0;
        foreach (var entry in entries)
        {
            var roll = random.Next(20);
            var (status, lat, lon) = roll switch
            {
                0 => (ClockLocationConstants.Outside, facility.Latitude + 0.012m, facility.Longitude),
                1 or 2 => (ClockLocationConstants.NotShared, (decimal?)null, (decimal?)null),
                _ => (ClockLocationConstants.Inside, facility.Latitude + (decimal)(random.NextDouble() - 0.5) * 0.002m, facility.Longitude),
            };
            var distance = lat is null ? (int?)null : (int)Math.Round(ClockRules.DistanceMeters((double)lat, (double)lon!, (double)facility.Latitude!, (double)facility.Longitude!));
            var clockIn = entry.StartTimestamp.AddMinutes(random.Next(-6, 4));
            var clockOut = entry.EndTimestamp.AddMinutes(random.Next(-3, 12));
            context.ClockPunch.Add(new ClockPunch
            {
                AssignmentId = a.Id, Kind = ClockPunchKindConstants.ClockIn, PunchTimestamp = clockIn, Latitude = lat, Longitude = lon,
                AccuracyMeters = lat is null ? null : random.Next(8, 40), LocationStatus = status, DistanceMeters = distance,
            });
            context.ClockPunch.Add(new ClockPunch
            {
                AssignmentId = a.Id, Kind = ClockPunchKindConstants.ClockOut, PunchTimestamp = clockOut, Latitude = lat, Longitude = lon,
                AccuracyMeters = lat is null ? null : random.Next(8, 40), LocationStatus = status, DistanceMeters = distance, ShiftEntryId = entry.Id,
            });
            count += 2;
        }

        await context.SaveChangesAsync();
        return count;
    }

    private static async Task AddExpense(IExpenseService service, Guid timesheetId, AssignmentInfo a, LocalDate weekStart, Random random)
    {
        if (random.Next(0, 2) == 0)
        {
            var miles = 20 + random.Next(0, 140);
            await service.Add(timesheetId, new SaveExpenseModel
            {
                ExpenseType = ExpenseTypeConstants.Mileage,
                ExpenseDate = weekStart.PlusDays(1),
                Description = "Mileage between facility and housing",
                Miles = miles,
                FromText = "Housing",
                ToText = a.Facility.Model.Name,
                IsBillable = true,
            });
        }
        else
        {
            var lodging = await service.Add(timesheetId, new SaveExpenseModel
            {
                ExpenseType = ExpenseTypeConstants.Lodging,
                ExpenseDate = weekStart.PlusDays(2),
                Description = "Extended-stay hotel, one night",
                Amount = 118m + random.Next(0, 60),
                IsBillable = a.Clinician.Type == WorkerTypeConstants.Contractor1099,
            });

            // Over $75, so a receipt is needed before the timesheet can be submitted.
            await service.AddReceipt(timesheetId, lodging.ExpenseId, new AddReceiptModel
            {
                FileName = "hotel-receipt.png",
                ContentType = "image/png",
                Content = MockReceiptImage.Png(random.Next()),
            });
        }
    }
}
