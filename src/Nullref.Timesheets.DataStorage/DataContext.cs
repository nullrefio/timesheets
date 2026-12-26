namespace Nullref.Timesheets.DataStorage;

public class DataContext : Nullref.EFCore.Extensions.ContextBase
{
    // EntityDebugValidator runs on every SaveChanges in Debug builds only (standards.md §5): the
    // database never stores Guid.Empty or DateTime.MinValue / an Unspecified-kind DateTime.
#if DEBUG
    private const bool ValidateData = true;
#else
    private const bool ValidateData = false;
#endif

    public DataContext(IContextStartup startup, DbContextOptions options) : base(startup, options)
    {
        ChangeTracker.LazyLoadingEnabled = false;
    }

    public virtual DbSet<AppUser> AppUser { get; protected set; } = null!;
    public virtual DbSet<Clinician> Clinician { get; protected set; } = null!;
    public virtual DbSet<Facility> Facility { get; protected set; } = null!;
    public virtual DbSet<FacilityApprover> FacilityApprover { get; protected set; } = null!;
    public virtual DbSet<ApproverDelegation> ApproverDelegation { get; protected set; } = null!;
    public virtual DbSet<TimesheetFlag> TimesheetFlag { get; protected set; } = null!;
    public virtual DbSet<Assignment> Assignment { get; protected set; } = null!;
    public virtual DbSet<RateCard> RateCard { get; protected set; } = null!;
    public virtual DbSet<RateLine> RateLine { get; protected set; } = null!;
    public virtual DbSet<Holiday> Holiday { get; protected set; } = null!;
    public virtual DbSet<Timesheet> Timesheet { get; protected set; } = null!;
    public virtual DbSet<ShiftEntry> ShiftEntry { get; protected set; } = null!;
    public virtual DbSet<ShiftTemplate> ShiftTemplate { get; protected set; } = null!;
    public virtual DbSet<ClockPunch> ClockPunch { get; protected set; } = null!;
    public virtual DbSet<MileageRate> MileageRate { get; protected set; } = null!;
    public virtual DbSet<ExpensePolicy> ExpensePolicy { get; protected set; } = null!;
    public virtual DbSet<ApprovalEvent> ApprovalEvent { get; protected set; } = null!;
    public virtual DbSet<TimesheetAttestation> TimesheetAttestation { get; protected set; } = null!;
    public virtual DbSet<TimesheetDocument> TimesheetDocument { get; protected set; } = null!;
    public virtual DbSet<StateOvertimeDefault> StateOvertimeDefault { get; protected set; } = null!;
    public virtual DbSet<PayrollExportSetting> PayrollExportSetting { get; protected set; } = null!;
    public virtual DbSet<PayrollCodeMap> PayrollCodeMap { get; protected set; } = null!;
    public virtual DbSet<InvoicePayment> InvoicePayment { get; protected set; } = null!;
    public virtual DbSet<FacilityBillingContact> FacilityBillingContact { get; protected set; } = null!;
    public virtual DbSet<AccountingConnection> AccountingConnection { get; protected set; } = null!;
    public virtual DbSet<OvertimeWageSetting> OvertimeWageSetting { get; protected set; } = null!;
    public virtual DbSet<AssignmentRuleChange> AssignmentRuleChange { get; protected set; } = null!;
    public virtual DbSet<AuditEvent> AuditEvent { get; protected set; } = null!;
    public virtual DbSet<CredentialType> CredentialType { get; protected set; } = null!;
    public virtual DbSet<ClinicianCredential> ClinicianCredential { get; protected set; } = null!;
    public virtual DbSet<CredentialRequirement> CredentialRequirement { get; protected set; } = null!;
    public virtual DbSet<GsaPerDiem> GsaPerDiem { get; protected set; } = null!;
    public virtual DbSet<ApprovalLink> ApprovalLink { get; protected set; } = null!;
    public virtual DbSet<Expense> Expense { get; protected set; } = null!;
    public virtual DbSet<ExpenseReceipt> ExpenseReceipt { get; protected set; } = null!;
    public virtual DbSet<CalculatedLine> CalculatedLine { get; protected set; } = null!;
    public virtual DbSet<Invoice> Invoice { get; protected set; } = null!;
    public virtual DbSet<InvoiceLine> InvoiceLine { get; protected set; } = null!;
    public virtual DbSet<PayrollBatch> PayrollBatch { get; protected set; } = null!;
    public virtual DbSet<PayrollBatchLine> PayrollBatchLine { get; protected set; } = null!;
    public virtual DbSet<InvoiceNumberCounter> InvoiceNumberCounter { get; protected set; } = null!;
    public virtual DbSet<NotificationMessage> NotificationMessage { get; protected set; } = null!;
    public virtual DbSet<NotificationPreference> NotificationPreference { get; protected set; } = null!;
    public virtual DbSet<UserToken> UserToken { get; protected set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseLazyLoadingProxies(false);
        optionsBuilder.UseSnakeCaseNamingConvention();
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Case- and accent-insensitive by default, so the email uniqueness index means what a user
        // assumes it means.
        modelBuilder.HasCollation(DatabaseConstantValues.CollationName, locale: "en-u-ks-primary", provider: "icu", deterministic: false);
        modelBuilder.UseCollation(DatabaseConstantValues.CollationName);

        modelBuilder.ApplyIgnoreConfigurations([System.Reflection.Assembly.GetExecutingAssembly()]);
        modelBuilder.ApplyConfigurationsFromAssembly(System.Reflection.Assembly.GetExecutingAssembly());

        base.OnModelCreating(modelBuilder);

        // ContextBase applies its own column-type conventions inside OnModelCreating, after which a
        // [Column(TypeName = ...)] on a property is ignored. Money and rate columns (PLAN.md D8) are
        // therefore re-applied here, after the base call - the one deliberate departure from "base last".
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(x => x.GetProperties()))
        {
            var typeName = property.PropertyInfo?.GetCustomAttributes(typeof(ColumnAttribute), true)
                .Cast<ColumnAttribute>()
                .Select(x => x.TypeName)
                .FirstOrDefault(x => !string.IsNullOrEmpty(x));
            if (typeName is not null) property.SetColumnType(typeName);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().UseCollation(DatabaseConstantValues.CollationName);

        // Hours and unit counts keep numeric(18,4); money and rates override it per property with
        // [Column(TypeName = DatabaseConstantValues.MoneyColumnType)] (PLAN.md D8).
        const string NumericSetting = "numeric(18,4)";
        configurationBuilder.Properties<decimal>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<decimal?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float?>().HaveColumnType(NumericSetting);

        base.ConfigureConventions(configurationBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Validate();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Validate();
        // Totals that lists sort on are worked out here, in the same save, so no code path can forget them.
        await DerivedTotals.ApplyAsync(this, cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void Validate()
    {
        if (!ValidateData) return;
        var list = ChangeTracker.Entries()
            .Where(x => x.State is EntityState.Added or EntityState.Modified)
            .Select(x => x.Entity)
            .OfType<IEntity>()
            .ToList();
        Nullref.Common.EFFunctional.EntityDebugValidator.ValidateDates(list);    // no DateTime.MinValue / Unspecified kind
        Nullref.Common.EFFunctional.EntityDebugValidator.ValidateGuids(list);    // no Guid.Empty
    }

    public virtual void DeleteItem<T>(T entity)
        where T : class, IEntity
    {
        if (entity == null) return;
        Set<T>().Remove(entity);
    }
}
