using System.Threading.RateLimiting;

namespace MindColors.Features.Contact;

public sealed class ContactRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> limiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<string, string>(_ =>
            RateLimitPartition.GetFixedWindowLimiter("global", _ => CreateOptions(30))),
        PartitionedRateLimiter.Create<string, string>(address =>
            RateLimitPartition.GetFixedWindowLimiter(address, _ => CreateOptions(3))));

    public bool TryAcquire(string address)
    {
        using var lease = limiter.AttemptAcquire(address);
        return lease.IsAcquired;
    }

    private static FixedWindowRateLimiterOptions CreateOptions(int permits) => new()
    {
        PermitLimit = permits,
        Window = TimeSpan.FromMinutes(10),
        QueueLimit = 0,
        AutoReplenishment = true
    };

    public void Dispose() => limiter.Dispose();
}
