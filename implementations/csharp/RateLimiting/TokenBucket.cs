using System;

namespace SystemDesign.RateLimiting;

/// <summary>
/// Token Bucket Rate Limiting Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                         HOW TOKEN BUCKET WORKS                             │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  A bucket holds tokens that refill at a constant rate. Each request         │
/// │  consumes one or more tokens. If the bucket has enough tokens, the          │
/// │  request is allowed. If not, it's denied.                                  │
/// │                                                                             │
/// │      Token refill (1 token/sec)                                             │
/// │          │                                                                  │
/// │          ▼                                                                  │
/// │      ┌───────────┐  capacity = 10 tokens                                  │
/// │      │ ○ ○ ○ ○ ○ │                                                         │
/// │      │ ○ ○ ○     │  ← 8 tokens currently available                        │
/// │      └───────────┘                                                         │
/// │          │                                                                  │
/// │          ▼  Request consumes token(s)                                      │
/// │       Allowed                                                               │
/// │                                                                             │
/// │  Key insight: Unlike Leaky Bucket, Token Bucket ALLOWS BURSTS.             │
/// │  If the bucket is full (10 tokens), a client can immediately make          │
/// │  10 requests. After that, they must wait for tokens to refill.             │
/// │                                                                             │
/// │  Variable-cost requests:                                                    │
/// │  Different endpoints can consume different token amounts:                  │
/// │    GET /users     → 1 token  (cheap operation)                             │
/// │    POST /reports  → 5 tokens (expensive operation)                         │
/// │    POST /upload   → 10 tokens (very expensive operation)                   │
/// │                                                                             │
/// │  This is the most popular algorithm because it balances:                   │
/// │  ✓ Burst tolerance (allows short spikes)                                   │
/// │  ✓ Long-term rate control (refill rate caps sustained throughput)          │
/// │  ✓ Variable request costs (different operations cost different tokens)     │
/// │  ✓ Simple implementation (counter + timestamp)                             │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - ASP.NET Core Rate Limiting: AddTokenBucketLimiter                       │
/// │    builder.Services.AddRateLimiter(options => {                            │
/// │      options.AddTokenBucketLimiter("token", opt => {                       │
/// │          opt.TokenLimit = 100;                                             │
/// │          opt.ReplenishmentPeriod = TimeSpan.FromSeconds(10);               │
/// │          opt.TokensPerPeriod = 20;                                         │
/// │          opt.AutoReplenishment = true;                                     │
/// │      });                                                                    │
/// │    });                                                                      │
/// │  - Amazon and GitHub APIs use token bucket for rate limiting               │
/// │  - Azure API Management supports token bucket via rate-limit policy        │
/// │  - Polly can implement token bucket via custom ResiliencePipeline          │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class TokenBucket
{
    private readonly long _capacity;
    private readonly double _fillRate; // tokens per second
    private double _tokens;
    private DateTimeOffset _lastRefillTime;
    private readonly object _lock = new();

    /// <param name="capacity">Maximum tokens the bucket can hold (burst size)</param>
    /// <param name="fillRate">Tokens added per second (sustained rate)</param>
    public TokenBucket(long capacity, double fillRate)
    {
        _capacity = capacity;
        _fillRate = fillRate;
        _tokens = capacity; // Start with a full bucket
        _lastRefillTime = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Attempts to consume the specified number of tokens.
    /// Returns true if enough tokens are available, false otherwise.
    /// </summary>
    /// <param name="tokensRequested">Number of tokens this request costs (default: 1)</param>
    public bool AllowRequest(int tokensRequested = 1)
    {
        lock (_lock)
        {
            Refill();

            if (_tokens >= tokensRequested)
            {
                _tokens -= tokensRequested;
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Adds tokens based on elapsed time since last refill.
    /// Tokens never exceed capacity.
    /// </summary>
    private void Refill()
    {
        var now = DateTimeOffset.UtcNow;
        double elapsedMs = (now - _lastRefillTime).TotalMilliseconds;
        double tokensToAdd = elapsedMs * _fillRate / 1000.0;

        _tokens = Math.Min(_capacity, _tokens + tokensToAdd);
        _lastRefillTime = now;
    }

    /// <summary>Current available tokens (for monitoring).</summary>
    public double AvailableTokens
    {
        get { lock (_lock) { Refill(); return _tokens; } }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class TokenBucketDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("       TOKEN BUCKET RATE LIMITER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        // 10 token capacity, refills at 2 tokens/second
        var limiter = new TokenBucket(capacity: 10, fillRate: 2);

        Console.WriteLine("  Capacity: 10 tokens, Refill: 2 tokens/sec\n");

        // Burst: consume all tokens quickly
        Console.WriteLine("  Burst of 12 requests (1 token each):");
        for (int i = 1; i <= 12; i++)
        {
            bool allowed = limiter.AllowRequest();
            Console.WriteLine($"    Request {i,2}: {(allowed ? "ALLOWED" : "DENIED")}  (tokens: {limiter.AvailableTokens:F1})");
        }

        Console.WriteLine("\n  Waiting 3 seconds for refill (expect ~6 new tokens)...\n");
        System.Threading.Thread.Sleep(3_000);

        Console.WriteLine($"  Available tokens after wait: {limiter.AvailableTokens:F1}");

        // Variable cost requests
        Console.WriteLine("\n  Variable-cost requests:");
        Console.WriteLine($"    Cheap request  (1 token):  {(limiter.AllowRequest(1) ? "ALLOWED" : "DENIED")}");
        Console.WriteLine($"    Medium request (3 tokens): {(limiter.AllowRequest(3) ? "ALLOWED" : "DENIED")}");
        Console.WriteLine($"    Expensive request (5 tokens): {(limiter.AllowRequest(5) ? "ALLOWED" : "DENIED")}");

        Console.WriteLine("\n💡 Token bucket allows bursts up to capacity, then enforces steady rate.");
        Console.WriteLine("   Different operations can consume different token amounts.");
    }
}
