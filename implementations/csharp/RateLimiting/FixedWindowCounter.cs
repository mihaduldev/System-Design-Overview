using System;
using System.Threading;

namespace SystemDesign.RateLimiting;

/// <summary>
/// Fixed Window Counter Rate Limiting Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                     HOW FIXED WINDOW COUNTER WORKS                         │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  Time is divided into fixed-size windows. Each window has a counter that    │
/// │  tracks how many requests have been made. When the counter exceeds the      │
/// │  limit, requests are denied until the next window starts.                  │
/// │                                                                             │
/// │  Timeline (5 req/minute limit):                                             │
/// │                                                                             │
/// │  Window 1 (00:00-01:00)    Window 2 (01:00-02:00)    Window 3 (02:00-03:00)│
/// │  ┌──────────────────┐      ┌──────────────────┐      ┌──────────────────┐  │
/// │  │ ✓✓✓✓✓✗✗         │      │ ✓✓✓              │      │ ✓✓✓✓✓✗✗✗        │  │
/// │  │ count=5 (FULL)   │      │ count=3 (OK)     │      │ count=5 (FULL)   │  │
/// │  └──────────────────┘      └──────────────────┘      └──────────────────┘  │
/// │                                                                             │
/// │  ⚠️ Boundary Spike Problem:                                                │
/// │  A client can send 5 requests at 00:59 AND 5 more at 01:01,               │
/// │  effectively getting 10 requests in a 2-second span despite a              │
/// │  5 req/minute limit. This is the main drawback of this algorithm.          │
/// │                                                                             │
/// │  Pros:                                                                      │
/// │  ✓ Extremely simple and memory-efficient (just a counter + timestamp)      │
/// │  ✓ O(1) time and space per request                                         │
/// │  ✓ Easy to implement in distributed systems using Redis INCR + EXPIRE     │
/// │                                                                             │
/// │  Cons:                                                                      │
/// │  ✗ Boundary spike problem (see above)                                      │
/// │  ✗ Bursty traffic at window edges                                          │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - ASP.NET Core Rate Limiting middleware (AddFixedWindowLimiter)            │
/// │    in Microsoft.AspNetCore.RateLimiting                                    │
/// │  - Usage: builder.Services.AddRateLimiter(options => {                     │
/// │      options.AddFixedWindowLimiter("fixed", opt => {                       │
/// │          opt.Window = TimeSpan.FromMinutes(1);                             │
/// │          opt.PermitLimit = 100;                                            │
/// │      });                                                                    │
/// │    });                                                                      │
/// │  - Redis-backed distributed rate limiting via StackExchange.Redis          │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class FixedWindowCounter
{
    private readonly long _windowSizeSeconds;
    private readonly long _maxRequests;
    private long _currentWindowStart;
    private long _requestCount;
    private readonly object _lock = new();

    /// <param name="windowSizeSeconds">Duration of each window (e.g., 60 for per-minute limiting)</param>
    /// <param name="maxRequests">Maximum requests allowed per window</param>
    public FixedWindowCounter(long windowSizeSeconds, long maxRequests)
    {
        _windowSizeSeconds = windowSizeSeconds;
        _maxRequests = maxRequests;
        _currentWindowStart = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        _requestCount = 0;
    }

    /// <summary>
    /// Returns true if the request is allowed, false if rate limit exceeded.
    /// Thread-safe via lock.
    /// </summary>
    public bool AllowRequest()
    {
        lock (_lock)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            // Check if we've moved to a new window
            if (now - _currentWindowStart >= _windowSizeSeconds)
            {
                _currentWindowStart = now;
                _requestCount = 0;
            }

            if (_requestCount < _maxRequests)
            {
                _requestCount++;
                return true;
            }

            return false;
        }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class FixedWindowCounterDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("      FIXED WINDOW COUNTER RATE LIMITER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        // Allow 5 requests per 10-second window
        var limiter = new FixedWindowCounter(windowSizeSeconds: 10, maxRequests: 5);

        Console.WriteLine("  Window: 10 seconds, Limit: 5 requests\n");

        for (int i = 1; i <= 8; i++)
        {
            bool allowed = limiter.AllowRequest();
            Console.WriteLine($"  Request {i}: {(allowed ? "ALLOWED" : "DENIED")}");
        }

        Console.WriteLine("\n  Waiting for window to reset...");
        Thread.Sleep(10_000);

        bool afterReset = limiter.AllowRequest();
        Console.WriteLine($"  Request 9 (after reset): {(afterReset ? "ALLOWED" : "DENIED")}");

        Console.WriteLine("\n💡 First 5 requests pass, next 3 are denied, then counter resets.");
    }
}
