using System.Globalization;
using System.Text;

namespace AutoLedger;

internal sealed record VehicleImportInput(string? Csv);

internal sealed record VehicleImportRow(int Line, string StockId, string PurchaseAmount, string PurchaseCurrency)
{
    public List<string> Errors { get; } = [];
    internal string? NormalizedStock { get; private set; }
    internal decimal Amount { get; private set; }

    internal void Validate()
    {
        if (LedgerRules.TryStock(StockId, out var stock)) NormalizedStock = stock;
        else Errors.Add("invalid_stock_id");

        var text = PurchaseAmount.AsSpan().Trim();
        var point = text.IndexOf('.');
        // Decimal.TryParse can round long fractions. Validate precision before conversion.
        bool exactCents = point < 0 || text.Length - point <= 3 || text[(point + 3)..].IndexOfAnyExcept('0') < 0;
        if (exactCents && decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) &&
            LedgerRules.IsValidMoney(amount)) Amount = amount;
        else Errors.Add("invalid_amount");

        if (!string.Equals(PurchaseCurrency.Trim(), "USD", StringComparison.OrdinalIgnoreCase))
            Errors.Add("unsupported_currency");
    }
}

internal sealed record VehicleImportResult(List<VehicleImportRow> Rows, string[] FileErrors, int SavedCount = 0)
{
    internal bool Valid => FileErrors.Length == 0 && Rows.All(row => row.Errors.Count == 0);
    internal static VehicleImportResult FileError(string code) => new([], [code]);
}

internal static class VehicleImportCsv
{
    internal const int MaxBytes = 128 * 1024;
    internal const int MaxRows = 200;
    // A JSON encoder may use six ASCII bytes (\uXXXX) for a single CSV character.
    internal const int MaxJsonBytes = MaxBytes * 6 + 4096;
    private static readonly string[] Headers = ["stockId", "purchaseAmount", "purchaseCurrency"];

    internal static VehicleImportResult Parse(string? csv)
    {
        if (csv is null) return VehicleImportResult.FileError("empty_file");
        if (Encoding.UTF8.GetByteCount(csv) > MaxBytes) return VehicleImportResult.FileError("file_too_large");
        var reader = new Reader(csv);
        if (reader.AtEnd) return VehicleImportResult.FileError("empty_file");
        if (!reader.TryReadRecord(out var headers)) return VehicleImportResult.FileError("invalid_csv");
        if (!headers.SequenceEqual(Headers)) return VehicleImportResult.FileError("invalid_headers");

        List<VehicleImportRow> rows = [];
        while (!reader.AtEnd)
        {
            if (rows.Count == MaxRows) return VehicleImportResult.FileError("too_many_rows");
            var line = reader.Line;
            if (!reader.TryReadRecord(out var fields)) return VehicleImportResult.FileError("invalid_csv");
            var row = new VehicleImportRow(line, fields[0], fields.ElementAtOrDefault(1) ?? "", fields.ElementAtOrDefault(2) ?? "");
            if (fields.Count == Headers.Length) row.Validate();
            else row.Errors.Add("wrong_column_count");
            rows.Add(row);
        }
        if (rows.Count == 0) return VehicleImportResult.FileError("empty_file");
        foreach (var group in rows.Where(row => row.NormalizedStock is not null).GroupBy(row => row.NormalizedStock))
        {
            if (group.Count() > 1)
                foreach (var row in group) row.Errors.Add("duplicate_in_file");
        }
        return new(rows, []);
    }

    private sealed class Reader(string text)
    {
        private int position = text.StartsWith('\uFEFF') ? 1 : 0;
        internal int Line { get; private set; } = 1;
        internal bool AtEnd => position == text.Length;

        internal bool TryReadRecord(out List<string> fields)
        {
            fields = [];
            do
            {
                if (!TryReadField(out var value)) return false;
                fields.Add(value);
                if (AtEnd) return true;
                if (text[position] == ',') { position++; continue; }
                if (text[position] is not ('\r' or '\n')) return false;
                ConsumeNewline();
                return true;
            } while (true);
        }

        private bool TryReadField(out string value)
        {
            value = "";
            if (AtEnd || text[position] != '"')
            {
                var start = position;
                while (!AtEnd && text[position] is not (',' or '\r' or '\n' or '"')) position++;
                value = text[start..position];
                return AtEnd || text[position] != '"';
            }

            position++;
            var field = new StringBuilder();
            while (!AtEnd)
            {
                if (text[position] is '\r' or '\n')
                {
                    var start = position;
                    ConsumeNewline();
                    field.Append(text, start, position - start);
                }
                else if (text[position++] != '"') field.Append(text[position - 1]);
                else if (!AtEnd && text[position] == '"') { position++; field.Append('"'); }
                else { value = field.ToString(); return true; }
            }
            return false;
        }

        private void ConsumeNewline()
        {
            if (text[position++] == '\r' && !AtEnd && text[position] == '\n') position++;
            Line++;
        }
    }
}
