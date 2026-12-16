using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

internal static class VehicleImportChecks
{
    private const string Header = "stockId,purchaseAmount,purchaseCurrency\n";
    private const string Preview = "/api/v1/vehicle-imports/preview";
    private const string Commit = "/api/v1/vehicle-imports/commit";

    internal static async Task RunAsync(HttpClient owner, HttpClient other, HttpClient sales, HttpClient accountant)
    {
        int baseline = await CountAsync(owner);
        const string mixed = Header + "ok-new,15.25,USD\nAL-STOCK-001,1,USD\nshort,4\nDUP,0,AMD\ndup,1,USD";
        var preview = await RequestAsync(owner, Preview, mixed, HttpStatusCode.OK);
        var rows = preview.GetProperty("rows");
        Assert.Equal(5, rows.GetArrayLength());
        Assert.Equal("already_exists", rows[1].GetProperty("errors")[0].GetString());
        Assert.Equal("wrong_column_count", rows[2].GetProperty("errors")[0].GetString());
        Assert.Equal(3, rows[3].GetProperty("errors").GetArrayLength());
        Assert.Equal(0, (await RequestAsync(owner, Commit, mixed, HttpStatusCode.Conflict)).GetProperty("savedCount").GetInt32());
        Assert.Equal(baseline, await CountAsync(owner));

        const string largeRow = Header + "BIG-001,18,USD";
        var large = largeRow.PadRight(128 * 1024);
        // Exercise the largest escaped JSON envelope separately from the 128 KiB CSV limit.
        var escaped = "{\"csv\":\"" + string.Concat(large.Select(c => "\\u" + ((int)c).ToString("x4"))) + "\"}";
        using var body = new StringContent(escaped, Encoding.UTF8, "application/json");
        using var largePreview = await owner.PostAsync(Preview, body);
        largePreview.EnsureSuccessStatusCode();
        var largeResult = await largePreview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, largeResult.GetProperty("rows")[0].GetProperty("errors").GetArrayLength());
        Assert.Equal("file_too_large", (await RequestAsync(owner, Preview, large + "x", HttpStatusCode.OK)).GetProperty("fileErrors")[0].GetString());

        foreach (var restricted in new[] { sales, accountant })
        {
            foreach (var endpoint in new[] { Preview, Commit })
            {
                var problem = await RequestAsync(restricted, endpoint, mixed, HttpStatusCode.Forbidden);
                Assert.Equal("forbidden", problem.GetProperty("code").GetString());
            }
        }
        using (var noToken = new HttpRequestMessage(HttpMethod.Post, Preview) { Content = JsonContent.Create(new { csv = mixed }) })
        {
            noToken.Headers.Add("X-CSRF-TOKEN", "invalid-test-token");
            using var denied = await owner.SendAsync(noToken);
            Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
            Assert.Equal("csrf_invalid", (await denied.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }

        string Batch(string otherId) => Header + $"SHARED-001,70,USD\n{otherId},80,USD";
        string[] batches = [Batch("ONLY-A"), Batch("ONLY-B")];
        var attempts = await Task.WhenAll(batches.Select(csv => owner.PostAsJsonAsync(Commit, new { csv })));
        try
        {
            int winner = Array.FindIndex(attempts, response => response.StatusCode == HttpStatusCode.OK);
            Assert.InRange(winner, 0, 1);
            var won = await attempts[winner].Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, won.GetProperty("savedCount").GetInt32());
            Assert.Equal(HttpStatusCode.Conflict, attempts[1-winner].StatusCode);
            var lost = await attempts[1-winner].Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(0, lost.GetProperty("savedCount").GetInt32());
            Assert.Equal("already_exists", lost.GetProperty("rows")[0].GetProperty("errors")[0].GetString());
            await RequestAsync(owner, Commit, batches[winner], HttpStatusCode.Conflict);
            Assert.Equal(baseline + 2, await CountAsync(owner));
            Assert.Equal(2, (await RequestAsync(other, Commit, batches[winner], HttpStatusCode.OK)).GetProperty("savedCount").GetInt32());
        }
        finally { foreach (var response in attempts) response.Dispose(); }
    }

    private static async Task<int> CountAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/v1/vehicles?limit=1")).GetProperty("total").GetInt32();

    private static async Task<JsonElement> RequestAsync(HttpClient client, string path, string csv, HttpStatusCode expected)
    {
        using var response = await client.PostAsJsonAsync(path, new { csv });
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
