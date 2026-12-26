namespace Nullref.Timesheets.Infrastructure.Tests;

public class MoneyRoundingTests
{
    [Theory]
    [InlineData(12.625, 12.63)]
    [InlineData(-12.625, -12.63)]
    [InlineData(12.624, 12.62)]
    [InlineData(0.005, 0.01)]
    public void Round_IsHalfAwayFromZero(double input, double expected)
        => Assert.Equal((decimal)expected, MoneyRounding.Round((decimal)input));

    [Fact]
    public void ForMinutes_RoundsTheLineOnce()
        => Assert.Equal(12.63m, MoneyRounding.ForMinutes(75, 10.10m));
}

public class FacilityCalendarTests
{
    [Theory]
    [InlineData("2026-10-07", DayOfWeekConstants.Monday, "2026-10-05")]
    [InlineData("2026-10-11", DayOfWeekConstants.Monday, "2026-10-05")]
    [InlineData("2026-10-05", DayOfWeekConstants.Monday, "2026-10-05")]
    [InlineData("2026-10-07", DayOfWeekConstants.Sunday, "2026-10-04")]
    [InlineData("2026-10-10", DayOfWeekConstants.Saturday, "2026-10-10")]
    public void WeekStartOf_FindsTheFacilitysWeek(string date, DayOfWeekConstants weekStartDay, string expected)
        => Assert.Equal(LocalDate.FromDateTime(DateTime.Parse(expected)), FacilityCalendar.WeekStartOf(LocalDate.FromDateTime(DateTime.Parse(date)), weekStartDay));

    [Fact]
    public void WeekEndOf_IsSixDaysLater()
        => Assert.Equal(new LocalDate(2026, 10, 11), FacilityCalendar.WeekEndOf(new LocalDate(2026, 10, 5)));

    [Fact]
    public void ToInstant_ResolvesASkippedLocalTimeForward_AndAnAmbiguousOneToTheEarlierInstant()
    {
        var chicago = DateTimeZoneProviders.Tzdb["America/Chicago"];

        // 2026-03-08 02:30 does not exist in Chicago (clocks jump from 02:00 to 03:00).
        var skipped = FacilityCalendar.ToInstant(new LocalDateTime(2026, 3, 8, 2, 30), chicago);
        Assert.Equal(new LocalDateTime(2026, 3, 8, 3, 30), FacilityCalendar.ToLocal(skipped, chicago));

        // 2026-11-01 01:30 happens twice; the earlier one is still daylight time (UTC-5).
        var ambiguous = FacilityCalendar.ToInstant(new LocalDateTime(2026, 11, 1, 1, 30), chicago);
        Assert.Equal(Instant.FromUtc(2026, 11, 1, 6, 30), ambiguous);
    }

    [Fact]
    public void PaidMinutes_SubtractsTheUnpaidBreak()
    {
        var start = Instant.FromUtc(2026, 10, 5, 13, 0);
        Assert.Equal(450, FacilityCalendar.PaidMinutes(start, start.Plus(Duration.FromHours(8)), 30));
    }
}

public class CsvFormatTests
{
    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+cmd", "'+cmd")]
    [InlineData("-2", "'-2")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tx", "'\tx")]
    [InlineData("Plain", "Plain")]
    [InlineData("", "")]
    public void SanitizeText_NeutralisesFormulaStarts(string input, string expected)
        => Assert.Equal(expected, CsvFormat.SanitizeText(input));

    [Fact]
    public void Text_QuotesCommasQuotesAndLineBreaks()
    {
        Assert.Equal("\"a,b\"", CsvFormat.Text("a,b"));
        Assert.Equal("\"say \"\"hi\"\"\"", CsvFormat.Text("say \"hi\""));
        Assert.Equal("\"a\nb\"", CsvFormat.Text("a\nb"));
    }

    [Fact]
    public void Text_SanitizesBeforeQuoting()
        => Assert.Equal("\"'=A1,B1\"", CsvFormat.Text("=A1,B1"));

    [Fact]
    public void Numbers_AreInvariantAndKeepTheirSign()
    {
        Assert.Equal("-130.00", CsvFormat.Number(-130m));
        Assert.Equal("0.5000", CsvFormat.Number(0.5m, 4));
        Assert.Equal("-120", CsvFormat.Number(-120));
    }

    [Fact]
    public void ToBytes_StartsWithAUtf8ByteOrderMark()
    {
        var bytes = CsvFormat.ToBytes("é");
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
    }

    [Fact]
    public void Row_IsCrlfTerminated()
        => Assert.Equal("a,b\r\n", CsvFormat.Row("a", "b"));
}

public class SecurityPrimitivesTests
{
    [Fact]
    public void PasswordHasher_VerifiesTheRightPasswordOnly()
    {
        var hash = PasswordHasher.Hash("Correct-horse-1");

        Assert.True(PasswordHasher.Verify("Correct-horse-1", hash));
        Assert.False(PasswordHasher.Verify("Correct-horse-2", hash));
        Assert.NotEqual(hash, PasswordHasher.Hash("Correct-horse-1")); // salted
    }

    [Theory]
    [InlineData("short1A", false)]
    [InlineData("nodigitshere", false)]
    [InlineData("alllowercase1234", true)]
    [InlineData("Correct-horse-1", true)]
    public void PasswordPolicy_Validates(string password, bool valid)
        => Assert.Equal(valid, PasswordPolicy.IsValid(password));

    [Fact]
    public void SecureToken_IsLongUrlSafeAndUnique_AndOnlyTheHashIsComparable()
    {
        var a = SecureToken.Generate();
        var b = SecureToken.Generate();

        Assert.NotEqual(a, b);
        Assert.True(a.Length >= 43);
        Assert.Matches("^[A-Za-z0-9_-]+$", a);
        Assert.True(SecureToken.HashEquals(SecureToken.Hash(a), SecureToken.Hash(a)));
        Assert.False(SecureToken.HashEquals(SecureToken.Hash(a), SecureToken.Hash(b)));
        Assert.False(SecureToken.HashEquals(null, SecureToken.Hash(a)));
    }
}

public class RolePermissionsTests
{
    [Fact]
    public void Clinicians_SeePayRates_NotBillRates_AndApproversTheReverse()
    {
        Assert.True(RolePermissions.Has(UserRoleConstants.Clinician, PermissionConstants.PayRateView));
        Assert.False(RolePermissions.Has(UserRoleConstants.Clinician, PermissionConstants.BillRateView));
        Assert.True(RolePermissions.Has(UserRoleConstants.Approver, PermissionConstants.BillRateView));
        Assert.False(RolePermissions.Has(UserRoleConstants.Approver, PermissionConstants.PayRateView));
    }

    [Fact]
    public void Admin_HoldsEveryPermission()
    {
        var all = Enum.GetValues<PermissionConstants>().Where(x => x != PermissionConstants.Unknown).ToList();

        Assert.NotEmpty(all);
        Assert.All(all, p => Assert.True(RolePermissions.Has(UserRoleConstants.Admin, p), p.ToString()));
    }

    [Fact]
    public void OnlyPayrollAndAdmin_CanExportPayroll_AndOnlyBillingAndAdmin_CanIssueInvoices()
    {
        var payroll = Enum.GetValues<UserRoleConstants>().Where(r => RolePermissions.Has(r, PermissionConstants.PayrollManage)).ToList();
        var invoice = Enum.GetValues<UserRoleConstants>().Where(r => RolePermissions.Has(r, PermissionConstants.InvoiceManage)).ToList();

        Assert.Equal(new[] { UserRoleConstants.Admin, UserRoleConstants.Payroll }.OrderBy(x => x), payroll.OrderBy(x => x));
        Assert.Equal(new[] { UserRoleConstants.Admin, UserRoleConstants.Billing }.OrderBy(x => x), invoice.OrderBy(x => x));
    }
}
