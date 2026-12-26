namespace Nullref.Timesheets.DataStorage.Configuration;

internal class UserTokenConfiguration : IEntityTypeConfiguration<UserToken>
{
    public void Configure(EntityTypeBuilder<UserToken> builder)
    {
        builder.HasOne(x => x.AppUser)
               .WithMany()
               .HasForeignKey(x => x.AppUserId)
               .HasPrincipalKey(x => x.Id)
               .OnDelete(DeleteBehavior.Restrict);

        // Fluent unique indexes: see AppUserConfiguration for why [Indexed(isUnique)] is not enough.
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => x.ShortCode).IsUnique();
    }
}
