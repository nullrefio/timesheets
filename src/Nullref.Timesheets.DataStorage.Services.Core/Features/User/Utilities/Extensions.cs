using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.User.Utilities;

public static class Extensions
{
    public static UserModel ToModel(this DbEntity.AppUser item, DateTime now, List<Guid> facilityIds)
    {
        var status = StatusOf(item, now);

        return new()
        {
            UserId = item.Id,
            Email = item.Email,
            DisplayName = item.DisplayName,
            Role = item.Role,
            IsActive = item.IsActive,
            Status = status,
            LastLoginUtc = item.LastLoginTimestamp?.ToLocalDateTime(),
            LockedUntilUtc = status == UserStatusConstants.Locked ? item.LockedUntilTimestamp?.ToLocalDateTime() : null,
            FacilityIds = item.Role == UserRoleConstants.Approver ? facilityIds : [],
        };
    }

    public static UserStatusConstants StatusOf(DbEntity.AppUser item, DateTime now)
    {
        if (!item.IsActive)
            return UserStatusConstants.Deactivated;
        if (item.PasswordHash == string.Empty)
            return UserStatusConstants.Invited;
        if (item.LockedUntilTimestamp is { } until && until > now)
            return UserStatusConstants.Locked;

        return UserStatusConstants.Active;
    }
}
