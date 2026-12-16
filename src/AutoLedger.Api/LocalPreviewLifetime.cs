namespace AutoLedger;

// Enabled only by the local launcher. Health probes do not count as dealer activity.
internal sealed class LocalPreviewLifetime(IHostApplicationLifetime host, IConfiguration config) : BackgroundService
{
    private int pendingRequests;

    public async Task Observe(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Path is { Value: "/health" or "/ready" })
        {
            await next(context);
            return;
        }
        Interlocked.Increment(ref pendingRequests);
        try { await next(context); }
        finally
        {
            Interlocked.Decrement(ref pendingRequests);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var control = config["AutoLedger:PreviewControlDirectory"];
        string? marker = control is null ? null : Path.Combine(control, $"stop-{Environment.ProcessId}");
        string? hold = control is null ? null : Path.Combine(control, $"hold-{Environment.ProcessId}");
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            bool requested = marker is not null && File.Exists(marker);
            bool retained = hold is not null && File.Exists(hold);
            // A quiet editor can contain unsaved work. Only an explicit release may stop this process.
            if (Volatile.Read(ref pendingRequests) == 0 && requested)
            {
                if (requested) { File.Delete(marker!); }
                if (retained) { File.Delete(hold!); }
                host.StopApplication();
                return;
            }
        }
    }
}
