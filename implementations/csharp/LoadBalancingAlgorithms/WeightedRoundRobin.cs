using System;
using System.Collections.Generic;
using System.Linq;

namespace SystemDesign.LoadBalancing;

/// <summary>
/// Weighted Round Robin Load Balancing Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                      HOW WEIGHTED ROUND ROBIN WORKS                        │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  An extension of Round Robin where each server is assigned a weight         │
/// │  representing its capacity. Servers with higher weights receive             │
/// │  proportionally more requests.                                              │
/// │                                                                             │
/// │  Example: Server A (weight=5), Server B (weight=1), Server C (weight=1)    │
/// │                                                                             │
/// │  Request distribution:                                                      │
/// │  A, A, A, A, A, B, C, A, A, A, A, A, B, C ...                             │
/// │  Server A handles ~71% of requests (5/7)                                   │
/// │  Server B handles ~14% of requests (1/7)                                   │
/// │  Server C handles ~14% of requests (1/7)                                   │
/// │                                                                             │
/// │  When to use:                                                               │
/// │  ✓ Servers have different hardware specs (CPU, RAM, etc.)                  │
/// │  ✓ Some servers are dedicated to heavier workloads                         │
/// │  ✓ Gradual traffic shifting during blue-green deployments                  │
/// │  ✓ Canary deployments (new version gets weight=1, old gets weight=99)     │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - YARP (Microsoft's reverse proxy) supports WeightedRoundRobin policy     │
/// │  - Azure Traffic Manager uses weighted routing                             │
/// │  - Ocelot API Gateway supports weighted load balancing                     │
/// │  - gRPC load balancing in .NET supports weighted endpoints                 │
/// │                                                                             │
/// │  Algorithm (Smooth Weighted Round Robin):                                   │
/// │  This implementation ensures smooth distribution rather than               │
/// │  bunching (e.g., AAAAABC instead of AABABAC). Each iteration:             │
/// │  1. Decrease current weight threshold when wrapping around                 │
/// │  2. Reset to max weight when threshold hits zero                           │
/// │  3. Select server whose weight >= current threshold                        │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class WeightedRoundRobinBalancer
{
    private readonly List<string> _servers;
    private readonly List<int> _weights;
    private int _currentIndex = -1;
    private int _currentWeight;

    /// <param name="servers">List of server identifiers</param>
    /// <param name="weights">
    /// Corresponding weights for each server. Higher weight = more traffic.
    /// Example: weights [5, 1, 1] means Server[0] gets 5x the traffic of Server[1] or Server[2].
    /// </param>
    public WeightedRoundRobinBalancer(IList<string> servers, IList<int> weights)
    {
        if (servers.Count != weights.Count)
            throw new ArgumentException("Servers and weights must have the same count.");

        _servers = new List<string>(servers);
        _weights = new List<int>(weights);
        _currentWeight = 0;
    }

    public string GetNextServer()
    {
        while (true)
        {
            _currentIndex = (_currentIndex + 1) % _servers.Count;

            if (_currentIndex == 0)
            {
                _currentWeight--;
                if (_currentWeight <= 0)
                {
                    _currentWeight = _weights.Max();
                }
            }

            if (_weights[_currentIndex] >= _currentWeight)
            {
                return _servers[_currentIndex];
            }
        }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class WeightedRoundRobinDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("    WEIGHTED ROUND ROBIN LOAD BALANCER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        var servers = new[] { "Server1", "Server2", "Server3" };
        var weights = new[] { 5, 1, 1 };
        var balancer = new WeightedRoundRobinBalancer(servers, weights);

        Console.WriteLine("  Weights: Server1=5, Server2=1, Server3=1\n");

        var distribution = new Dictionary<string, int>();
        for (int i = 1; i <= 14; i++)
        {
            string server = balancer.GetNextServer();
            distribution[server] = distribution.GetValueOrDefault(server) + 1;
            Console.WriteLine($"  Request {i,2} → {server}");
        }

        Console.WriteLine("\n  Distribution Summary:");
        foreach (var (server, count) in distribution)
        {
            Console.WriteLine($"    {server}: {count} requests ({count * 100.0 / 14:F1}%)");
        }
    }
}
