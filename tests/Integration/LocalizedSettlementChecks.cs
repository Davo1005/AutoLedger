using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;
using Xunit;

internal static class LocalizedSettlementChecks
{
    public static async Task VerifyAsync(string vehicle, HttpClient owner, HttpClient accountant, HttpClient sales, HttpClient other)
    {
        var path = vehicle + "/export.csv";
        const string machine = "stockId,status,currency,landedCost,salePrice,grossProfit,paid,balanceDue\r\n" +
            "AL-DEMO-001,Sold,USD,15500.00,18000.00,2500.00,6000.00,12000.00\r\n";
        Assert.Equal(Encoding.UTF8.GetBytes(machine), await owner.GetByteArrayAsync(path));
        foreach (var (language, locale, costHeader, sold) in new[]
        {
            ("hy", "hy-AM", "Ինքնարժեք", "Վաճառված է"),
            ("en", "en-US", "Landed cost", "Sold"),
            ("ru", "ru-RU", "Себестоимость", "Продан")
        })
        {
            var localized = $"{path}?language={language}";
            using var response = await owner.GetAsync(localized);
            response.EnsureSuccessStatusCode();
            Assert.Equal(language, Assert.Single(response.Content.Headers.ContentLanguage));
            var bytes = await response.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
            Assert.Equal(bytes, await accountant.GetByteArrayAsync(localized));
            using var file = new MemoryStream(bytes);
            using var csv = new TextFieldParser(file, Encoding.UTF8, true) { TrimWhiteSpace = false };
            csv.SetDelimiters(",");
            var headers = csv.ReadFields()!;
            var row = csv.ReadFields()!;
            Assert.Equal(8, headers.Length);
            Assert.Equal(costHeader, headers[3]);
            Assert.Equal(8, row.Length);
            Assert.Equal("AL-DEMO-001", row[0]);
            Assert.Equal(sold, row[1]);
            Assert.Equal("USD", row[2]);
            var amounts = row.Skip(3).Select(value => decimal.Parse(value, CultureInfo.GetCultureInfo(locale))).ToArray();
            Assert.Equal(new decimal[] { 15500, 18000, 2500, 6000, 12000 }, amounts);
            Assert.True(csv.EndOfData);
            await CheckProblemAsync(sales, localized, HttpStatusCode.Forbidden, "forbidden");
            await CheckProblemAsync(other, localized, HttpStatusCode.NotFound, "vehicle_not_found");
        }
        await CheckProblemAsync(owner, path + "?language=fr", HttpStatusCode.BadRequest, "unsupported_language");
    }

    private static async Task CheckProblemAsync(HttpClient client, string path, HttpStatusCode expected, string code)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }
}
