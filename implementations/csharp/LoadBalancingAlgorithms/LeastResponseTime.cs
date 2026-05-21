using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SystemDesign.LoadBalancing;

/// <summary>
/// Least Response Time Load Balancing Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                     HOW LEAST RESPONSE TIME WORKS                          │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  Routes each new request to the server with the lowest observed response    │
/// │  time. This algorithm is aware of actual server performance, not just       │
/// │  connection count.                                                          │
/// │                                                                             │
/// │  State at time T:                                                           │
/// │    Server A: avg response time = 45ms                                      │
/// │    Server B: avg response time = 12ms  ← New request goes HERE             │
/// │    Server C: avg response time = 89ms                                      │
/// │                                                                             │
/// │  How it differs from Least Connections:                                     │
/// │  - Least Connections: "Who has the fewest active requests?"                │
/// │  - Least Response Time: "Who responds the fastest?"                        │
/// │                                                                             │
/// │  A server with 10 active connections but 5ms response time may be          │
/// │  a better choice than a server with 2 connections but 500ms response time. │
/// │                                                                             │
/// │  Pros:                                                                      │
/// │  ✓ Routes to the genuinely fastest server                                  │
/// │  ✓ Automatically adapts to server health and network conditions            │
/// │  ✓ Excellent for heterogeneous server environments                         │
/// │  ✓ Self-healing: slow servers naturally get less traffic                   │
/// │                                                                             │
/// │  Cons:                                                                      │
/// │  ✗ Requires response time measurement (adds slight overhead)              │
/// │  ✗ Response time can be noisy (one slow request skews the metric)         │
/// │  ✗ May "thundering herd" to a freshly started server (response=0)         │
/// │  ✗ Historical data may not predict future performance                      │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - YARP doesn't have built-in least-response-time but supports custom     │
/// │    ILoadBalancingPolicy implementations                                    │
/// │  - Azure Application Gateway supports least-response-time routing          │
/// │  - Polly (resilience library) can weight retries by response time          │
/// │  - HttpClient with custom DelegatingHandler can track response times       │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class LeastResponseTimeBalancer
{
    private readonly List<string> _servers;
    private readonly double[] _responseTimes;
    private readonly object _lock = new();

    public LeastResponseTimeBalancer(IList<string> servers)
    {
        _servers = new List<string>(servers);
        _responseTimes = new double[servers.Count]; // All start at 0ms
    }

    /// <summary>
    /// Returns the server with the lowest recorded response time.
    /// </summary>
    public string GetNextServer()
    {
        lock (_lock)
        {
            int minIndex = 0;
            double minTime = _responseTimes[0];

            for (int i = 1; i < _responseTimes.Length; i++)
            {
                if (_responseTimes[i] < minTime)
                {
                    minTime = _responseTimes[i];
                    minIndex = i;
                }
            }

            return _servers[minIndex];
        }
    }

    /// <summary>
    /// Updates the tracked response time for a server after a request completes.
    /// In production, you'd typically use an exponential moving average (EMA)
    /// to smooth out spikes: newAvg = alpha * latestTime + (1 - alpha) * oldAvg
    /// </summary>
    public void UpdateResponseTime(string server, double responseTimeMs)
    {
        lock (_lock)
        {
            int index = _servers.IndexOf(server);
            if (index >= 0)
            {
                _responseTimes[index] = responseTimeMs;
            }
        }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class LeastResponseTimeDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("    LEAST RESPONSE TIME LOAD BALANCER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        var balancer = new LeastResponseTimeBalancer(new[] { "Server1", "Server2", "Server3" });
        var random = new Random(42); // Fixed seed for reproducibility

        for (int i = 1; i <= 8; i++)
        {
            string server = balancer.GetNextServer();

            // Simulate varying response times (50ms to 500ms)
            double responseTime = 50 + random.NextDouble() * 450;
            balancer.UpdateResponseTime(server, responseTime);

            Console.WriteLine($"  Request {i} → {server}  (Response: {responseTime:F0}ms)");
        }

        Console.WriteLine("\n💡 Notice: After initial measurements, requests favor the fastest server.");
        Console.WriteLine("   Response time tracking enables intelligent, adaptive routing.");
    }
}
