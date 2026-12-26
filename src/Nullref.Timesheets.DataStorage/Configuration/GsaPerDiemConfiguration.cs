namespace Nullref.Timesheets.DataStorage.Configuration;

internal class GsaPerDiemConfiguration : IEntityTypeConfiguration<GsaPerDiem>
{
    public void Configure(EntityTypeBuilder<GsaPerDiem> builder)
    {
        // IndexedAttribute(isUnique: true) builds a NON-unique index in this package version, so the unique index is declared here.
        builder.HasIndex(x => new { x.FiscalYear, x.State, x.Locality }).IsUnique();
    }
}
