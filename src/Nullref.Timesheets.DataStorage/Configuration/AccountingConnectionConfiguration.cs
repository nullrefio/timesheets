namespace Nullref.Timesheets.DataStorage.Configuration;

internal class AccountingConnectionConfiguration : IEntityTypeConfiguration<AccountingConnection>
{
    public void Configure(EntityTypeBuilder<AccountingConnection> builder)
    {
        // IndexedAttribute(isUnique: true) builds a NON-unique index in this package version, so the unique index is declared here.
        builder.HasIndex(x => x.Provider).IsUnique();
    }
}
