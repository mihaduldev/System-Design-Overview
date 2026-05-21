using System;
using System.Collections.Generic;

namespace SystemDesign.RateLimiting;

/// <summary>
/// Sliding Window Log Rate Limiting Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                     HOW SLIDING WINDOW LOG WORKS                           │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  Instead of fixed windows, this algorithm keeps a log of EVERY request     │
/// │  timestamp. For each new request, it:                                      │
/// │  1. Removes all timestamps older than (now - windowSize)                   │
/// │  2. Counts remaining timestamps                                            │
/// │  3. Allows the request only if count < limit                               │
/// │                                                                             │
/// │  Visual (5 req/60s limit, current time = T):                               │
/// │                                                                             │
/// │  ──────────────────────────────────────────────────────────────────────►    │
/// │  T-90s    T-60s    T-50s  T-30s  T-20s  T-10s  T-5s    T                  │
/// │            │        ✓      ✓      ✓      ✓      ✓      ? (new request)    │
/// │            │        ├──────────────────────────────┤                        │
/// │            │           5 requests in window                                │
/// │            │                                                                │
/// │         Window starts here                                                 │
/// │                                                                             │
/// │  The window "slides" continuously — there are no edge spikes like          │
/// │  Fixed Window Counter.                                                     │
/// │                                                                             │
/// │  Pros:                                                                      │
/// │  ✓ Most accurate rate limiting — no boundary spike problem                 │
/// │  ✓ Precise per-request tracking                                            │
/// │  ✓ Simple to understand and implement                                      │
/// │                                                                             │
/// │  Cons:                                                                      │
/// │  ✗ Memory-intensive: stores every request timestamp                        │
/// │  ✗ O(N) cleanup per request (N = number of stored timestamps)             │
/// │  ✗ Not practical for high-throughput APIs (millions of req/sec)            │
/// │  ✗ Difficult to distribute across servers without shared storage           │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - ASP.NET Core does NOT include this algorithm built-in, but it can       │
/// │    be implemented as a custom IRateLimiterPolicy                           │
/// │  - Redis Sorted Sets (ZADD + ZRANGEBYSCORE) are commonly used for         │
/// │    distributed sliding window log implementations in .NET apps             │
/// │  - Useful for audit logging where you need exact request history           │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class SlidingWindowLog
{
    private readonly long _windowSizeSeconds;
    private readonly long _maxRequests;
    private readonly LinkedList<long> _requestLog;
    private readonly object _lock = new();

    public SlidingWindowLog(long windowSizeSeconds, long maxRequests)
    {
        _windowSizeSeconds = windowSizeSeconds;
        _maxRequests = maxRequests;
        _requestLog = new LinkedList<long>();
    }

    /// <summary>
    /// Returns true if the request is allowed.
    /// Evicts expired timestamps before checking the count.
    /// </summary>
    public bool AllowRequest()
    {
        lock (_lock)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long windowStart = now - _windowSizeSeconds;

            // Remove timestamps outside the current sliding window
            while (_requestLog.Count > 0 && _requestLog.First!.Value <= windowStart)
            {
                _requestLog.RemoveFirst();
            }

            if (_requestLog.Count < _maxRequests)
            {
                _requestLog.AddLast(now);
                return true;
            }

            return false;
        }
    }

    /// <summary>Current number of requests tracked in the window.</summary>
    public int CurrentCount
    {
        get { lock (_lock) { return _requestLog.Count; } }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class SlidingWindowLogDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("     SLIDING WINDOW LOG RATE LIMITER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        var limiter = new SlidingWindowLog(windowSizeSeconds: 5, maxRequests: 3);

        Console.WriteLine("  Window: 5 seconds, Limit: 3 requests\n");

        for (int i = 1; i <= 5; i++)
        {
            bool allowed = limiter.AllowRequest();
            Console.WriteLine($"  Request {i}: {(allowed ? "ALLOWED" : "DENIED")}  (tracked: {limiter.CurrentCount})");
        }

        Console.WriteLine("\n  Waiting 6 seconds for window to slide...\n");
        System.Threading.Thread.Sleep(6_000);

        for (int i = 6; i <= 8; i++)
        {
            bool allowed = limiter.AllowRequest();
            Console.WriteLine($"  Request {i}: {(allowed ? "ALLOWED" : "DENIED")}  (tracked: {limiter.CurrentCount})");
        }

        Console.WriteLine("\n💡 After the window slides, old requests are evicted and new ones allowed.");
    }
}
