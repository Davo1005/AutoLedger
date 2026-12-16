using AutoLedger;
using Xunit;

public sealed class LedgerRulesTests
{
    [Fact]
    public void RepairUsesCurrencyUnitsPerDollar()
    {
        Assert.Equal(1000m, LedgerRules.ConvertToUsd(400000m, 400m));
    }

    [Fact]
    public void HalfCentRoundsAwayFromZeroPerEntry()
    {
        Assert.Equal(1.01m, LedgerRules.ConvertToUsd(402m, 400m));
    }

    [Fact]
    public void MoneyRejectsExtraPrecisionAndNonpositiveValues()
    {
        foreach (var amount in new[] { 0m, -1m, 1.001m, 1_000_000_000_000m })
        {
            Assert.Equal(400, Assert.Throws<LedgerFailure>(() => LedgerRules.Money(amount)).Status);
        }
    }

    [Fact]
    public void InvalidQuotesCannotBecomeSnapshots()
    {
        foreach (var rate in new[] { -1m, 0m, .00001m, 400.123456789m })
        {
            Assert.Throws<LedgerFailure>(() => LedgerRules.ConvertToUsd(1m, rate));
        }
    }

    [Fact]
    public void StockIdentityNormalizesCaseAndRejectsCsvFormulas()
    {
        Assert.Equal("AL-DEMO-001", LedgerRules.Stock(" al-demo-001 "));
        Assert.Throws<LedgerFailure>(() => LedgerRules.Stock("=1+2"));
    }
}
