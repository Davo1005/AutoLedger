using System.Net;
using Microsoft.AspNetCore.Http.Features;

namespace AutoLedger;

internal static class LocalLifecycleEndpoints
{
    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup("/api/local-lifecycle");
        routes.MapGet("", (HttpContext context, LocalPageLeases pages) =>
            AllowsLocalRequest(context, false) ? Results.Ok(pages.Snapshot()) : Results.StatusCode(403));
        routes.MapGet("/pages/{pageId:guid}/events", StreamPageAsync);
        routes.MapPost("/pages/{pageId:guid}/close", (Guid pageId, HttpContext context, LocalPageLeases pages) =>
        {
            if (!AllowsLocalRequest(context, true)) return Results.StatusCode(403);
            if (pageId == Guid.Empty) return Results.BadRequest();
            pages.Close(pageId);
            return Results.NoContent();
        });
    }

    private static bool AllowsLocalRequest(HttpContext context, bool requireOrigin)
    {
        var request = context.Request;
        if (context.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote) ||
            context.Connection.LocalIpAddress is not { } local || !IPAddress.IsLoopback(local))
            return false;
        var host = request.Host.Host.Trim('[', ']');
        if (!string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) &&
            !(IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip))) return false;

        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        var sameOrigin = string.Equals(fetchSite, "same-origin", StringComparison.Ordinal);
        if (fetchSite.Length != 0 && !sameOrigin && fetchSite != "none") return false;
        var origin = request.Headers.Origin;
        if (origin.Count == 0) return !requireOrigin || sameOrigin;
        return origin.Count == 1 && string.Equals(origin[0], $"{request.Scheme}://{request.Host.Value}",
            StringComparison.OrdinalIgnoreCase);
    }

    private static async Task StreamPageAsync(Guid pageId, HttpContext context, LocalPageLeases pages)
    {
        var response = context.Response;
        if (!AllowsLocalRequest(context, true)) { response.StatusCode = 403; return; }
        if (pageId == Guid.Empty) { response.StatusCode = 400; return; }
        var stream = pages.Connect(pageId);
        if (stream is null) { response.StatusCode = 204; return; }
        var aborted = context.RequestAborted;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        try
        {
            context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            response.ContentType = "text/event-stream";
            response.Headers.CacheControl = "no-store";
            await response.WriteAsync(": connected\n\n", aborted);
            await response.Body.FlushAsync(aborted);
            while (!stream.IsCompleted && !aborted.IsCancellationRequested)
            {
                var tick = timer.WaitForNextTickAsync(aborted).AsTask();
                if (await Task.WhenAny(tick, stream) == stream || !await tick) break;
                await response.WriteAsync(": heartbeat\n\n", aborted);
                await response.Body.FlushAsync(aborted);
            }
        }
        catch (OperationCanceledException) when (aborted.IsCancellationRequested) { }
        catch (IOException) { /* The connection ended before the next heartbeat was delivered. */ }
        finally { pages.Disconnect(pageId, stream); }
    }
}
