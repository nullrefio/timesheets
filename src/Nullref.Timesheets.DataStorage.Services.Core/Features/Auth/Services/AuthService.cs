using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;

public interface IAuthService
{
    [CommandMethod]
    Task<TokenResultModel> Login(LoginModel model);
    [QueryMethod]
    Task<CurrentUserModel> GetCurrent();
    [CommandMethod]
    Task<TokenResultModel> ChangePassword(ChangePasswordModel model);
    [CommandMethod]
    Task<CurrentUserModel> UpdateProfile(UpdateProfileModel model);
}

/// <summary>Local email-and-password sign-in for every account type, and the signed-in account's own profile.</summary>
/// <remarks>
/// A wrong password, an unknown address and a disabled account all give the same
/// <see cref="UnauthorizedException"/>, so the endpoint is not an oracle for which addresses exist.
/// An unknown address still pays for one password hash, so response time does not give it away either.
/// Five wrong passwords in a row lock the account for fifteen minutes (the person is emailed); while it is locked even the right password is
/// refused with the same answer. An invited account that has not chosen a password cannot sign in by password.
/// </remarks>
[ScopedLifetime]
public class AuthService : ServiceBase, IAuthService
{
    // Hash of a throwaway string, verified against when the address is unknown (timing parity).
    private static readonly string s_decoyHash = PasswordHasher.Hash("decoy-password-1");

    private readonly ITokenService _tokenService;
    private readonly IAccountMessenger _messenger;

    public AuthService(IServiceConfiguration serviceConfiguration, ITokenService tokenService, IAccountMessenger messenger)
        : base(serviceConfiguration)
    {
        _tokenService = tokenService.ThrowIfArgumentNull();
        _messenger = messenger.ThrowIfArgumentNull();
    }

    public async Task<TokenResultModel> Login(LoginModel model)
    {
        model.Validate();

        var user = await _context.AppUser
            .FirstOrDefaultAsync(x => x.Email == model.Email);

        var hasPassword = !string.IsNullOrEmpty(user?.PasswordHash);
        var hash = hasPassword ? user!.PasswordHash : s_decoyHash;
        var passwordOk = PasswordHasher.Verify(model.Password, hash) && hasPassword;

        if (user is null || !user.IsActive || !hasPassword)
            throw new UnauthorizedException();

        var now = _dateService.CurrentDate;

        if (user.LockedUntilTimestamp > now)
            throw new UnauthorizedException();

        if (!passwordOk)
        {
            user.FailedLoginCount++;
            var locks = user.FailedLoginCount >= AccountSecurity.MaxFailedLogins;
            if (locks)
            {
                user.LockedUntilTimestamp = now.AddMinutes(AccountSecurity.LockoutMinutes);
                user.FailedLoginCount = 0;
            }

            await _context.SaveChangesAsync();
            if (locks)
                await _messenger.SendLockoutAlert(user);

            throw new UnauthorizedException();
        }

        user.FailedLoginCount = 0;
        user.LockedUntilTimestamp = null;
        user.LastLoginTimestamp = now;
        await _context.SaveChangesAsync();

        return _tokenService.CreateResult(user, now);
    }

    public async Task<CurrentUserModel> GetCurrent()
    {
        var user = await GetCaller();

        return new CurrentUserModel
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            Role = user.Role,
            Permissions = RolePermissions.For(user.Role).ToList(),
            ClinicianId = await GetCallerClinicianId(),
            FacilityIds = await GetCallerFacilityIds(),
        };
    }

    public async Task<TokenResultModel> ChangePassword(ChangePasswordModel model)
    {
        model.Validate();

        var user = await _context.AppUser
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId && x.IsActive);

        if (user is null)
            throw new UnauthorizedException();

        if (!PasswordHasher.Verify(model.CurrentPassword, user.PasswordHash))
            throw new UnauthorizedException();

        user.PasswordHash = PasswordHasher.Hash(model.NewPassword);
        // Every other session ends; the caller gets a token for the new stamp so this one carries on.
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await _context.SaveChangesAsync();

        return _tokenService.CreateResult(user, _dateService.CurrentDate);
    }

    public async Task<CurrentUserModel> UpdateProfile(UpdateProfileModel model)
    {
        model.Validate();

        var user = await _context.AppUser
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId && x.IsActive);
        if (user is null)
            throw new UnauthorizedException();

        user.DisplayName = model.DisplayName;
        await _context.SaveChangesAsync();

        return await GetCurrent();
    }
}
