namespace MindColors.Features.Mail;

internal sealed class InternalMailRateLimiter
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private readonly Queue<long> attempts = new();
    private readonly object sync = new();
    private readonly TimeProvider timeProvider;

    public InternalMailRateLimiter() : this(TimeProvider.System) { }

    internal InternalMailRateLimiter(TimeProvider timeProvider) => this.timeProvider = timeProvider;

    public bool TryAcquire()
    {
        lock (sync)
        {
            var now = timeProvider.GetTimestamp();
            while (attempts.TryPeek(out var oldest) && timeProvider.GetElapsedTime(oldest, now) >= Interval)
            {
                attempts.Dequeue();
            }

            if (attempts.Count >= 3)
            {
                return false;
            }

            attempts.Enqueue(now);
            return true;
        }
    }
}
