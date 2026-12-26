using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;

public interface ITokenService
{
    (string AccessToken, DateTime ExpiresAt) Create(Guid userId, string email, UserRoleConstants role, string securityStamp, DateTime now);

    /// <summary>The sign-in result for <paramref name="user"/>: a fresh token and who it is for.</summary>
    TokenResultModel CreateResult(DbEntity.AppUser user, DateTime now);
}

/// <summary>
/// Issues locally signed JWTs; no third-party identity provider is involved. The JwtBearer
/// middleware in the API verifies them with the same <see cref="JwtSettings"/>.
/// </summary>
/// <remarks>
/// The token carries the user id, the email, one role claim and the account's security stamp. It carries no permissions and no
/// facility ids: every service re-derives those from the database, so a stale token can never
/// carry stale authority. The API compares the stamp with the account's on every request, so changing a password, deactivating
/// the account or changing its role ends every session that was issued before.
/// </remarks>
[ScopedLifetime]
public class TokenService : ITokenService
{
    private readonly JwtSettings _settings;

    public TokenService(JwtSettings settings)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public const string StampClaim = "stamp";

    public (string AccessToken, DateTime ExpiresAt) Create(Guid userId, string email, UserRoleConstants role, string securityStamp, DateTime now)
    {
        var expiresAt = now.AddDays(_settings.ExpirationDays <= 0 ? 30 : _settings.ExpirationDays);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role.ToString()),
            new(StampClaim, securityStamp),
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public TokenResultModel CreateResult(DbEntity.AppUser user, DateTime now)
    {
        var (token, expiresAt) = Create(user.Id, user.Email, user.Role, user.SecurityStamp, now);

        return new TokenResultModel
        {
            AccessToken = token,
            ExpiresAtUtc = expiresAt.ToLocalDateTime(),
            Role = user.Role.ToString(),
            UserId = user.Id,
            DisplayName = user.DisplayName,
        };
    }
}
