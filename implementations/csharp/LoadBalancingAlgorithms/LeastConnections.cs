using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace SystemDesign.LoadBalancing;

/// <summary>
/// Least Connections Load Balancing Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                      HOW LEAST CONNECTIONS WORKS                            │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  Routes each new request to the server with the fewest active connections.  │
/// │  This is a dynamic, adaptive algorithm — it considers real-time server      │
/// │  load rather than just rotating through servers blindly.                    │
/// │                                                                             │
/// │  State at time T:                                                           │
/// │    Server A: 3 active connections                                           │
/// │    Server B: 1 active connection   ← New request goes HERE                 │
/// │    Server C: 5 active connections                                           │
/// │                                                                             │
/// │  The connection count increments when a request is assigned and             │
/// │  decrements when the request completes (connection released).              │
/// │                                                                             │
/// │  Pros:                                                                      │
/// │  ✓ Adapts to real-time server load                                         │
/// │  ✓ Handles varying request durations well                                  │
/// │  ✓ Better than round robin when requests have different processing times   │
/// │  ✓ Natural backpressure — slow servers get fewer requests                  │
/// │                                                                             │
/// │  Cons:                                                                      │
/// │  ✗ Requires tracking connection state (more overhead than round robin)     │
/// │  ✗ Tie-breaking adds complexity                                            │
/// │  ✗ Does not account for server capacity (a 2-core server with 2           │
/// │    connections may be more loaded than an 8-core server with 4)            │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - YARP supports LeastRequests load balancing policy                       │
/// │  - Kubernetes services use this via kube-proxy iptables rules              │
/// │  - HAProxy (commonly used with .NET apps) supports leastconn              │
/// │  - gRPC client-side load balancing in .NET supports pick_first & round_robin│
/// │    (least connections requires custom implementation)                       │
/// │  - Azure Load Balancer supports "least connections" distribution mode      │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class LeastConnectionsBalancer
{
    private readonly Dictionary<string, int> _serverConnections;
    private readonly object _lock = new();

    public LeastConnectionsBalancer(IEnumerable<string> servers)
    {
        _serverConnections = new Dictionary<string, int>();
        foreach (var server in servers)
        {
            _serverConnections[server] = 0;
        }
    }

    /// <summary>
    /// Returns the server with the fewest active connections and increments its count.
    /// Thread-safe: uses a lock since we need atomic read-then-write on the dictionary.
    /// </summary>
    public string GetNextServer()
    {
        lock (_lock)
        {
            var server = _serverConnections
                .OrderBy(kvp => kvp.Value)
                .First()
                .Key;

            _serverConnections[server]++;
            return server;
        }
    }

    /// <summary>
    /// Call this when a request completes to decrement the connection count.
    /// Forgetting to call this will cause the server to appear perpetually loaded.
    ///
    /// In a real ASP.NET Core app, you'd typically call this in a middleware's
    /// finally block or via IDisposable pattern on the connection lease.
    /// </summary>
    public void ReleaseConnection(string server)
    {
        lock (_lock)
        {
            if (_serverConnections.TryGetValue(server, out int count) && count > 0)
            {
                _serverConnections[server] = count - 1;
            }
        }
    }

    /// <summary>
    /// Returns current connection counts for monitoring/debugging.
    /// </summary>
    public IReadOnlyDictionary<string, int> GetConnectionCounts()
    {
        lock (_lock)
        {
            return new Dictionary<string, int>(_serverConnections);
        }
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class LeastConnectionsDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("     LEAST CONNECTIONS LOAD BALANCER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        var balancer = new LeastConnectionsBalancer(new[] { "Server1", "Server2", "Server3" });

        // Simulate: some requests complete faster than others
        var activeRequests = new List<(string Server, int RequestId)>();

        for (int i = 1; i <= 8; i++)
        {
            string server = balancer.GetNextServer();
            activeRequests.Add((server, i));

            var counts = balancer.GetConnectionCounts();
            Console.WriteLine($"  Request {i} → {server}  (Active: {string.Join(", ", counts.Select(c => $"{c.Key}={c.Value}"))})");

            // Simulate: release oldest connection every 3rd request
            if (i % 3 == 0 && activeRequests.Count > 0)
            {
                var oldest = activeRequests[0];
                balancer.ReleaseConnection(oldest.Server);
                activeRequests.RemoveAt(0);
                Console.WriteLine($"    ↳ Released connection from {oldest.Server} (Request {oldest.RequestId} completed)");
            }
        }

        Console.WriteLine("\n💡 Notice: New requests go to the least-loaded server.");
        Console.WriteLine("   This naturally balances load when request durations vary.");
    }
}
