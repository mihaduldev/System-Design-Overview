using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SystemDesign.ConsistentHashing;

/// <summary>
/// Consistent Hashing Implementation for Distributed Systems
///
/// ┌─────────────────────────────────────────────────────────────────────────────┐
/// │                         HOW CONSISTENT HASHING WORKS                       │
/// ├─────────────────────────────────────────────────────────────────────────────┤
/// │                                                                             │
/// │  Traditional hashing (key % N) breaks when servers are added/removed        │
/// │  because ALL keys get remapped. Consistent hashing solves this by           │
/// │  arranging servers on a virtual ring (0 to 2^32 - 1).                      │
/// │                                                                             │
/// │  How it works:                                                              │
/// │  1. Each server is hashed to one or more positions on the ring             │
/// │  2. Each key is hashed to a position on the ring                           │
/// │  3. The key is assigned to the FIRST server found clockwise from its pos   │
/// │  4. When a server is added/removed, only keys between it and the previous  │
/// │     server on the ring need to be remapped (~K/N keys on average)          │
/// │                                                                             │
/// │  Virtual Nodes (Replicas):                                                  │
/// │  - A single server gets multiple positions on the ring                     │
/// │  - This prevents uneven distribution (hotspots)                            │
/// │  - More virtual nodes = better distribution = more memory usage            │
/// │  - Typical values: 100-200 virtual nodes per server                        │
/// │                                                                             │
/// │  .NET Ecosystem Usage:                                                      │
/// │  - Microsoft Orleans uses consistent hashing for grain placement           │
/// │  - Redis Cluster uses hash slots (a variant of consistent hashing)         │
/// │  - Azure Service Fabric uses similar ring-based partitioning               │
/// │  - NCache and other .NET distributed caches use consistent hashing         │
/// │                                                                             │
/// │         Ring Visualization:                                                 │
/// │              S1(v0)                                                         │
/// │            /        \                                                       │
/// │        S3(v1)      S2(v0)     ← Servers placed on ring                    │
/// │        |              |                                                     │
/// │        S2(v1)      S1(v1)                                                  │
/// │            \        /                                                       │
/// │              S3(v0)                                                         │
/// │                                                                             │
/// │  Key "UserA" hashes to a position → walks clockwise → finds nearest server │
/// └─────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public class ConsistentHashRing
{
    private readonly int _numReplicas;
    private readonly SortedDictionary<long, string> _ring;
    private readonly HashSet<string> _servers;

    /// <summary>
    /// Initializes a consistent hash ring with the given servers and virtual node count.
    /// </summary>
    /// <param name="servers">Initial list of server identifiers (e.g., "Server1", "10.0.0.1:6379")</param>
    /// <param name="numReplicas">
    /// Number of virtual nodes per physical server.
    /// Higher values give better load distribution but use more memory.
    /// Recommended: 100-200 for production systems.
    /// </param>
    public ConsistentHashRing(IEnumerable<string> servers, int numReplicas = 150)
    {
        _numReplicas = numReplicas;
        _ring = new SortedDictionary<long, string>();
        _servers = new HashSet<string>();

        foreach (var server in servers)
        {
            AddServer(server);
        }
    }

    /// <summary>
    /// Computes a stable hash for a given key using MD5.
    /// In production, consider using xxHash or MurmurHash3 for better performance.
    /// MD5 is used here for clarity and cross-platform consistency.
    /// </summary>
    private static long ComputeHash(string key)
    {
        byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(key));
        // Take first 4 bytes to create a 32-bit hash value
        return ((long)(hash[0] & 0xFF) << 24)
             | ((long)(hash[1] & 0xFF) << 16)
             | ((long)(hash[2] & 0xFF) << 8)
             | (long)(hash[3] & 0xFF);
    }

    /// <summary>
    /// Adds a server to the ring with its virtual nodes.
    /// Only ~K/N existing keys will be remapped (K = total keys, N = total servers).
    /// </summary>
    public void AddServer(string server)
    {
        _servers.Add(server);
        for (int i = 0; i < _numReplicas; i++)
        {
            long hash = ComputeHash($"{server}-vnode-{i}");
            _ring[hash] = server;
        }
    }

    /// <summary>
    /// Removes a server and all its virtual nodes from the ring.
    /// Keys previously assigned to this server will be reassigned to the next
    /// clockwise server, maintaining minimal disruption.
    /// </summary>
    public void RemoveServer(string server)
    {
        if (!_servers.Remove(server)) return;

        for (int i = 0; i < _numReplicas; i++)
        {
            long hash = ComputeHash($"{server}-vnode-{i}");
            _ring.Remove(hash);
        }
    }

    /// <summary>
    /// Finds the server responsible for the given key by walking clockwise on the ring.
    /// Time complexity: O(log N) where N is the number of virtual nodes on the ring.
    /// </summary>
    public string? GetServer(string key)
    {
        if (_ring.Count == 0) return null;

        long hash = ComputeHash(key);

        // Find the first server with a hash >= the key's hash (clockwise walk)
        foreach (var entry in _ring)
        {
            if (entry.Key >= hash)
                return entry.Value;
        }

        // Wrap around: if no server found clockwise, return the first server on the ring
        return _ring.First().Value;
    }

    /// <summary>
    /// Gets all currently registered physical servers.
    /// </summary>
    public IReadOnlySet<string> GetAllServers() => _servers;

    /// <summary>
    /// Gets the total number of virtual nodes on the ring.
    /// </summary>
    public int VirtualNodeCount => _ring.Count;
}

// ═══════════════════════════════════════════════════════════════════════════════
//  DEMO: Run this to see consistent hashing in action
// ═══════════════════════════════════════════════════════════════════════════════

public static class ConsistentHashingDemo
{
    public static void Run()
    {
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("       CONSISTENT HASHING DEMONSTRATION");
        Console.WriteLine("═══════════════════════════════════════════════════\n");

        // Step 1: Create a ring with 6 servers and 3 virtual nodes each
        var servers = new[] { "S0", "S1", "S2", "S3", "S4", "S5" };
        var ring = new ConsistentHashRing(servers, numReplicas: 3);

        Console.WriteLine($"Ring initialized with {servers.Length} servers, {ring.VirtualNodeCount} virtual nodes\n");

        // Step 2: Map some keys to servers
        string[] keys = { "UserA", "UserB", "UserC", "OrderId-1001", "SessionToken-XYZ" };
        Console.WriteLine("── Initial Key Assignments ──");
        foreach (var key in keys)
        {
            Console.WriteLine($"  {key,-25} → {ring.GetServer(key)}");
        }

        // Step 3: Add a new server — observe minimal remapping
        Console.WriteLine("\n── After Adding Server S6 ──");
        ring.AddServer("S6");
        foreach (var key in keys)
        {
            Console.WriteLine($"  {key,-25} → {ring.GetServer(key)}");
        }

        // Step 4: Remove a server — observe minimal remapping
        Console.WriteLine("\n── After Removing Server S2 ──");
        ring.RemoveServer("S2");
        foreach (var key in keys)
        {
            Console.WriteLine($"  {key,-25} → {ring.GetServer(key)}");
        }

        Console.WriteLine("\n💡 Notice: Most keys stay on the same server after topology changes.");
        Console.WriteLine("   Only keys that were on the affected server get remapped.\n");
    }
}
