using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>
/// The signed-in account as the website needs it: who, which role, which permissions. The website
/// uses <see cref="Permissions"/> to decide what to show; the API enforces them regardless.
/// </summary>
[ReadOnly(true)]
public class CurrentUserModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid UserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; internal set; }

    [Required]
    public List<PermissionConstants> Permissions { get; internal set; } = [];

    /// <summary>Set when the account is a clinician.</summary>
    public Guid? ClinicianId { get; internal set; }

    /// <summary>The facilities the account approves for. Empty unless the role is Approver.</summary>
    [Required]
    public List<Guid> FacilityIds { get; internal set; } = [];
}
