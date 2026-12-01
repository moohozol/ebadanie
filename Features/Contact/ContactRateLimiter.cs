using System.Threading.RateLimiting;

namespace MindColors.Features.Contact;

public sealed class ContactRateLimiter : IDisposable
{
    private static readonly TimeSpan ClientInterval = TimeSpan.FromMinutes(3);
    private readonly PartitionedRateLimiter<string> globalLimiter = PartitionedRateLimiter.Create<string, string>(_ =>
        RateLimitPartition.GetFixedWindowLimiter("global", _ => CreateOptions()));
    private readonly Dictionary<string, long> lastAttempts = new();
    private readonly object sync = new();
    private readonly TimeProvider timeProvider;
    private long lastCleanup;

    public ContactRateLimiter() : this(TimeProvider.System) { }

    internal ContactRateLimiter(TimeProvider timeProvider)
    {
        this.timeProvider = timeProvider;
        lastCleanup = timeProvider.GetTimestamp();
    }

    public bool TryAcquire(string address)
    {
        using var lease = globalLimiter.AttemptAcquire(address);
        if (!lease.IsAcquired)
        {
            return false;
        }

        lock (sync)
        {
            var now = timeProvider.GetTimestamp();
            if (timeProvider.GetElapsedTime(lastCleanup, now) >= ClientInterval)
            {
                foreach (var entry in lastAttempts)
                {
                    if (timeProvider.GetElapsedTime(entry.Value, now) >= ClientInterval)
                    {
                        lastAttempts.Remove(entry.Key);
                    }
                }
                lastCleanup = now;
            }

            if (lastAttempts.TryGetValue(address, out var lastAttempt) &&
                timeProvider.GetElapsedTime(lastAttempt, now) < ClientInterval)
            {
                return false;
            }

            lastAttempts[address] = now;
            return true;
        }
    }

    private static FixedWindowRateLimiterOptions CreateOptions() => new()
    {
        PermitLimit = 30,
        Window = TimeSpan.FromMinutes(10),
        QueueLimit = 0,
        AutoReplenishment = true
    };

    public void Dispose() => globalLimiter.Dispose();
}
