using System.Text;
using AutoLedger;
using Xunit;

public sealed class VehicleImportCsvTests
{
    private const string Header = "stockId,purchaseAmount,purchaseCurrency\r\n";

    [Fact]
    public void KeepsOriginalFieldsAndPhysicalLineNumbers()
    {
        var result = VehicleImportCsv.Parse("\uFEFF" + Header + "\"A,\"\"B\r\nC\",1,USD\npartial,5\n\"ok-1\",12.50,USD\r\nOK-1,99,EUR");
        Assert.Empty(result.FileErrors);
        Assert.Equal(new[] { 2, 4, 5, 6 }, result.Rows.Select(row => row.Line));
        Assert.Equal("A,\"B\r\nC", result.Rows[0].StockId);
        Assert.Equal(new[] { "invalid_stock_id" }, result.Rows[0].Errors);
        Assert.Equal(new[] { "wrong_column_count" }, result.Rows[1].Errors);
        Assert.Equal("12.50", result.Rows[2].PurchaseAmount);
        Assert.Contains("duplicate_in_file", result.Rows[2].Errors);
        Assert.Contains("duplicate_in_file", result.Rows[3].Errors);
        Assert.Contains("unsupported_currency", result.Rows[3].Errors);
    }

    [Theory]
    [InlineData("", "empty_file")]
    [InlineData(Header, "empty_file")]
    [InlineData("stockId,amount,purchaseCurrency\nA,1,USD", "invalid_headers")]
    [InlineData(Header + "A,1,\"USD", "invalid_csv")]
    [InlineData(Header + "\"A\"z,1,USD", "invalid_csv")]
    public void RejectsWholeFileErrors(string csv, string code) =>
        Assert.Equal(new[] { code }, VehicleImportCsv.Parse(csv).FileErrors);

    [Fact]
    public void EnforcesExactUtf8SizeAndRowLimits()
    {
        var csv = Header + string.Join('\n', Enumerable.Range(1, 200).Select(i => $"CAR-{i},1,USD"));
        Assert.True(VehicleImportCsv.Parse(csv).Valid);
        Assert.Equal("too_many_rows", Assert.Single(VehicleImportCsv.Parse(csv + "\nEXTRA,1,USD").FileErrors));
        var padded = csv + new string(' ', VehicleImportCsv.MaxBytes - Encoding.UTF8.GetByteCount(csv));
        Assert.True(VehicleImportCsv.Parse(padded).Valid);
        Assert.Equal("file_too_large", Assert.Single(VehicleImportCsv.Parse(padded + "ա").FileErrors));
        Assert.Contains("invalid_amount", VehicleImportCsv.Parse(Header + "A,1.000000000000000000000000000000001,USD").Rows[0].Errors);
    }
}
