using System;
using System.Collections.Generic;
using System.Threading;

namespace SystemDesign.LoadBalancing;

/// <summary>
/// Round Robin Load Balancing Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                         HOW ROUND ROBIN WORKS                              │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  The simplest load balancing algorithm. Requests are distributed to         │
/// │  servers in sequential, circular order.                                     │
/// │                                                                             │
/// │  Request 1 → Server A                                                      │
/// │  Request 2 → Server B                                                      │
/// │  Request 3 → Server C                                                      │
/// │  Request 4 → Server A  (wraps around)                                      │
/// │  Request 5 → Server B                                                      │
/// │  ...                                                                        │
/// │                                                                             │
/// │  Pros:                                                                      │
/// │  ✓ Simple to implement and understand                                      │
/// │  ✓ Even distribution when servers have equal capacity                      │
/// │  ✓ No state tracking needed (just an index counter)                        │
/// │  ✓ Zero overhead per request                                               │
/// │                                                                             │
/// │  Cons:                                                                      │
/// │  ✗ Ignores server capacity differences                                     │
/// │  ✗ Ignores current server load                                             │
/// │  ✗ Ignores request processing time differences                             │
/// │  ✗ Not ideal when servers have different hardware specs                    │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - Kestrel uses round-robin for connection distribution across threads     │
/// │  - HttpClientFactory with multiple endpoints can use round-robin           │
/// │  - YARP (Yet Another Reverse Proxy) supports RoundRobin policy            │
/// │  - Azure Load Balancer uses round-robin as its default distribution mode   │
/// │                                                                             │
/// │  Thread Safety:                                                             │
/// │  Uses Interlocked.Increment for lock-free, thread-safe index management.   │
/// │  This is critical in ASP.NET Core where multiple threads handle requests   │
/// │  concurrently via the Kestrel thread pool.                                 │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class RoundRobinBalancer
{
    private readonly List<string> _servers;
    private int _currentIndex = -1;

    public RoundRobinBalancer(IEnumerable<string> servers)
    {
        _servers = new List<string>(servers);
    }

    /// <summary>
    /// Returns the next server in circular order.
    /// Thread-safe via Interlocked.Increment (no locks needed).
    /// </summary>
    public string GetNextServer()
    {
        int index = Interlocked.Increment(ref _currentIndex);
        // Use modulo to wrap around; Math.Abs handles int overflow edge case
        return _servers[Math.Abs(index % _servers.Count)];
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class RoundRobinDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("       ROUND ROBIN LOAD BALANCER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        var balancer = new RoundRobinBalancer(new[] { "Server1", "Server2", "Server3" });

        for (int i = 1; i <= 9; i++)
        {
            Console.WriteLine($"  Request {i} → {balancer.GetNextServer()}");
        }

        Console.WriteLine("\n💡 Notice: Requests cycle evenly through all servers.");
    }
}
