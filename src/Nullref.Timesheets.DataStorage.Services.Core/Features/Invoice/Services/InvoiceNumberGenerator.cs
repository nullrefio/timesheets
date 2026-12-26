namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

/// <summary>
/// Hands out invoice numbers: gap-free within a year, assigned only when an invoice is issued (PLAN.md D9).
/// </summary>
/// <remarks>
/// A PostgreSQL sequence cannot give a gap-free series (a rolled-back transaction still burns a value), so the
/// number comes from a counter row that is incremented by a single <c>UPDATE ... RETURNING</c>. The row is
/// locked until the caller's transaction ends, and a rollback undoes the increment, so a number is consumed
/// only by an invoice that was actually issued. Internal: not an API operation.
/// </remarks>
public interface IInvoiceNumberGenerator
{
    /// <summary>Makes sure the year's counter row exists. Call before the issuing transaction starts.</summary>
    Task EnsureYear(int year);

    /// <summary>The next number of the year. Call inside the issuing transaction.</summary>
    Task<int> Next(int year);

    string Format(int year, int number);
}

[ScopedLifetime]
public class InvoiceNumberGenerator : ServiceBase, IInvoiceNumberGenerator
{
    public InvoiceNumberGenerator(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task EnsureYear(int year)
    {
        if (await _context.InvoiceNumberCounter.AnyAsync(x => x.Year == year))
            return;

        _context.InvoiceNumberCounter.Add(new DbEntity.InvoiceNumberCounter { Year = year, LastNumber = 0 });
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Another request created the row first (unique index on year); that is all we wanted.
            foreach (var entry in _context.ChangeTracker.Entries<DbEntity.InvoiceNumberCounter>().Where(x => x.State == EntityState.Added).ToList())
                entry.State = EntityState.Detached;
        }
    }

    public async Task<int> Next(int year)
    {
        if (!_context.Database.IsRelational())
        {
            // Non-relational test providers have no UPDATE ... RETURNING; they are single-threaded, so read and write.
            var row = await _context.InvoiceNumberCounter.FirstAsync(x => x.Year == year);
            row.LastNumber++;
            await _context.SaveChangesAsync();
            return row.LastNumber;
        }

        var next = await _context.Database
            .SqlQuery<int>($"UPDATE invoice_number_counter SET last_number = last_number + 1 WHERE year = {year} RETURNING last_number AS \"Value\"")
            .ToListAsync();

        if (next.Count != 1)
            throw new InvalidOperationException($"The invoice counter for {year} does not exist.");

        return next[0];
    }

    public string Format(int year, int number)
        => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"INV-{year}-{number:D5}");
}
