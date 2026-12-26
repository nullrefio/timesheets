namespace Nullref.Timesheets.DataStorage.Configuration;

internal class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        // Fluent unique index: see AppUserConfiguration for why [Indexed(isUnique)] is not enough.
        builder.HasIndex(x => new { x.AppUserId, x.Kind }).IsUnique();
    }
}
