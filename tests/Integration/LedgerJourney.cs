using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AutoLedger;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

public sealed class LedgerJourney(ITestOutputHelper output)
{
    private const string Vehicle = "/api/v1/vehicles/AL-DEMO-001";

    [Fact]
    public async Task PostgresPersistsFrozenCostsAndAllowsOneSale()
    {
        var configured = Environment.GetEnvironmentVariable("ConnectionStrings__AutoLedger");
        Assert.False(string.IsNullOrWhiteSpace(configured), "Load the isolated AutoLedger PostgreSQL connection before running integration tests.");
        var schema = "al_test_" + Guid.NewGuid().ToString("N");
        var connection = new NpgsqlConnectionStringBuilder(configured) { SearchPath = schema, Pooling = false };
        await using var control = new NpgsqlConnection(configured);
        await control.OpenAsync();
        // Only this test owns the randomly generated schema, including during cleanup.
        await new NpgsqlCommand($"CREATE SCHEMA {schema}", control).ExecuteNonQueryAsync();
        var previewControl = Directory.CreateTempSubdirectory("autoledger-test-");
        try
        {
            var passwords = new Dictionary<string, string>
            {
                ["owner"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
                ["sales"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
                ["accountant"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
                ["other-owner"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(24))
            };
            output.WriteLine($"PostgreSQL {control.PostgreSqlVersion}");
            await using (var app = await StartAsync(connection.ConnectionString, passwords, previewControl.FullName))
            {
                using var owner = await LoginAsync(app, "owner", passwords["owner"]);
                Assert.Equal("ready", (await Read(owner, "/ready")).GetProperty("status").GetString());
                output.WriteLine($"GET {owner.BaseAddress}ready returned 200 with database access.");
                await CheckLocalPageStreamsAsync(owner.BaseAddress!);
                var inventory = await Read(owner, "/api/v1/vehicles");
                Assert.Equal(25, inventory.GetProperty("total").GetInt32());
                var page = await Read(owner, "/api/v1/vehicles?limit=1&offset=24");
                Assert.Equal("AL-STOCK-025", Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("stockId").GetString());
                Assert.Equal(15, (await Read(owner, "/api/v1/leads")).GetProperty("total").GetInt32());
                using var untrusted = new HttpClient { BaseAddress = owner.BaseAddress };
                Assert.Equal(HttpStatusCode.Unauthorized, (await untrusted.GetAsync(Vehicle)).StatusCode);
                await Post(owner, "/api/v1/vehicles", new { stockId = "AL-DEMO-001", purchaseAmount = 12000, purchaseCurrency = "USD" });
                await Post(owner, "/api/v1/exchange-rates", Quote(400, "2026-12-01"));
                var shipping = new { category = "Shipping", currency = "USD", amount = 2500, rateDate = "2026-12-01", requestId = Guid.NewGuid() };
                await Post(owner, Vehicle + "/costs", shipping);
                await Post(owner, Vehicle + "/costs", shipping);
                await Post(owner, Vehicle + "/costs", new { category = "Repair", currency = "AMD", amount = 400000, rateDate = "2026-12-01" });
                await Post(owner, "/api/v1/exchange-rates", Quote(410, "2026-12-02"));
                await RequestPreviewStopAfterReleaseAsync(app, owner, previewControl.FullName);
                await app.StopAsync();
            }
            await using (var reopened = await StartAsync(connection.ConnectionString, passwords))
            {
                using var owner = await LoginAsync(reopened, "owner", passwords["owner"]);
                var card = await Read(owner, Vehicle);
                var entries = card.GetProperty("costs").EnumerateArray().ToArray();
                Assert.Equal(2, entries.Length);
                var repair = entries.Single(c => c.GetProperty("currency").GetString() == "AMD");
                Assert.Equal(400000m, Money(repair, "amount"));
                Assert.Equal(400m, Money(repair, "unitsPerUsd"));
                Assert.Equal(1000m, Money(repair, "amountUsd"));
                Assert.Equal("2026-12-01", repair.GetProperty("rateDate").GetString());
                Assert.Equal("DEMO-FX", repair.GetProperty("rateSource").GetString());
                Assert.Equal(15500m, Money(card, "landedCostUsd"));
                var rates = await Read(owner, "/api/v1/exchange-rates");
                Assert.Equal(410m, Money(rates[0], "unitsPerUsd"));
                output.WriteLine("After host restart and the 410 quote: 400000 AMD / 400 DEMO-FX (2026-12-01) = 1000 USD; landed cost 15500 USD.");
                await ExpectSingleWinner(owner, Vehicle + "/reservations", new { });
                var released = await Post(owner, Vehicle + "/reservations/release", new { });
                Assert.Equal("InStock", released.GetProperty("status").GetString());
                Assert.Equal(JsonValueKind.Null, released.GetProperty("reservationExpiresUtc").ValueKind);
                await Post(owner, Vehicle + "/reservations", new { });
                await ExpectSingleWinner(owner, Vehicle + "/sales", new { amountUsd = 18000 });
                var payment = new { amountUsd = 6000, requestId = Guid.NewGuid() };
                await Post(owner, Vehicle + "/payments", payment);
                await Post(owner, Vehicle + "/payments", payment);
                var sold = await Read(owner, Vehicle);
                Assert.Equal(1, sold.GetProperty("saleCount").GetInt32());
                Assert.Equal("Sold", sold.GetProperty("status").GetString());
                Assert.Equal(18000m, Money(sold.GetProperty("sale"), "amountUsd"));
                Assert.Equal(2500m, Money(sold.GetProperty("sale"), "grossProfitUsd"));
                Assert.Equal(6000m, Money(sold, "paidUsd"));
                Assert.Equal(12000m, Money(sold, "balanceDueUsd"));
                Assert.Contains("AL-DEMO-001,Sold,USD,15500.00,18000.00,2500.00,6000.00,12000.00", await owner.GetStringAsync(Vehicle + "/export.csv"));
                output.WriteLine("Two reservation requests and two sale requests: one winner each. Sale 18000, profit 2500, receipts 6000, balance 12000; CSV reconciles.");
                using var sales = await LoginAsync(reopened, "sales", passwords["sales"]);
                var restricted = await Read(sales, Vehicle);
                Assert.False(restricted.TryGetProperty("costs", out _));
                Assert.False(restricted.TryGetProperty("landedCostUsd", out _));
                Assert.False(restricted.GetProperty("sale").TryGetProperty("grossProfitUsd", out _));
                Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Vehicle + "/export.csv")).StatusCode);
                using var accountant = await LoginAsync(reopened, "accountant", passwords["accountant"]);
                Assert.Equal(15500m, Money(await Read(accountant, Vehicle), "landedCostUsd"));
                Assert.Equal(HttpStatusCode.Forbidden, (await accountant.PostAsJsonAsync(Vehicle + "/sales", new { amountUsd = 1 })).StatusCode);
                owner.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
                Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/v1/exchange-rates", Quote(420,"2026-12-03"))).StatusCode);
                await using var scope = reopened.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<LedgerDb>();
                using var other = await LoginAsync(reopened, "other-owner", passwords["other-owner"]);
                await LocalizedSettlementChecks.VerifyAsync(Vehicle, owner, accountant, sales, other);
                output.WriteLine("Default CSV bytes and all three localized exports reconcile; owner/accountant, sales restrictions and tenant isolation verified.");
                Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Vehicle)).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Vehicle + "/export.csv")).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(Vehicle + "/sales", new {amountUsd = 19000})).StatusCode);
                var otherInventory = await Read(other, "/api/v1/vehicles?limit=100");
                Assert.Equal(1, otherInventory.GetProperty("total").GetInt32());
                Assert.Equal("AL-OTHER-001", otherInventory.GetProperty("items")[0].GetProperty("stockId").GetString());
                Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/v1/vehicles/AL-OTHER-001/export.csv")).StatusCode);
                Assert.Equal(1, await db.Set<Sale>().CountAsync());
                Assert.Equal(1, await db.Receipts.CountAsync());
                Assert.True((await db.Set<Reservation>().SingleAsync()).ExpiresUtc <= DateTimeOffset.UtcNow);
                Assert.Equal(1, await db.Set<LedgerEvent>().CountAsync(e => e.Operation == "reservation-closed-on-sale"));
                using var importOwner = await LoginAsync(reopened, "owner", passwords["owner"]);
                await VehicleImportChecks.RunAsync(importOwner, other, sales, accountant);
                output.WriteLine("Import preview and atomic commit passed mixed rows, escaped 128 KiB JSON content, races, roles, CSRF and tenant reuse.");
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Leads\" RENAME TO \"TestUnavailableLeads\"");
                using var failure = await owner.GetAsync("/api/v1/leads");
                Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
                Assert.Equal("application/problem+json", failure.Content.Headers.ContentType?.MediaType);
                var problem = await failure.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("The operation could not be completed.", problem.GetProperty("detail").GetString());
                Assert.DoesNotContain(schema, problem.GetRawText());
                output.WriteLine("25 seeded vehicles, 15 leads. Sales cost privacy, read-only accountant, CSRF and second-tenant isolation passed.");
                await reopened.StopAsync();
            }
        }
        finally
        {
            await new NpgsqlCommand($"DROP SCHEMA {schema} CASCADE", control).ExecuteNonQueryAsync();
            previewControl.Delete();
        }
    }

    private async Task CheckLocalPageStreamsAsync(Uri origin)
    {
        const string statusPath = "/api/local-lifecycle";
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = origin };
        Assert.False((await Read(client, statusPath)).GetProperty("seenPage").GetBoolean());
        var first = statusPath + "/pages/" + Guid.NewGuid();
        var second = statusPath + "/pages/" + Guid.NewGuid();
        client.DefaultRequestHeaders.Add("Origin", origin.GetLeftPart(UriPartial.Authority));
        using var original = await client.GetAsync(first + "/events", HttpCompletionOption.ResponseHeadersRead);
        using var reconnected = await client.GetAsync(first + "/events", HttpCompletionOption.ResponseHeadersRead);
        using var otherTab = await client.GetAsync(second + "/events", HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal("text/event-stream", reconnected.Content.Headers.ContentType?.MediaType);
        Assert.Equal(2, (await Read(client, statusPath)).GetProperty("activePages").GetInt32());
        using var crossSite = new HttpRequestMessage(HttpMethod.Post, first + "/close");
        crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");
        using var rejected = await client.SendAsync(crossSite);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        Assert.Equal(2, (await Read(client, statusPath)).GetProperty("activePages").GetInt32());
        using var closeFirst = await client.PostAsync(first + "/close", null);
        Assert.Equal(HttpStatusCode.NoContent, closeFirst.StatusCode);
        Assert.Equal(1, (await Read(client, statusPath)).GetProperty("activePages").GetInt32());
        using var closeSecond = await client.PostAsync(second + "/close", null);
        Assert.Equal(HttpStatusCode.NoContent, closeSecond.StatusCode);
        var closed = await Read(client, statusPath);
        Assert.Equal(3, closed.EnumerateObject().Count());
        Assert.Equal(0, closed.GetProperty("activePages").GetInt32());
        Assert.True(closed.GetProperty("seenPage").GetBoolean());
        Assert.NotEqual(default, closed.GetProperty("lastPageClosedUtc").GetDateTimeOffset());
        output.WriteLine("Two local HTTP page leases, one EventSource reconnect, cross-site close rejected; counts 0, 2, 1, 0 with a last-close timestamp.");
    }

    private async Task RequestPreviewStopAfterReleaseAsync(WebApplication app, HttpClient client, string directory)
    {
        string holdFile = Path.Combine(directory, $"hold-{Environment.ProcessId}");
        string stopFile = Path.Combine(directory, $"stop-{Environment.ProcessId}");
        try
        {
            await File.WriteAllTextAsync(holdFile, "Isolated QA session");
            await Task.Delay(TimeSpan.FromSeconds(6));
            Assert.False(app.Lifetime.ApplicationStopping.IsCancellationRequested);
            Assert.Equal("ready", (await Read(client, "/ready")).GetProperty("status").GetString());
            File.Delete(holdFile);
            var stopping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = app.Lifetime.ApplicationStopping.Register(() => stopping.TrySetResult());
            await File.WriteAllTextAsync(stopFile, "Isolated QA released");
            await stopping.Task.WaitAsync(TimeSpan.FromSeconds(20));
            output.WriteLine("Managed test API stayed ready with an idle hold and accepted its explicit per-process stop after release.");
        }
        finally
        {
            File.Delete(holdFile);
            File.Delete(stopFile);
        }
    }

    private static object Quote(decimal rate, string date) => new { currency = "AMD", unitsPerUsd = rate, rateDate = date, source = "DEMO-FX" };
    private static decimal Money(JsonElement objectValue, string property) => objectValue.GetProperty(property).GetDecimal();

    private static async Task<WebApplication> StartAsync(string connection, Dictionary<string,string> passwords, string? previewDirectory = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development", ApplicationName = typeof(LedgerDb).Assembly.FullName });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["ConnectionStrings:AutoLedger"] = connection, ["AutoLedger:DemoPassword"] = passwords["owner"],
            ["AutoLedger:SalesPassword"] = passwords["sales"], ["AutoLedger:AccountantPassword"] = passwords["accountant"],
            ["AutoLedger:OtherOwnerPassword"] = passwords["other-owner"],
            ["AutoLedger:LocalIdleStop"] = previewDirectory is null ? "false" : "true",
            ["AutoLedger:PreviewControlDirectory"] = previewDirectory,
            ["AutoLedger:TemporaryFixture"] = previewDirectory is null ? "false" : "true"
        });
        var app = await LedgerHost.CreateAsync(builder);
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpClient> LoginAsync(WebApplication app, string name, string password)
    {
        var cookies = new CookieContainer();
        var client = new HttpClient(new HttpClientHandler { UseProxy = false, CookieContainer = cookies })
            { BaseAddress = new Uri(app.Urls.Single()) };
        var session = await Read(client, "/api/v1/session");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", session.GetProperty("csrfToken").GetString());
        var authenticated = await Post(client, "/api/v1/login", new { userName = name, password });
        var cookieNames = cookies.GetCookies(client.BaseAddress!).Cast<Cookie>().Select(cookie => cookie.Name).ToArray();
        var fixture = app.Configuration.GetValue<bool>("AutoLedger:TemporaryFixture");
        Assert.Contains(fixture ? "AutoLedger.Test.Session" : "AutoLedger.Session", cookieNames);
        Assert.Contains(fixture ? "AutoLedger.Test.Csrf" : "AutoLedger.Csrf", cookieNames);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", authenticated.GetProperty("csrfToken").GetString());
        return client;
    }

    private static async Task<JsonElement> Read(HttpClient client, string relativeUrl) =>
        await client.GetFromJsonAsync<JsonElement>(relativeUrl);

    private static async Task<JsonElement> Post(HttpClient client, string relativeUrl, object body)
    {
        using var response = await client.PostAsJsonAsync(relativeUrl, body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task ExpectSingleWinner(HttpClient client, string endpoint, object body)
    {
        var results = await Task.WhenAll(client.PostAsJsonAsync(endpoint, body), client.PostAsJsonAsync(endpoint, body));
        try
        {
            Assert.Single(results, r => r.IsSuccessStatusCode);
            Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        }
        finally
        {
            foreach (var result in results)
            {
                result.Dispose();
            }
        }
    }
}
