using System.IdentityModel.Tokens.Jwt;
using System.Text.RegularExpressions;
using Nullref.Common.ModelBases;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 29: invitations, password reset, sign-in links, lockout and session revocation.</summary>
public class AccountTests
{
    private const string Good = "correct-horse-9";

    private sealed class MovableClock(DateTime now) : IDateService
    {
        public DateTime Value { get; set; } = now;
        public DateTime CurrentDate => Value;
        public Func<DateTime> Function => () => Value;
        public DateTime Today => Value.Date;
    }

    private static (Action<IServiceCollection> Configure, MovableClock Clock) WithClock()
    {
        var clock = new MovableClock(ServiceHarness.Now);
        return (services => services.AddSingleton<IDateService>(clock), clock);
    }

    /// <summary>The token (or short code) in the newest stored message of <paramref name="kind"/>, read from its link.</summary>
    private static async Task<string> LinkIn(Scenario s, NotificationKindConstants kind, string path, NotificationChannelConstants channel = NotificationChannelConstants.Email)
    {
        var message = await s.Context.NotificationMessage.AsNoTracking()
            .Where(x => x.Kind == kind && x.Channel == channel)
            .OrderByDescending(x => x.QueuedTimestamp).ThenByDescending(x => x.CreatedTimestamp)
            .FirstAsync();
        var match = Regex.Match(message.TextBody, $@"/{path}/(?<token>[A-Za-z0-9_-]+)");
        Assert.True(match.Success, $"No /{path}/ link in: {message.TextBody}");
        return match.Groups["token"].Value;
    }

    private static Task<List<NotificationMessage>> Messages(Scenario s, NotificationKindConstants kind)
        => s.Context.NotificationMessage.AsNoTracking().Where(x => x.Kind == kind).ToListAsync();

    private static async Task<UserModel> InviteSomeone(Scenario s, UserRoleConstants role = UserRoleConstants.Billing, string email = "new.person@agency.test")
    {
        s.Harness.SignInAs(s.Admin);
        return await s.Harness.Get<IUserService>().Create(new CreateUserModel { Email = email, DisplayName = "New Person", Role = role });
    }

    private static Task<TokenResultModel> SignIn(Scenario s, string email, string password)
    {
        s.Harness.SignOut();
        return s.Harness.Get<IAuthService>().Login(new LoginModel { Email = email, Password = password });
    }

    private static async Task Fail(Scenario s, string email, string password)
        => await Assert.ThrowsAsync<UnauthorizedException>(() => SignIn(s, email, password));

    private static string Stamp(TokenResultModel result)
        => new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken).Claims.First(x => x.Type == "stamp").Value;

    [Fact]
    public async Task AnInvitedAccount_HasNoPassword_CannotSignInByPassword_AndChoosesOneFromTheEmailedLink()
    {
        using var s = await Scenario.Create();
        var invited = await InviteSomeone(s);

        Assert.Equal(UserStatusConstants.Invited, invited.Status);
        await Fail(s, invited.Email, "anything-at-all1");
        await Fail(s, invited.Email, string.Empty.PadRight(12, 'x'));

        var token = await LinkIn(s, NotificationKindConstants.AccountInvited, "invite");
        s.Harness.SignOut();
        var info = await s.Harness.Get<IAccountService>().GetToken(token, UserTokenPurposeConstants.Invite);
        Assert.Equal(invited.Email, info.Email);

        var result = await s.Harness.Get<IAccountService>().AcceptInvite(token, new AcceptInviteModel { Password = Good });
        Assert.Equal(invited.UserId, result.UserId);
        Assert.NotEmpty(result.AccessToken);

        // The password now works, and the account is Active.
        Assert.Equal(invited.UserId, (await SignIn(s, invited.Email, Good)).UserId);
        s.Harness.SignInAs(s.Admin);
        Assert.Equal(UserStatusConstants.Active, (await s.Harness.Get<IUserService>().List(new UserQueryModel { PageSize = 100 })).Items.Single(x => x.UserId == invited.UserId).Status);
    }

    [Fact]
    public async Task AnInvitation_IsSingleUse_AndExpiresAfterSevenDays_AndAResendRetiresTheOldLink()
    {
        var (configure, clock) = WithClock();
        using var s = await Scenario.Create(configure: configure);
        var invited = await InviteSomeone(s);
        var first = await LinkIn(s, NotificationKindConstants.AccountInvited, "invite");

        s.Harness.SignInAs(s.Admin);
        clock.Value = clock.Value.AddMinutes(1);
        await s.Harness.Get<IUserService>().ResendInvite(invited.UserId);
        var second = await LinkIn(s, NotificationKindConstants.AccountInvited, "invite");
        Assert.NotEqual(first, second);

        s.Harness.SignOut();
        var account = s.Harness.Get<IAccountService>();
        await Assert.ThrowsAsync<EntityNotFoundException>(() => account.AcceptInvite(first, new AcceptInviteModel { Password = Good }));

        // The new one expires after seven days...
        clock.Value = clock.Value.AddDays(7).AddMinutes(2);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => account.AcceptInvite(second, new AcceptInviteModel { Password = Good }));

        // ...and a fresh one used once cannot be used again.
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IUserService>().ResendInvite(invited.UserId);
        var third = await LinkIn(s, NotificationKindConstants.AccountInvited, "invite");
        s.Harness.SignOut();
        await account.AcceptInvite(third, new AcceptInviteModel { Password = Good });
        await Assert.ThrowsAsync<EntityNotFoundException>(() => account.AcceptInvite(third, new AcceptInviteModel { Password = "another-pass-1" }));
    }

    [Fact]
    public async Task AnInvitation_RefusesAWeakPassword_AndTheLinkStillWorksAfterwards()
    {
        using var s = await Scenario.Create();
        await InviteSomeone(s);
        var token = await LinkIn(s, NotificationKindConstants.AccountInvited, "invite");
        s.Harness.SignOut();

        await Assert.ThrowsAsync<RequestValidationException>(() => s.Harness.Get<IAccountService>().AcceptInvite(token, new AcceptInviteModel { Password = "short1" }));
        await s.Harness.Get<IAccountService>().AcceptInvite(token, new AcceptInviteModel { Password = Good });
    }

    [Fact]
    public async Task RevokingAnInvitation_KillsTheLink_AndDeactivatesTheAccount()
    {
        using var s = await Scenario.Create();
        var invited = await InviteSomeone(s);
        var token = await LinkIn(s, NotificationKindConstants.AccountInvited, "invite");

        s.Harness.SignInAs(s.Admin);
        var revoked = await s.Harness.Get<IUserService>().RevokeInvite(invited.UserId);
        Assert.Equal(UserStatusConstants.Deactivated, revoked.Status);

        s.Harness.SignOut();
        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IAccountService>().AcceptInvite(token, new AcceptInviteModel { Password = Good }));
    }

    [Fact]
    public async Task AnAdminWhoGivesAPassword_CreatesAnActiveAccount_WithoutAnInvitation()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var created = await s.Harness.Get<IUserService>().Create(new CreateUserModel { Email = "set@agency.test", DisplayName = "Set", Role = UserRoleConstants.Billing, Password = Good });

        Assert.Equal(UserStatusConstants.Active, created.Status);
        Assert.Empty(await Messages(s, NotificationKindConstants.AccountInvited));
        Assert.Equal(created.UserId, (await SignIn(s, created.Email, Good)).UserId);
    }

    [Fact]
    public async Task CreatingAnAccount_NeedsEitherAPasswordOrAnInvitation()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);

        await Assert.ThrowsAsync<RequestValidationException>(() => s.Harness.Get<IUserService>().Create(
            new CreateUserModel { Email = "x@agency.test", DisplayName = "X", Role = UserRoleConstants.Billing, SendInvite = false }));
    }

    [Fact]
    public async Task AskingForAReset_SaysNothingAboutTheAddress_AndOnlyAKnownActiveAccountGetsAMessage()
    {
        using var s = await Scenario.Create();
        s.Harness.SignOut();
        var account = s.Harness.Get<IAccountService>();

        await account.RequestPasswordReset(new RequestPasswordResetModel { Email = "nobody@nowhere.test" });
        Assert.Empty(await Messages(s, NotificationKindConstants.PasswordReset));
        Assert.Empty(s.Context.UserToken);

        var billing = await s.Context.AppUser.FirstAsync(x => x.Id == s.Billing.Id);
        await account.RequestPasswordReset(new RequestPasswordResetModel { Email = billing.Email });
        Assert.Single(await Messages(s, NotificationKindConstants.PasswordReset));

        billing.IsActive = false;
        await s.Context.SaveChangesAsync();
        await account.RequestPasswordReset(new RequestPasswordResetModel { Email = billing.Email });
        Assert.Single(await Messages(s, NotificationKindConstants.PasswordReset));
    }

    [Fact]
    public async Task AResetLink_SetsThePassword_EndsEarlierSessions_ClearsALockout_AndWorksOnce()
    {
        using var s = await Scenario.Create();
        var admin = await s.Context.AppUser.FirstAsync(x => x.Id == s.Admin.Id);
        admin.PasswordHash = PasswordHasher.Hash(Good);
        admin.LockedUntilTimestamp = ServiceHarness.Now.AddMinutes(10);
        var stampBefore = admin.SecurityStamp;
        await s.Context.SaveChangesAsync();

        s.Harness.SignOut();
        await s.Harness.Get<IAccountService>().RequestPasswordReset(new RequestPasswordResetModel { Email = admin.Email });
        var token = await LinkIn(s, NotificationKindConstants.PasswordReset, "reset-password");

        var result = await s.Harness.Get<IAccountService>().ResetPassword(token, new ResetPasswordModel { NewPassword = "brand-new-pass-7" });
        Assert.NotEqual(stampBefore, Stamp(result));

        await Fail(s, admin.Email, Good);
        Assert.Equal(admin.Id, (await SignIn(s, admin.Email, "brand-new-pass-7")).UserId);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IAccountService>().ResetPassword(token, new ResetPasswordModel { NewPassword = "yet-another-pass-3" }));
    }

    [Fact]
    public async Task AShortCode_StandsForTheResetToken()
    {
        using var s = await Scenario.Create();
        var user = await s.Context.AppUser.FirstAsync(x => x.Id == s.Billing.Id);
        user.PasswordHash = PasswordHasher.Hash(Good);
        user.PhoneE164 = "+12025550143";
        user.SmsOptInTimestamp = ServiceHarness.Now;
        await s.Context.SaveChangesAsync();

        s.Harness.SignOut();
        await s.Harness.Get<IAccountService>().RequestPasswordReset(new RequestPasswordResetModel { Email = user.Email });

        // The text carries the short link, which opens the same reset.
        var code = await LinkIn(s, NotificationKindConstants.PasswordReset, "r", NotificationChannelConstants.Sms);
        Assert.Equal(12, code.Length);
        await s.Harness.Get<IAccountService>().ResetPassword(code, new ResetPasswordModel { NewPassword = "text-me-this-1" });
        Assert.Equal(user.Id, (await SignIn(s, user.Email, "text-me-this-1")).UserId);
    }

    [Fact]
    public async Task ResetAndSignInRequests_AreLimitedToThreeAnHourPerAccount()
    {
        var (configure, clock) = WithClock();
        using var s = await Scenario.Create(configure: configure);
        var user = await s.Context.AppUser.FirstAsync(x => x.Id == s.ClinicianUser.Id);
        user.PasswordHash = PasswordHasher.Hash(Good);
        await s.Context.SaveChangesAsync();

        s.Harness.SignOut();
        var account = s.Harness.Get<IAccountService>();
        for (var i = 0; i < 5; i++)
            await account.RequestPasswordReset(new RequestPasswordResetModel { Email = user.Email });
        Assert.Equal(3, (await Messages(s, NotificationKindConstants.PasswordReset)).Count);

        clock.Value = clock.Value.AddMinutes(61);
        await account.RequestPasswordReset(new RequestPasswordResetModel { Email = user.Email });
        Assert.Equal(4, (await Messages(s, NotificationKindConstants.PasswordReset)).Count);
    }

    [Fact]
    public async Task FiveWrongPasswords_LockTheAccountForFifteenMinutes_EvenTheRightOneIsRefused_AndThePersonIsEmailed()
    {
        var (configure, clock) = WithClock();
        using var s = await Scenario.Create(configure: configure);
        var user = await s.Context.AppUser.FirstAsync(x => x.Id == s.Billing.Id);
        user.PasswordHash = PasswordHasher.Hash(Good);
        await s.Context.SaveChangesAsync();

        for (var i = 0; i < 4; i++)
            await Fail(s, user.Email, "wrong-password-1");
        Assert.Empty(await Messages(s, NotificationKindConstants.SecurityAlert));

        await Fail(s, user.Email, "wrong-password-1");
        Assert.Single(await Messages(s, NotificationKindConstants.SecurityAlert));

        // Locked: the right password gets the same answer as a wrong one.
        await Fail(s, user.Email, Good);
        clock.Value = clock.Value.AddMinutes(14);
        await Fail(s, user.Email, Good);

        s.Harness.SignInAs(s.Admin);
        Assert.Equal(UserStatusConstants.Locked, (await s.Harness.Get<IUserService>().List(new UserQueryModel { PageSize = 100 })).Items.Single(x => x.UserId == user.Id).Status);

        clock.Value = clock.Value.AddMinutes(2);
        Assert.Equal(user.Id, (await SignIn(s, user.Email, Good)).UserId);
    }

    [Fact]
    public async Task AGoodSignIn_ResetsTheFailureCount()
    {
        using var s = await Scenario.Create();
        var user = await s.Context.AppUser.FirstAsync(x => x.Id == s.Billing.Id);
        user.PasswordHash = PasswordHasher.Hash(Good);
        await s.Context.SaveChangesAsync();

        for (var i = 0; i < 4; i++)
            await Fail(s, user.Email, "wrong-password-1");
        await SignIn(s, user.Email, Good);
        for (var i = 0; i < 4; i++)
            await Fail(s, user.Email, "wrong-password-1");

        Assert.Equal(user.Id, (await SignIn(s, user.Email, Good)).UserId);
    }

    [Fact]
    public async Task AnAdmin_CanUnlockAnAccount()
    {
        using var s = await Scenario.Create();
        var user = await s.Context.AppUser.FirstAsync(x => x.Id == s.Billing.Id);
        user.PasswordHash = PasswordHasher.Hash(Good);
        user.LockedUntilTimestamp = ServiceHarness.Now.AddMinutes(10);
        await s.Context.SaveChangesAsync();
        await Fail(s, user.Email, Good);

        s.Harness.SignInAs(s.Admin);
        var unlocked = await s.Harness.Get<IUserService>().Unlock(user.Id);
        Assert.Equal(UserStatusConstants.Active, unlocked.Status);
        Assert.Equal(user.Id, (await SignIn(s, user.Email, Good)).UserId);
    }

    [Fact]
    public async Task TheSecurityStamp_ChangesWithPasswordRoleAndActiveFlag_AndRidesInTheToken()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var users = s.Harness.Get<IUserService>();
        var created = await users.Create(new CreateUserModel { Email = "stamp@agency.test", DisplayName = "Stamp", Role = UserRoleConstants.Billing, Password = Good });
        var first = Stamp(await SignIn(s, created.Email, Good));

        s.Harness.SignInAs(s.Admin);
        await users.Update(created.UserId, new UpdateUserModel { DisplayName = "Stamp Renamed", Role = UserRoleConstants.Billing, IsActive = true });
        Assert.Equal(first, Stamp(await SignIn(s, created.Email, Good)));

        s.Harness.SignInAs(s.Admin);
        await users.Update(created.UserId, new UpdateUserModel { DisplayName = "Stamp", Role = UserRoleConstants.Payroll, IsActive = true });
        var second = Stamp(await SignIn(s, created.Email, Good));
        Assert.NotEqual(first, second);

        s.Harness.SignInAs(s.Admin);
        await users.Update(created.UserId, new UpdateUserModel { DisplayName = "Stamp", Role = UserRoleConstants.Payroll, IsActive = true, NewPassword = "changed-by-admin-2" });
        var third = Stamp(await SignIn(s, created.Email, "changed-by-admin-2"));
        Assert.NotEqual(second, third);

        s.Harness.SignInAs(s.Admin);
        await users.Update(created.UserId, new UpdateUserModel { DisplayName = "Stamp", Role = UserRoleConstants.Payroll, IsActive = false });
        s.Harness.SignInAs(s.Admin);
        await users.Update(created.UserId, new UpdateUserModel { DisplayName = "Stamp", Role = UserRoleConstants.Payroll, IsActive = true });
        Assert.NotEqual(third, Stamp(await SignIn(s, created.Email, "changed-by-admin-2")));
    }

    [Fact]
    public async Task ChangingYourOwnPassword_EndsOtherSessions_ButReturnsATokenForThisOne()
    {
        using var s = await Scenario.Create();
        var user = await s.Context.AppUser.FirstAsync(x => x.Id == s.Billing.Id);
        user.PasswordHash = PasswordHasher.Hash(Good);
        await s.Context.SaveChangesAsync();
        var before = Stamp(await SignIn(s, user.Email, Good));

        s.Harness.SignInAs(s.Billing);
        var result = await s.Harness.Get<IAuthService>().ChangePassword(new ChangePasswordModel { CurrentPassword = Good, NewPassword = "fresh-password-4" });

        Assert.NotEqual(before, Stamp(result));
        Assert.Equal(user.Id, (await SignIn(s, user.Email, "fresh-password-4")).UserId);
    }

    [Fact]
    public async Task ASignInLink_IsForCliniciansAndApprovers_SingleUse_AndShortLived()
    {
        var (configure, clock) = WithClock();
        using var s = await Scenario.Create(configure: configure);
        foreach (var user in await s.Context.AppUser.ToListAsync())
            user.PasswordHash = PasswordHasher.Hash(Good);
        await s.Context.SaveChangesAsync();

        s.Harness.SignOut();
        var account = s.Harness.Get<IAccountService>();
        await account.RequestSignInLink(new RequestSignInLinkModel { Email = s.Admin.Email });
        Assert.Empty(await Messages(s, NotificationKindConstants.SignInLink));

        await account.RequestSignInLink(new RequestSignInLinkModel { Email = s.ClinicianUser.Email });
        var token = await LinkIn(s, NotificationKindConstants.SignInLink, "sign-in-link");
        var result = await account.RedeemSignInLink(token);
        Assert.Equal(s.ClinicianUser.Id, result.UserId);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => account.RedeemSignInLink(token));

        await account.RequestSignInLink(new RequestSignInLinkModel { Email = s.Approver.Email });
        var late = await LinkIn(s, NotificationKindConstants.SignInLink, "sign-in-link");
        clock.Value = clock.Value.AddMinutes(16);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => account.RedeemSignInLink(late));
    }

    [Fact]
    public async Task ASignInLink_IsNotSentToAnAccountThatNeverChoseAPassword()
    {
        using var s = await Scenario.Create();
        await InviteSomeone(s, UserRoleConstants.Clinician, "invited.clinician@agency.test");

        s.Harness.SignOut();
        await s.Harness.Get<IAccountService>().RequestSignInLink(new RequestSignInLinkModel { Email = "invited.clinician@agency.test" });

        Assert.Empty(await Messages(s, NotificationKindConstants.SignInLink));
    }

    [Fact]
    public async Task ActivatingAnAssignment_InvitesAClinicianWhoHasNoAccount_Once()
    {
        using var s = await Scenario.Create();
        var clinician = new Clinician { FirstName = "Nova", LastName = "Locum", Email = "nova.locum@agency.test" };
        s.Context.Clinician.Add(clinician);
        await s.Context.SaveChangesAsync();

        s.Harness.SignInAs(s.Admin);
        var assignments = s.Harness.Get<IAssignmentService>();
        var model = new SaveAssignmentModel
        {
            ClinicianId = clinician.Id,
            FacilityId = s.Facility.Id,
            StartDate = new LocalDate(2026, 11, 1),
            EndDate = new LocalDate(2026, 12, 31),
            Title = "Locum",
            Status = AssignmentStatusConstants.Draft,
        };
        var created = await assignments.Create(model);

        // A draft invites nobody.
        Assert.Empty(await Messages(s, NotificationKindConstants.AccountInvited));

        model.Status = AssignmentStatusConstants.Active;
        await assignments.Update(created.AssignmentId, model);

        var linked = await s.Context.Clinician.AsNoTracking().FirstAsync(x => x.Id == clinician.Id);
        Assert.NotNull(linked.AppUserId);
        var invited = await s.Context.AppUser.AsNoTracking().FirstAsync(x => x.Id == linked.AppUserId);
        Assert.Equal(UserRoleConstants.Clinician, invited.Role);
        Assert.Equal(string.Empty, invited.PasswordHash);
        Assert.Single(await Messages(s, NotificationKindConstants.AccountInvited));

        // Saving it again does not invite twice.
        await assignments.Update(created.AssignmentId, model);
        Assert.Single(await Messages(s, NotificationKindConstants.AccountInvited));
    }

    [Fact]
    public async Task ProfileUpdate_ChangesOnlyTheName()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Billing);

        var updated = await s.Harness.Get<IAuthService>().UpdateProfile(new UpdateProfileModel { DisplayName = "  Robin Billing  " });

        Assert.Equal("Robin Billing", updated.DisplayName);
        Assert.Equal(UserRoleConstants.Billing, updated.Role);
    }
}
