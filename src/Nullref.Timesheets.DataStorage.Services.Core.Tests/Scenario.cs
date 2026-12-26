using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>
/// One facility (Chicago, weeks start Monday), its approver, an active assignment for a clinician with a login, and a rate card
/// (Regular 50/65, Overtime 75/97.50). The week of Monday 2026-10-05 is in the past relative to <see cref="ServiceHarness.Now"/>.
/// </summary>
public sealed class Scenario : IDisposable
{
    public static readonly LocalDate Monday = new(2026, 10, 5);

    public ServiceHarness Harness { get; }
    public AppUser Admin { get; private set; } = null!;
    public AppUser Approver { get; private set; } = null!;
    public AppUser OtherApprover { get; private set; } = null!;
    public AppUser ClinicianUser { get; private set; } = null!;

    /// <summary>The clinician's certification at submit: the box ticked and their own name typed.</summary>
    public SubmitTimesheetModel Sign => new() { Certified = true, FullName = ClinicianUser.DisplayName };

    /// <summary>An approval with no typed name.</summary>
    public ApproveTimesheetModel Approval => new();
    public AppUser Billing { get; private set; } = null!;
    public AppUser Payroll { get; private set; } = null!;
    public Facility Facility { get; private set; } = null!;
    public Facility OtherFacility { get; private set; } = null!;
    public Clinician Clinician { get; private set; } = null!;
    public Assignment Assignment { get; private set; } = null!;

    public DataContext Context => Harness.Context;

    private Scenario(Action<IServiceCollection>? configure)
    {
        Harness = new ServiceHarness(configure);
    }

    public static async Task<Scenario> Create(OvertimeRuleConstants rule = OvertimeRuleConstants.None, Action<IServiceCollection>? configure = null)
    {
        var s = new Scenario(configure);
        await s.Seed(rule);
        return s;
    }

    private AppUser User(UserRoleConstants role) => new()
    {
        Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@example.com",
        DisplayName = role.ToString(),
        Role = role,
        IsActive = true,
        PasswordHash = "unused",
    };

    private async Task Seed(OvertimeRuleConstants rule)
    {
        Admin = User(UserRoleConstants.Admin);
        Approver = User(UserRoleConstants.Approver);
        OtherApprover = User(UserRoleConstants.Approver);
        ClinicianUser = User(UserRoleConstants.Clinician);
        Billing = User(UserRoleConstants.Billing);
        Payroll = User(UserRoleConstants.Payroll);
        Context.AppUser.AddRange(Admin, Approver, OtherApprover, ClinicianUser, Billing, Payroll);

        Facility = new Facility { Name = "Lakeside", TimeZoneId = "America/Chicago", WeekStartDay = DayOfWeekConstants.Monday, State = "IL" };
        OtherFacility = new Facility { Name = "Elsewhere", TimeZoneId = "America/Chicago", WeekStartDay = DayOfWeekConstants.Monday, State = "IL" };
        Context.Facility.AddRange(Facility, OtherFacility);

        Clinician = new Clinician { AppUserId = ClinicianUser.Id, FirstName = "Casey", LastName = "Nurse", Email = ClinicianUser.Email };
        Context.Clinician.Add(Clinician);

        Context.FacilityApprover.Add(new FacilityApprover { FacilityId = Facility.Id, AppUserId = Approver.Id });
        Context.FacilityApprover.Add(new FacilityApprover { FacilityId = OtherFacility.Id, AppUserId = OtherApprover.Id });

        Assignment = new Assignment
        {
            ClinicianId = Clinician.Id,
            FacilityId = Facility.Id,
            StartDate = new DateOnly(2026, 9, 1),
            EndDate = new DateOnly(2026, 12, 31),
            OvertimeRule = rule,
            Status = AssignmentStatusConstants.Active,
            Title = "Locum RN",
        };
        Context.Assignment.Add(Assignment);

        var card = new RateCard { AssignmentId = Assignment.Id, EffectiveFrom = new DateOnly(2026, 9, 1), Name = "Standard" };
        Context.RateCard.Add(card);
        Context.RateLine.AddRange(
            new RateLine { RateCardId = card.Id, RateType = RateTypeConstants.Regular, PayRate = 50m, BillRate = 65m },
            new RateLine { RateCardId = card.Id, RateType = RateTypeConstants.Overtime, PayRate = 75m, BillRate = 97.5m });

        await Context.SaveChangesAsync();
    }

    /// <summary>Opens the week's timesheet as the clinician and adds <paramref name="days"/> eight-hour shifts from 08:00 on Monday.</summary>
    public async Task<TimesheetModel> FilledTimesheet(int days = 5, LocalDate? weekStart = null, int hours = 8)
    {
        var week = weekStart ?? Monday;
        Harness.SignInAs(ClinicianUser);
        var timesheet = await Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = Assignment.Id, Date = week });
        var entries = Harness.Get<IShiftEntryService>();
        for (var i = 0; i < days; i++)
        {
            var start = week.PlusDays(i).At(new LocalTime(8, 0));
            await entries.Add(timesheet.TimesheetId, new SaveShiftEntryModel { Start = start, End = start.PlusHours(hours), ShiftType = ShiftTypeConstants.Regular });
        }
        return timesheet;
    }

    public async Task Submit(Guid timesheetId)
    {
        Harness.SignInAs(ClinicianUser);
        await Harness.Get<ITimesheetService>().Submit(timesheetId, Sign);
    }

    /// <summary>Fills, submits and has the facility approver approve a week; returns the timesheet id.</summary>
    public async Task<Guid> ApprovedWeek(int days = 5, LocalDate? weekStart = null, int hours = 8)
    {
        var timesheet = await FilledTimesheet(days, weekStart, hours);
        await Submit(timesheet.TimesheetId);
        Harness.SignInAs(Approver);
        await Harness.Get<Features.Approval.Services.IApprovalService>().Approve(timesheet.TimesheetId, Approval);
        return timesheet.TimesheetId;
    }

    public void Dispose() => Harness.Dispose();
}
