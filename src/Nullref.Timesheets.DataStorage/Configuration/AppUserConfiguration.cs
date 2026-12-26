namespace Nullref.Timesheets.DataStorage.Configuration;

internal class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        // Unique indexes are declared fluently, with the matching [Indexed] kept for the name and column order:
        // IndexedAttribute(isUnique: true) in Nullref.EFCore.Extensions 2026.922.700 builds a NON-unique index
        // (standards.md section 3 exception). Revisit when the package is fixed.
        builder.HasIndex(x => x.Email).IsUnique();
    }
}
