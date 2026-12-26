using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>What a successful sign-in returns: the bearer token, when it dies, and who it is.</summary>
[ReadOnly(true)]
public class TokenResultModel : AbstractValidatableModel, IModel
{
    public readonly struct MaxLengthValues
    {
        public const int Role = 20;
        public const int AccessToken = 4096;
    }

    [Required]
    [MaxLength(MaxLengthValues.AccessToken)]
    public string AccessToken { get; internal set; } = string.Empty;

    /// <summary>When the token expires, as a UTC wall-clock time.</summary>
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime ExpiresAtUtc { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.Role)]
    public string Role { get; internal set; } = string.Empty;

    [Required]
    public Guid UserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;
}
