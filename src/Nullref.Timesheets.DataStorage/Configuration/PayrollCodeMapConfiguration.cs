namespace Nullref.Timesheets.DataStorage.Configuration;

internal class PayrollCodeMapConfiguration : IEntityTypeConfiguration<PayrollCodeMap>
{
    public void Configure(EntityTypeBuilder<PayrollCodeMap> builder)
    {
        // IndexedAttribute(isUnique: true) builds a NON-unique index in this package version, so the unique index is declared here.
        builder.HasIndex(x => x.Key).IsUnique();
    }
}
