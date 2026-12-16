namespace AutoLedger;

internal sealed class LocalPageLeases(TimeProvider clock)
{
    private static readonly TimeSpan ReconnectGrace = TimeSpan.FromSeconds(30);
    private readonly object gate = new();
    private readonly Dictionary<Guid, Page> pages = new();
    private readonly Dictionary<Guid, DateTimeOffset> closed = new();
    private bool seenPage;
    private DateTimeOffset? lastPageClosedUtc;

    private sealed class Page
    {
        public TaskCompletionSource Stream { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public DateTimeOffset? ExpiresUtc { get; set; }
    }

    public Task? Connect(Guid id)
    {
        lock (gate)
        {
            Sweep(clock.GetUtcNow());
            if (closed.ContainsKey(id)) return null;
            if (pages.TryGetValue(id, out var previous)) previous.Stream.TrySetResult();
            var page = new Page();
            pages[id] = page;
            seenPage = true;
            lastPageClosedUtc = null;
            return page.Stream.Task;
        }
    }

    public void Disconnect(Guid id, Task stream)
    {
        lock (gate)
        {
            // A reconnect can replace this stream before its finally block runs.
            if (pages.TryGetValue(id, out var page) && ReferenceEquals(page.Stream.Task, stream))
                page.ExpiresUtc ??= clock.GetUtcNow() + ReconnectGrace;
        }
    }

    public void Close(Guid id)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            Sweep(now);
            // A pagehide beacon can arrive ahead of the initial EventSource request.
            closed[id] = now + ReconnectGrace;
            if (pages.Remove(id, out var page))
            {
                page.Stream.TrySetResult();
                if (pages.Count == 0) lastPageClosedUtc = now;
            }
        }
    }

    public LocalPageStatus Snapshot()
    {
        lock (gate)
        {
            Sweep(clock.GetUtcNow());
            return new(pages.Count, seenPage, lastPageClosedUtc);
        }
    }

    private void Sweep(DateTimeOffset now)
    {
        foreach (var entry in closed.Where(pair => pair.Value <= now).ToArray())
            closed.Remove(entry.Key);
        DateTimeOffset? lastExpiry = null;
        foreach (var entry in pages.Where(pair => pair.Value.ExpiresUtc <= now).ToArray())
        {
            pages.Remove(entry.Key);
            var expiry = entry.Value.ExpiresUtc;
            if (lastExpiry is null || expiry > lastExpiry) lastExpiry = expiry;
        }
        if (pages.Count == 0 && lastExpiry.HasValue) lastPageClosedUtc = lastExpiry;
    }
}

internal sealed record LocalPageStatus(int ActivePages, bool SeenPage, DateTimeOffset? LastPageClosedUtc);
