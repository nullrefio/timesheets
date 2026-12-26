using System.Globalization;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;

/// <summary>
/// Makes the one-time tokens behind an invitation, a password reset and a sign-in link, and sends the messages that carry them.
/// Internal to the service layer: not an API operation.
/// </summary>
public interface IAccountMessenger
{
    /// <summary>A fresh invitation for <paramref name="user"/>; older unused invitations stop working.</summary>
    Task SendInvite(DbEntity.AppUser user);

    /// <summary>A reset link. Quietly does nothing once the account has had its hourly limit of recovery messages.</summary>
    Task SendPasswordReset(DbEntity.AppUser user);

    /// <summary>A sign-in link, for the roles that may use one. Quietly does nothing for any other account or past the hourly limit.</summary>
    Task SendSignInLink(DbEntity.AppUser user);

    /// <summary>Tells the person someone has been failing to sign in to their account.</summary>
    Task SendLockoutAlert(DbEntity.AppUser user);

    /// <summary>
    /// A clinician with an email address and no account gets one (Clinician role, no password yet) and an invitation. Used when an
    /// assignment is activated. Does nothing when the clinician already has an account, has no address, or the address belongs to someone else.
    /// </summary>
    Task InviteClinicianIfNeeded(Guid clinicianId);
}

[ScopedLifetime]
public class AccountMessenger : ServiceBase, IAccountMessenger
{
    private readonly INotificationService _notificationService;
    private readonly ApprovalLinkSettings _settings;

    public AccountMessenger(IServiceConfiguration serviceConfiguration, INotificationService notificationService, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _notificationService = notificationService.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task SendInvite(DbEntity.AppUser user)
    {
        var (token, shortCode) = await IssueToken(user, UserTokenPurposeConstants.Invite, TimeSpan.FromDays(AccountSecurity.InviteDays));

        await _notificationService.Send(new NotificationRequest
        {
            Kind = NotificationKindConstants.AccountInvited,
            RecipientUserId = user.Id,
            Email = user.Email,
            Name = user.DisplayName,
            Data = Links(token, shortCode, "invite", "i")
                .With("name", user.DisplayName)
                .With("role", user.Role.ToString())
                .With("expiresDays", AccountSecurity.InviteDays.ToString(CultureInfo.InvariantCulture)),
        });
    }

    public async Task SendPasswordReset(DbEntity.AppUser user)
    {
        if (await RecoveryLimitReached(user))
            return;

        var (token, shortCode) = await IssueToken(user, UserTokenPurposeConstants.PasswordReset, TimeSpan.FromMinutes(AccountSecurity.PasswordResetMinutes));

        await _notificationService.Send(new NotificationRequest
        {
            Kind = NotificationKindConstants.PasswordReset,
            RecipientUserId = user.Id,
            Email = user.Email,
            Name = user.DisplayName,
            Data = Links(token, shortCode, "reset-password", "r")
                .With("name", user.DisplayName)
                .With("expiresMinutes", AccountSecurity.PasswordResetMinutes.ToString(CultureInfo.InvariantCulture)),
        });
    }

    public async Task SendSignInLink(DbEntity.AppUser user)
    {
        if (!AccountSecurity.AllowsSignInLink(user.Role) || await RecoveryLimitReached(user))
            return;

        var (token, shortCode) = await IssueToken(user, UserTokenPurposeConstants.SignInLink, TimeSpan.FromMinutes(AccountSecurity.SignInLinkMinutes));

        await _notificationService.Send(new NotificationRequest
        {
            Kind = NotificationKindConstants.SignInLink,
            RecipientUserId = user.Id,
            Email = user.Email,
            Name = user.DisplayName,
            Data = Links(token, shortCode, "sign-in-link", "s")
                .With("expiresMinutes", AccountSecurity.SignInLinkMinutes.ToString(CultureInfo.InvariantCulture)),
        });
    }

    public async Task SendLockoutAlert(DbEntity.AppUser user)
    {
        await _notificationService.Send(new NotificationRequest
        {
            Kind = NotificationKindConstants.SecurityAlert,
            RecipientUserId = user.Id,
            Email = user.Email,
            Name = user.DisplayName,
            Data = new NotificationData()
                .With("name", user.DisplayName)
                .With("time", NotificationFormat.Time(_dateService.CurrentDate))
                .With("lockMinutes", AccountSecurity.LockoutMinutes.ToString(CultureInfo.InvariantCulture))
                .With("url", $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/forgot-password"),
        });
    }

    public async Task InviteClinicianIfNeeded(Guid clinicianId)
    {
        var clinician = await _context.Clinician.FirstOrDefaultAsync(x => x.Id == clinicianId);
        if (clinician is null || clinician.AppUserId is not null || string.IsNullOrWhiteSpace(clinician.Email) || !clinician.IsActive)
            return;

        var email = clinician.Email.Trim();
        if (await _context.AppUser.AnyAsync(x => x.Email == email))
            return;

        var user = new DbEntity.AppUser
        {
            Email = email,
            DisplayName = $"{clinician.FirstName} {clinician.LastName}".Trim(),
            Role = UserRoleConstants.Clinician,
            PasswordHash = string.Empty,
            IsActive = true,
        };
        _context.AppUser.Add(user);
        clinician.AppUserId = user.Id;
        await _context.SaveChangesAsync();

        await SendInvite(user);
    }

    private NotificationData Links(string token, string shortCode, string path, string shortPrefix)
        => new NotificationData()
            .With("url", $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/{path}/{token}")
            .With("shortUrl", NotificationFormat.ShortLink(_settings, shortCode, shortPrefix));

    /// <summary>Makes the token, retiring this person's older unused tokens of the same purpose. Only the hash is stored.</summary>
    private async Task<(string Token, string ShortCode)> IssueToken(DbEntity.AppUser user, UserTokenPurposeConstants purpose, TimeSpan lifetime)
    {
        var now = _dateService.CurrentDate;

        var older = await _context.UserToken
            .Where(x => x.AppUserId == user.Id && x.Purpose == purpose && x.UsedTimestamp == null)
            .ToListAsync();
        foreach (var item in older)
            item.UsedTimestamp = now;

        var token = SecureToken.Generate();
        var shortCode = SecureToken.GenerateShortCode();
        _context.UserToken.Add(new DbEntity.UserToken
        {
            AppUserId = user.Id,
            Purpose = purpose,
            TokenHash = SecureToken.Hash(token),
            ShortCode = shortCode,
            IssuedTimestamp = now,
            ExpiresTimestamp = now.Add(lifetime),
        });
        await _context.SaveChangesAsync();

        return (token, shortCode);
    }

    private async Task<bool> RecoveryLimitReached(DbEntity.AppUser user)
    {
        var since = _dateService.CurrentDate.AddHours(-1);
        var made = await _context.UserToken.CountAsync(x => x.AppUserId == user.Id
            && (x.Purpose == UserTokenPurposeConstants.PasswordReset || x.Purpose == UserTokenPurposeConstants.SignInLink)
            && x.IssuedTimestamp > since);

        return made >= AccountSecurity.MaxRecoveryRequestsPerHour;
    }
}
