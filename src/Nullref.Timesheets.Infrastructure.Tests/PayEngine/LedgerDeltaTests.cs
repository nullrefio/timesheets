namespace Nullref.Timesheets.Infrastructure.Tests.PayEngine;

/// <summary>
/// Examples 15-17: a correction after invoicing (or payroll) becomes a credit or debit, never a change to what was issued.
/// The "settled" side is what the first calculation produced; the "current" side is the corrected calculation.
/// </summary>
public class LedgerDeltaTests : PayTestBase
{
    private static IEnumerable<LedgerEntry> Bill(PayResult result)
        => result.Lines.Select(l => new LedgerEntry(l.RateType, l.BillRate, l.Minutes, l.Units, l.BillAmount));

    private static IEnumerable<LedgerEntry> Pay(PayResult result)
        => result.Lines.Select(l => new LedgerEntry(l.RateType, l.PayRate, l.Minutes, l.Units, l.PayAmount));

    [Fact]
    public void Example15_WednesdayCorrectedTo6h_IsACreditOf120MinutesOnTheRegularLine()
    {
        var original = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(5, 8, 8)));
        var shifts = EveryDay(5, 8, 8);
        shifts[2] = Shift(Day(2), 8, 6);
        var corrected = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, shifts));

        var bill = LedgerDelta.Compute(Bill(corrected), Bill(original));
        var pay = LedgerDelta.Compute(Pay(corrected), Pay(original));

        var billLine = Assert.Single(bill);
        Assert.Equal((RateTypeConstants.Regular, 65m, -120, -130m), (billLine.RateType, billLine.Rate, billLine.Minutes, billLine.Amount));
        var payLine = Assert.Single(pay);
        Assert.Equal((RateTypeConstants.Regular, 50m, -120, -100m), (payLine.RateType, payLine.Rate, payLine.Minutes, payLine.Amount));
    }

    [Fact]
    public void Example16_CorrectionAcrossTheOvertimeThreshold_OnlyTheOvertimeLineChanges()
    {
        var original = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, EveryDay(5, 8, 9)));
        var shifts = EveryDay(5, 8, 9);
        shifts[2] = Shift(Day(2), 8, 7);
        var corrected = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, shifts));

        var bill = LedgerDelta.Compute(Bill(corrected), Bill(original));
        var pay = LedgerDelta.Compute(Pay(corrected), Pay(original));

        var billLine = Assert.Single(bill);
        Assert.Equal((RateTypeConstants.Overtime, 97.5m, -120, -195m), (billLine.RateType, billLine.Rate, billLine.Minutes, billLine.Amount));
        var payLine = Assert.Single(pay);
        Assert.Equal((RateTypeConstants.Overtime, 75m, -120, -150m), (payLine.RateType, payLine.Rate, payLine.Minutes, payLine.Amount));
    }

    [Fact]
    public void Example17_MissedTimeAddedAfterInvoicing_IsADebit()
    {
        var original = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(5, 8, 8)));
        var shifts = EveryDay(5, 8, 8);
        shifts.Add(Shift(Day(5), 8, 2));
        var corrected = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, shifts));

        var bill = Assert.Single(LedgerDelta.Compute(Bill(corrected), Bill(original)));
        var pay = Assert.Single(LedgerDelta.Compute(Pay(corrected), Pay(original)));

        Assert.Equal((120, 130m), (bill.Minutes, bill.Amount));
        Assert.Equal((120, 100m), (pay.Minutes, pay.Amount));
    }

    [Fact]
    public void NothingChanged_NoLines()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, EveryDay(5, 8, 9)));

        Assert.Empty(LedgerDelta.Compute(Bill(result), Bill(result)));
    }

    [Fact]
    public void CreditIsTheDifferenceOfRoundedAmounts_SoItCancelsExactlyWhatWasIssued()
    {
        // 75 minutes at 10.10 rounds to 12.63; the credit that reverses it is -12.63, not a re-rounded -12.625.
        var settled = new[] { new LedgerEntry(RateTypeConstants.Regular, 10.10m, 75, 0m, 12.63m) };

        var delta = Assert.Single(LedgerDelta.Compute([], settled));

        Assert.Equal(-12.63m, delta.Amount);
        Assert.Equal(-75, delta.Minutes);
    }

    [Fact]
    public void ARateChange_IsACreditOnTheOldRateAndADebitOnTheNew()
    {
        var settled = new[] { new LedgerEntry(RateTypeConstants.Regular, 50m, 480, 0m, 400m) };
        var current = new[] { new LedgerEntry(RateTypeConstants.Regular, 55m, 480, 0m, 440m) };

        var delta = LedgerDelta.Compute(current, settled);

        Assert.Equal(2, delta.Count);
        Assert.Contains(delta, x => x.Rate == 50m && x.Amount == -400m && x.Minutes == -480);
        Assert.Contains(delta, x => x.Rate == 55m && x.Amount == 440m && x.Minutes == 480);
    }
}
