namespace Nullref.Timesheets.DataStorage.Configuration;

internal class RateLineConfiguration : IEntityTypeConfiguration<RateLine>
{
    public void Configure(EntityTypeBuilder<RateLine> builder)
    {
        builder.HasOne(x => x.RateCard)
               .WithMany(x => x.RateLineList)
               .HasForeignKey(x => x.RateCardId)
               .HasPrincipalKey(x => x.Id)
               // Restrict: these are historical facts. ContextBase forces Restrict on every FK anyway; dependents are deleted explicitly in the service.
               .OnDelete(DeleteBehavior.Restrict);

        // Unique indexes are declared fluently, with the matching [Indexed] kept for the name and column order:
        // IndexedAttribute(isUnique: true) in Nullref.EFCore.Extensions 2026.922.700 builds a NON-unique index
        // (standards.md section 3 exception). Revisit when the package is fixed.
        builder.HasIndex(x => new { x.RateCardId, x.RateType }).IsUnique();
    }
}
