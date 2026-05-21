using System;
using System.Collections.Generic;

namespace SystemDesign.RateLimiting;

/// <summary>
/// Leaky Bucket Rate Limiting Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                        HOW LEAKY BUCKET WORKS                              │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  Imagine a bucket with a small hole at the bottom. Water (requests) is      │
/// │  poured in from the top. Water leaks out at a CONSTANT rate from the hole. │
/// │  If the bucket overflows, new water (requests) is rejected.                │
/// │                                                                             │
/// │      Incoming requests                                                      │
/// │          │ │ │                                                               │
/// │          ▼ ▼ ▼                                                               │
/// │      ┌───────────┐  capacity = 5                                           │
/// │      │ ● ● ● ● ● │  ← bucket (queue of requests)                          │
/// │      │ ● ● ●     │  ← 3 currently in bucket                               │
/// │      └─────┬─────┘                                                         │
/// │            │                                                                │
/// │            ▼  leak_rate = 1 req/sec (constant outflow)                     │
/// │        Processed                                                            │
/// │                                                                             │
/// │  Key properties:                                                            │
/// │  - OUTPUT rate is constant regardless of input rate                         │
/// │  - Smooths out bursty traffic into a steady stream                         │
/// │  - Excess requests are queued (up to capacity), then dropped               │
/// │                                                                             │
/// │  Token Bucket vs Leaky Bucket:                                              │
/// │  ┌──────────────────────┬──────────────────────────────┐                   │
/// │  │    Leaky Bucket      │      Token Bucket            │                   │
/// │  ├──────────────────────┼──────────────────────────────┤                   │
/// │  │ Constant output rate │ Allows bursts up to capacity │                   │
/// │  │ Traffic shaping      │ Traffic policing             │                   │
/// │  │ Queue-based          │ Counter-based                │                   │
/// │  │ Smooths spikes       │ Permits short spikes         │                   │
/// │  └──────────────────────┴──────────────────────────────┘                   │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - Not directly available in ASP.NET Core rate limiting middleware          │
/// │  - Commonly implemented in API gateways (Azure API Management)             │
/// │  - Useful for background job processing (Hangfire, Quartz.NET) to          │
/// │    control outbound API call rates                                          │
/// │  - System.Threading.Channels can model leaky bucket queuing naturally      │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class LeakyBucket
{
    private readonly long _capacity;
    private readonly double _leakRate; // requests per second
    private readonly Queue<DateTimeOffset> _bucket;
    private DateTimeOffset _lastLeakTime;
    private readonly object _lock = new();

    /// <param name="capacity">Maximum requests the bucket can hold at once</param>
    /// <param name="leakRate">Rate at which requests leak out (requests per second)</param>
    public LeakyBucket(long capacity, double leakRate)
    {
        _capacity = capacity;
        _leakRate = leakRate;
        _bucket = new Queue<DateTimeOffset>();
        _lastLeakTime = DateTimeOffset.UtcNow;
    }

    public bool AllowRequest()
    {
        lock (_lock)
        {
            Leak(); // First, process any leaked requests

            if (_bucket.Count < _capacity)
            {
                _bucket.Enqueue(DateTimeOffset.UtcNow);
                return true;
            }

            return false; // Bucket is full
        }
    }

    /// <summary>
    /// Simulates the "leak" — removes requests from the bucket based on
    /// elapsed time and leak rate.
    /// </summary>
    private void Leak()
    {
        var now = DateTimeOffset.UtcNow;
        double elapsedMs = (now - _lastLeakTime).TotalMilliseconds;
        int leakedItems = (int)(elapsedMs * _leakRate / 1000.0);

        for (int i = 0; i < leakedItems && _bucket.Count > 0; i++)
        {
            _bucket.Dequeue();
        }

        _lastLeakTime = now;
    }

    public int CurrentBucketSize
    {
        get { lock (_lock) { return _bucket.Count; } }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class LeakyBucketDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("       LEAKY BUCKET RATE LIMITER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        // Bucket holds 5 requests, leaks 1 request per second
        var limiter = new LeakyBucket(capacity: 5, leakRate: 1);

        Console.WriteLine("  Capacity: 5, Leak rate: 1 req/sec\n");

        Console.WriteLine("  Burst of 7 requests:");
        for (int i = 1; i <= 7; i++)
        {
            bool allowed = limiter.AllowRequest();
            Console.WriteLine($"    Request {i}: {(allowed ? "ALLOWED" : "DENIED")}  (bucket: {limiter.CurrentBucketSize})");
        }

        Console.WriteLine("\n  Waiting 3 seconds for bucket to leak...\n");
        System.Threading.Thread.Sleep(3_000);

        Console.WriteLine("  Sending 3 more requests:");
        for (int i = 8; i <= 10; i++)
        {
            bool allowed = limiter.AllowRequest();
            Console.WriteLine($"    Request {i}: {(allowed ? "ALLOWED" : "DENIED")}  (bucket: {limiter.CurrentBucketSize})");
        }

        Console.WriteLine("\n💡 The bucket fills up during bursts, then leaks at a constant rate.");
        Console.WriteLine("   This smooths traffic instead of allowing sharp spikes.");
    }
}
