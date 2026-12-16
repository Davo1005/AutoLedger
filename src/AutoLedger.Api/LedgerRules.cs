namespace AutoLedger;

public sealed class LedgerFailure(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;

    public LedgerFailure(int status, string message) : this(status, LedgerProblem.CodeForStatus(status), message) { }
}

public static class LedgerRules
{
    public static decimal Money(decimal amount)
    {
        if (!IsValidMoney(amount))
        {
            throw new LedgerFailure(400, "invalid_amount", "Enter a positive amount of at most 999999999999.99 with up to two decimal places.");
        }
        return amount;
    }

    internal static bool IsValidMoney(decimal amount) =>
        amount > 0 && amount <= 999_999_999_999.99m && decimal.Round(amount, 2) == amount;

    public static decimal Rate(decimal unitsPerUsd)
    {
        if (unitsPerUsd < 0.0001m || unitsPerUsd > 1_000_000m || decimal.Round(unitsPerUsd, 8) != unitsPerUsd)
        {
            throw new LedgerFailure(400, "invalid_exchange_rate", "Enter currency units per USD between 0.0001 and 1000000 with up to eight decimal places.");
        }
        return unitsPerUsd;
    }

    public static decimal ConvertToUsd(decimal amount, decimal unitsPerUsd) =>
        decimal.Round(Money(amount) / Rate(unitsPerUsd), 2, MidpointRounding.AwayFromZero);

    public static string Stock(string? id)
    {
        if (!TryStock(id, out var stock))
        {
            throw new LedgerFailure(400, "invalid_stock_id", "Use up to 40 letters, digits or hyphens for the stock ID, starting with a letter or digit.");
        }
        return stock;
    }

    internal static bool TryStock(string? id, out string stock)
    {
        stock = id?.Trim().ToUpperInvariant() ?? "";
        return stock.Length is >= 1 and <= 40 && char.IsAsciiLetterOrDigit(stock[0]) &&
            stock.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
    }
}
