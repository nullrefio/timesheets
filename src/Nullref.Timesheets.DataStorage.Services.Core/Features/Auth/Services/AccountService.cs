using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;

public interface IAccountService
{
    [CommandMethod]
    Task RequestPasswordReset(RequestPasswordResetModel model);
    [CommandMethod]
    Task<TokenResultModel> ResetPassword(string token, ResetPasswordModel model);
    [QueryMethod("Find")]
    Task<AccountTokenInfoModel> GetToken(string token, UserTokenPurposeConstants purpose);
    [CommandMethod]
    Task<TokenResultModel> AcceptInvite(string token, AcceptInviteModel model);
    [CommandMethod]
    Task RequestSignInLink(RequestSignInLinkModel model);
    [CommandMethod]
    Task<TokenResultModel> RedeemSignInLink(string token);
}

/// <summary>
/// The anonymous account flows: accept an invitation, forget a password, sign in from an emailed link. The token is the credential, so there
/// is no caller and no permission check.
/// </summary>
/// <remarks>
/// <para>
/// Asking for a reset or a sign-in link always succeeds and says nothing about whether the address has an account; the message goes
/// only to the person whose account it is. A token that is unknown, expired, already used or whose account is off gets the same 404
/// whichever it is. Using a token spends it; a reset or an accepted invitation also ends every session that existed (the security stamp
/// changes) and clears a lockout.
/// </para>
/// </remarks>
[ScopedLifetime]
public class AccountService : ServiceBase, IAccountService
{
    private readonly IAccountMessenger _messenger;
    private readonly ITokenService _tokenService;

    public AccountService(IServiceConfiguration serviceConfiguration, IAccountMessenger messenger, ITokenService tokenService)
        : base(serviceConfiguration)
    {
        _messenger = messenger.ThrowIfArgumentNull();
        _tokenService = tokenService.ThrowIfArgumentNull();
    }

    public async Task RequestPasswordReset(RequestPasswordResetModel model)
    {
        model.Validate();

        var user = await _context.AppUser.FirstOrDefaultAsync(x => x.Email == model.Email && x.IsActive);
        if (user is not null)
            await _messenger.SendPasswordReset(user);
    }

    public async Task RequestSignInLink(RequestSignInLinkModel model)
    {
        model.Validate();

        var user = await _context.AppUser.FirstOrDefaultAsync(x => x.Email == model.Email && x.IsActive && x.PasswordHash != string.Empty);
        if (user is not null)
            await _messenger.SendSignInLink(user);
    }

    public async Task<AccountTokenInfoModel> GetToken(string token, UserTokenPurposeConstants purpose)
    {
        if (purpose is not (UserTokenPurposeConstants.Invite or UserTokenPurposeConstants.PasswordReset))
            throw new EntityNotFoundException(nameof(_context.UserToken));

        var (_, user) = await FindLive(token, purpose);
        return new AccountTokenInfoModel { DisplayName = user.DisplayName, Email = user.Email, Role = user.Role };
    }

    public async Task<TokenResultModel> AcceptInvite(string token, AcceptInviteModel model)
    {
        model.Validate();

        var (entry, user) = await FindLive(token, UserTokenPurposeConstants.Invite);
        return await SetPasswordAndSignIn(entry, user, model.Password);
    }

    public async Task<TokenResultModel> ResetPassword(string token, ResetPasswordModel model)
    {
        model.Validate();

        var (entry, user) = await FindLive(token, UserTokenPurposeConstants.PasswordReset);
        return await SetPasswordAndSignIn(entry, user, model.NewPassword);
    }

    public async Task<TokenResultModel> RedeemSignInLink(string token)
    {
        var (entry, user) = await FindLive(token, UserTokenPurposeConstants.SignInLink);
        var now = _dateService.CurrentDate;

        // A locked, invited or role-ineligible account gets no sign-in link, even with a valid token.
        if (user.PasswordHash == string.Empty || !AccountSecurity.AllowsSignInLink(user.Role) || user.LockedUntilTimestamp > now)
            throw new EntityNotFoundException(nameof(_context.UserToken));

        entry.UsedTimestamp = now;
        user.LastLoginTimestamp = now;
        await _context.SaveChangesAsync();

        return _tokenService.CreateResult(user, now);
    }

    private async Task<TokenResultModel> SetPasswordAndSignIn(DbEntity.UserToken entry, DbEntity.AppUser user, string password)
    {
        var now = _dateService.CurrentDate;

        user.PasswordHash = PasswordHasher.Hash(password);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.FailedLoginCount = 0;
        user.LockedUntilTimestamp = null;
        user.LastLoginTimestamp = now;

        // The token is spent, and so is every other unused password-setting token the account holds.
        var open = await _context.UserToken
            .Where(x => x.AppUserId == user.Id && x.UsedTimestamp == null
                && (x.Purpose == UserTokenPurposeConstants.Invite || x.Purpose == UserTokenPurposeConstants.PasswordReset))
            .ToListAsync();
        foreach (var item in open)
            item.UsedTimestamp = now;
        entry.UsedTimestamp = now;

        await _context.SaveChangesAsync();

        return _tokenService.CreateResult(user, now);
    }

    /// <summary>The live token (matched by token or short code), tracked, and its active account.</summary>
    private async Task<(DbEntity.UserToken Token, DbEntity.AppUser User)> FindLive(string token, UserTokenPurposeConstants purpose)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 200)
            throw new EntityNotFoundException(nameof(_context.UserToken));

        var hash = SecureToken.Hash(token);
        var now = _dateService.CurrentDate;

        var entry = await _context.UserToken
            .FirstOrDefaultAsync(x => (x.TokenHash == hash || x.ShortCode == token) && x.Purpose == purpose && x.UsedTimestamp == null && x.ExpiresTimestamp > now);
        if (entry is null)
            throw new EntityNotFoundException(nameof(_context.UserToken));

        var user = await _context.AppUser.FirstOrDefaultAsync(x => x.Id == entry.AppUserId && x.IsActive);
        if (user is null)
            throw new EntityNotFoundException(nameof(_context.UserToken));

        return (entry, user);
    }
}
