namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Jwt</c> configuration section. Shared between
/// <c>Nullref.Timesheets.DataStorage.Services.Core</c> (issues tokens via <c>TokenService</c>)
/// and <c>Nullref.Timesheets.WebsiteApi</c> (validates them via the JwtBearer middleware), so
/// both layers sign and verify against the same local key rather than a third-party identity
/// provider.
/// </summary>
/// <remarks>
/// <see cref="Audience"/> is not optional in practice. <c>TokenService</c> passes it straight to
/// <c>JwtSecurityToken</c>, and an empty string makes the library omit the <c>aud</c> claim
/// entirely — while the API's <c>TokenValidationParameters</c> still sets
/// <c>ValidateAudience = true</c>. The symptom is a successful login followed by a 401 on the
/// very next authenticated call. Every deployment must set all four values.
/// </remarks>
public class JwtSettings
{
    public string Issuer { get; set; }
    public string Audience { get; set; }
    public string SigningKey { get; set; }
    public int ExpirationDays { get; set; } = 30;
}
