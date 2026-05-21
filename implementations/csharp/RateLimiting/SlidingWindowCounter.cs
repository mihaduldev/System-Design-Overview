using System;

namespace SystemDesign.RateLimiting;

/// <summary>
/// Sliding Window Counter Rate Limiting Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                    HOW SLIDING WINDOW COUNTER WORKS                        │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  A hybrid approach combining Fixed Window Counter's memory efficiency       │
/// │  with Sliding Window Log's accuracy. Instead of storing every timestamp,   │
/// │  it uses a WEIGHTED estimate across two adjacent windows.                  │
/// │                                                                             │
/// │  Formula:                                                                   │
/// │  estimatedCount = previousWindowCount × overlapPercentage + currentCount   │
/// │                                                                             │
/// │  Example (limit: 10 req/min, we're 15 seconds into current window):        │
/// │                                                                             │
/// │  Previous window: 8 requests                                                │
/// │  Current window:  3 requests                                                │
/// │  Overlap: (60 - 15) / 60 = 75% of previous window still relevant          │
/// │                                                                             │
/// │  Estimated count = 8 × 0.75 + 3 = 9.0  →  Under limit (10), ALLOW        │
/// │                                                                             │
/// │  ┌──────────────────┬──────────────────┐                                   │
/// │  │  Previous Window  │  Current Window   │                                  │
/// │  │   8 requests      │  3 requests       │                                  │
/// │  │                  ┌┤←── sliding ──────→│                                  │
/// │  │    75% overlap   ││   25% elapsed     │                                  │
/// │  └──────────────────┴┴──────────────────┘                                  │
/// │                                                                             │
/// │  Pros:                                                                      │
/// │  ✓ O(1) time and O(1) space per request                                   │
/// │  ✓ Smooths boundary spikes (unlike fixed window)                           │
/// │  ✓ Low memory overhead (just 2 counters + 1 timestamp)                    │
/// │  ✓ Great accuracy for most practical use cases                             │
/// │                                                                             │
/// │  Cons:                                                                      │
/// │  ✗ Approximate, not exact (but very close in practice)                     │
/// │  ✗ Assumes even distribution within previous window                        │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - ASP.NET Core Rate Limiting: AddSlidingWindowLimiter                     │
/// │    builder.Services.AddRateLimiter(options => {                            │
/// │      options.AddSlidingWindowLimiter("sliding", opt => {                   │
/// │          opt.Window = TimeSpan.FromMinutes(1);                             │
/// │          opt.SegmentsPerWindow = 6; // 10-sec segments                     │
/// │          opt.PermitLimit = 100;                                            │
/// │      });                                                                    │
/// │    });                                                                      │
/// │  - This is the recommended algorithm for most ASP.NET Core APIs            │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class SlidingWindowCounter
{
    private readonly long _windowSizeSeconds;
    private readonly long _maxRequests;
    private long _currentWindowStart;
    private long _previousWindowCount;
    private long _currentWindowCount;
    private readonly object _lock = new();

    public SlidingWindowCounter(long windowSizeSeconds, long maxRequests)
    {
        _windowSizeSeconds = windowSizeSeconds;
        _maxRequests = maxRequests;
        _currentWindowStart = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        _previousWindowCount = 0;
        _currentWindowCount = 0;
    }

    public bool AllowRequest()
    {
        lock (_lock)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long timePassedInWindow = now - _currentWindowStart;

            // Check if we've moved to a new window
            if (timePassedInWindow >= _windowSizeSeconds)
            {
                _previousWindowCount = _currentWindowCount;
                _currentWindowCount = 0;
                _currentWindowStart = now;
                timePassedInWindow = 0;
            }

            // Weighted count: blend previous window's remaining portion with current count
            double overlapRatio = (_windowSizeSeconds - timePassedInWindow) / (double)_windowSizeSeconds;
            double weightedCount = _previousWindowCount * overlapRatio + _currentWindowCount;

            if (weightedCount < _maxRequests)
            {
                _currentWindowCount++;
                return true;
            }

            return false;
        }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class SlidingWindowCounterDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("   SLIDING WINDOW COUNTER RATE LIMITER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        var limiter = new SlidingWindowCounter(windowSizeSeconds: 10, maxRequests: 5);

        Console.WriteLine("  Window: 10 seconds, Limit: 5 requests\n");

        Console.WriteLine("  Sending 7 requests immediately:");
        for (int i = 1; i <= 7; i++)
        {
            Console.WriteLine($"    Request {i}: {(limiter.AllowRequest() ? "ALLOWED" : "DENIED")}");
        }

        Console.WriteLine("\n  Waiting 5 seconds (half window)...\n");
        System.Threading.Thread.Sleep(5_000);

        Console.WriteLine("  Sending 3 more requests:");
        for (int i = 8; i <= 10; i++)
        {
            Console.WriteLine($"    Request {i}: {(limiter.AllowRequest() ? "ALLOWED" : "DENIED")}");
        }

        Console.WriteLine("\n💡 The weighted estimate from the previous window reduces available slots.");
        Console.WriteLine("   This prevents the boundary spike problem that Fixed Window has.");
    }
}
