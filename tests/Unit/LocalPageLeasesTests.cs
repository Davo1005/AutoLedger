using AutoLedger;
using Xunit;

public sealed class LocalPageLeasesTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void ReconnectProtectsTheNewStreamAndGraceExpiresAtThirtySeconds()
    {
        var clock = new Clock();
        var leases = new LocalPageLeases(clock);
        var id = Guid.NewGuid();
        Assert.Equal(new LocalPageStatus(0, false, null), leases.Snapshot());
        var first = leases.Connect(id)!;
        leases.Disconnect(id, first);
        clock.Now = clock.Now.AddSeconds(29);
        var second = leases.Connect(id)!;
        leases.Disconnect(id, first);
        clock.Now = clock.Now.AddHours(1);
        Assert.Equal(new LocalPageStatus(1, true, null), leases.Snapshot());
        leases.Disconnect(id, second);
        clock.Now = clock.Now.AddSeconds(30).AddTicks(-1);
        Assert.Equal(1, leases.Snapshot().ActivePages);
        clock.Now = clock.Now.AddTicks(1);
        var expired = clock.Now;
        clock.Now = clock.Now.AddMinutes(5);
        Assert.Equal(new LocalPageStatus(0, true, expired), leases.Snapshot());
    }

    [Fact]
    public void LatePagehideFromPreviousActivationPreservesRestoredPage()
    {
        var clock = new Clock();
        var leases = new LocalPageLeases(clock);
        var previous = Guid.NewGuid();
        var restored = Guid.NewGuid();
        leases.Connect(previous);
        leases.Connect(restored);
        leases.Close(previous);
        Assert.Null(leases.Connect(previous));
        leases.Close(previous);
        Assert.Equal(new LocalPageStatus(1, true, null), leases.Snapshot());
        leases.Close(restored);
        Assert.Equal(new LocalPageStatus(0, true, clock.Now), leases.Snapshot());
    }
}
