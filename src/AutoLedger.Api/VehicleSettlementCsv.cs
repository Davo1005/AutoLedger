using System.Globalization;
using System.Text;

namespace AutoLedger;

internal static class VehicleSettlementCsv
{
    private sealed record Labels(string Locale, string[] Headers, string InStock, string Reserved, string Sold);

    private static readonly string[] MachineHeaders =
        ["stockId", "status", "currency", "landedCost", "salePrice", "grossProfit", "paid", "balanceDue"];

    private static readonly Dictionary<string, Labels> Languages = new(StringComparer.Ordinal)
    {
        ["hy"] = new("hy-AM",
            ["Մեքենայի հաշվառման համար", "Կարգավիճակ", "Արժույթ", "Ինքնարժեք", "Վաճառքի գին", "Համախառն շահույթ", "Ստացված գումար", "Չվճարված մնացորդ"],
            "Առկա է", "Ամրագրված է", "Վաճառված է"),
        ["en"] = new("en-US",
            ["Stock ID", "Status", "Currency", "Landed cost", "Sale price", "Gross profit", "Payments received", "Balance due"],
            "In stock", "Reserved", "Sold"),
        ["ru"] = new("ru-RU",
            ["Складской номер", "Статус", "Валюта", "Себестоимость", "Цена продажи", "Валовая прибыль", "Получено", "Остаток к оплате"],
            "В наличии", "Забронирован", "Продан")
    };

    public static IResult Download(IReadOnlyDictionary<string, object?> card, string? language, HttpResponse response)
    {
        Labels? labels = null;
        if (language is not null && !Languages.TryGetValue(language, out labels))
            throw new LedgerFailure(400, "unsupported_language", "Choose hy, en or ru for a readable CSV.");

        var culture = labels is null ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(labels.Locale);
        string Number(decimal value) => value.ToString(labels is null ? "F2" : "N2", culture);
        var stock = (string)card["stockId"]!;
        var status = (string)card["status"]!;
        var cost = (decimal)card["landedCostUsd"]!;
        var paid = (decimal)card["paidUsd"]!;
        var due = (decimal)card["balanceDueUsd"]!;
        var sold = card["saleCount"] is 1;
        var displayStatus = status switch
        {
            "InStock" => labels?.InStock ?? status,
            "Reserved" => labels?.Reserved ?? status,
            "Sold" => labels?.Sold ?? status,
            _ => status
        };
        string[] row = [stock, displayStatus, "USD", Number(cost), sold ? Number(paid + due) : "",
            sold ? Number(paid + due - cost) : "", Number(paid), Number(due)];
        var csv = CsvRow(labels?.Headers ?? MachineHeaders) + CsvRow(row);
        if (language is null) return Results.File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", stock + ".csv");
        response.Headers.ContentLanguage = language;
        return Results.File(Encoding.UTF8.GetBytes("\uFEFF" + csv), "text/csv; charset=utf-8", $"{stock}.{language}.csv");
    }

    private static string CsvRow(string[] cells) => string.Join(',', cells.Select(cell =>
        cell.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell)) + "\r\n";
}
