using MindColors.Features.Contact;
using MindColors.Features.Mail;
using Xunit;

namespace MindColors.Tests;

public sealed class InternalMailRateLimiterTests
{
    [Fact]
    public void AllowsThreeInAnyMinuteIndependentlyOfContactLimiter()
    {
        var clock = new TestTimeProvider();
        var limiter = new InternalMailRateLimiter(clock);
        using var contactLimiter = new ContactRateLimiter(clock);

        Assert.True(limiter.TryAcquire());
        Assert.True(limiter.TryAcquire());
        clock.Advance(TimeSpan.FromSeconds(30));
        Assert.True(limiter.TryAcquire());
        Assert.False(limiter.TryAcquire());
        Assert.True(contactLimiter.TryAcquire("client"));
        clock.Advance(TimeSpan.FromSeconds(30) - TimeSpan.FromTicks(1));
        Assert.False(limiter.TryAcquire());
        clock.Advance(TimeSpan.FromTicks(1));
        Assert.True(limiter.TryAcquire());
        Assert.True(limiter.TryAcquire());
        Assert.False(limiter.TryAcquire());
        clock.Advance(TimeSpan.FromSeconds(30));
        Assert.True(limiter.TryAcquire());
    }

    [Fact]
    public async Task ConcurrentAttemptsAllowOnlyThree()
    {
        var limiter = new InternalMailRateLimiter(new TestTimeProvider());
        var attempts = Enumerable.Range(0, 30)
            .Select(_ => Task.Run(() => limiter.TryAcquire()));

        var results = await Task.WhenAll(attempts);

        Assert.Equal(3, results.Count(acquired => acquired));
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private long timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Read(ref timestamp);
        public void Advance(TimeSpan interval) => Interlocked.Add(ref timestamp, interval.Ticks);
    }
}
