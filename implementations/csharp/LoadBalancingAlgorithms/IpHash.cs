using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SystemDesign.LoadBalancing;

/// <summary>
/// IP Hash Load Balancing Algorithm
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                          HOW IP HASH WORKS                                 │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  The client's IP address is hashed to determine which server handles        │
/// │  the request. The SAME client IP always maps to the SAME server.           │
/// │                                                                             │
/// │  Hash("192.168.0.1") % 3 = 1  →  Server B                                 │
/// │  Hash("192.168.0.2") % 3 = 0  →  Server A                                 │
/// │  Hash("192.168.0.1") % 3 = 1  →  Server B  (same client, same server!)   │
/// │                                                                             │
/// │  This provides "session affinity" (sticky sessions) without needing        │
/// │  a session store, because the mapping is deterministic.                    │
/// │                                                                             │
/// │  Pros:                                                                      │
/// │  ✓ Session persistence without external session store                      │
/// │  ✓ No need for distributed session management                             │
/// │  ✓ Deterministic — easy to predict and debug                              │
/// │  ✓ Works well with local caches (same user hits same cache)               │
/// │                                                                             │
/// │  Cons:                                                                      │
/// │  ✗ Uneven distribution if many clients share IPs (NAT, corporate proxy)   │
/// │  ✗ Server addition/removal remaps most clients (unlike consistent hashing) │
/// │  ✗ Cannot account for server health or load                               │
/// │  ✗ IPv6 provides more entropy but the same fundamental limitations        │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - ASP.NET Core session middleware can use IP-based affinity               │
/// │  - Azure Application Gateway supports cookie-based affinity (similar)      │
/// │  - YARP supports SessionAffinity with hash-based provider                  │
/// │  - SignalR uses sticky sessions for WebSocket connections                  │
/// │  - IIS ARR (Application Request Routing) supports client affinity          │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class IpHashBalancer
{
    private readonly List<string> _servers;

    public IpHashBalancer(IEnumerable<string> servers)
    {
        _servers = new List<string>(servers);
    }

    /// <summary>
    /// Maps a client IP to a server using MD5 hash.
    /// The same IP will always return the same server (as long as server list is unchanged).
    /// </summary>
    public string GetServer(string clientIp)
    {
        byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(clientIp));
        // Convert first 4 bytes to a positive integer for modulo
        int hashValue = Math.Abs(BitConverter.ToInt32(hash, 0));
        int serverIndex = hashValue % _servers.Count;
        return _servers[serverIndex];
    }
}

// ═══════════════════════════════════════════════════════════════════════════════

public static class IpHashDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("        IP HASH LOAD BALANCER DEMO");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        var balancer = new IpHashBalancer(new[] { "Server1", "Server2", "Server3" });

        string[] clientIps = { "192.168.0.1", "192.168.0.2", "10.0.0.5", "172.16.0.100" };

        Console.WriteLine("  First pass:");
        foreach (var ip in clientIps)
        {
            Console.WriteLine($"    {ip,-18} → {balancer.GetServer(ip)}");
        }

        Console.WriteLine("\n  Second pass (same IPs → same servers):");
        foreach (var ip in clientIps)
        {
            Console.WriteLine($"    {ip,-18} → {balancer.GetServer(ip)}");
        }

        Console.WriteLine("\n💡 Notice: The same IP always maps to the same server.");
        Console.WriteLine("   This provides session affinity without an external session store.");
    }
}
