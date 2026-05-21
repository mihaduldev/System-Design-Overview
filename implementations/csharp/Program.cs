using SystemDesign.ConsistentHashing;
using SystemDesign.LoadBalancing;
using SystemDesign.RateLimiting;

Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
Console.WriteLine("║     System Design for .NET Developers — Demo Runner     ║");
Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
Console.WriteLine();
Console.WriteLine("  Select a demo to run:");
Console.WriteLine();
Console.WriteLine("  ── Consistent Hashing ──");
Console.WriteLine("   1. Consistent Hash Ring");
Console.WriteLine();
Console.WriteLine("  ── Load Balancing Algorithms ──");
Console.WriteLine("   2. Round Robin");
Console.WriteLine("   3. Weighted Round Robin");
Console.WriteLine("   4. IP Hash");
Console.WriteLine("   5. Least Connections");
Console.WriteLine("   6. Least Response Time");
Console.WriteLine();
Console.WriteLine("  ── Rate Limiting Algorithms ──");
Console.WriteLine("   7. Fixed Window Counter");
Console.WriteLine("   8. Sliding Window Log");
Console.WriteLine("   9. Sliding Window Counter");
Console.WriteLine("  10. Token Bucket");
Console.WriteLine("  11. Leaky Bucket");
Console.WriteLine();
Console.WriteLine("   0. Run ALL demos");
Console.WriteLine();
Console.Write("  Enter choice: ");

var input = Console.ReadLine()?.Trim();

if (!int.TryParse(input, out int choice))
{
    Console.WriteLine("  Invalid input.");
    return;
}

Console.WriteLine();

var demos = new Dictionary<int, (string Name, Action Run)>
{
    { 1,  ("Consistent Hash Ring",     ConsistentHashingDemo.Run) },
    { 2,  ("Round Robin",             RoundRobinDemo.Run) },
    { 3,  ("Weighted Round Robin",    WeightedRoundRobinDemo.Run) },
    { 4,  ("IP Hash",                 IpHashDemo.Run) },
    { 5,  ("Least Connections",       LeastConnectionsDemo.Run) },
    { 6,  ("Least Response Time",     LeastResponseTimeDemo.Run) },
    { 7,  ("Fixed Window Counter",    FixedWindowCounterDemo.Run) },
    { 8,  ("Sliding Window Log",      SlidingWindowLogDemo.Run) },
    { 9,  ("Sliding Window Counter",  SlidingWindowCounterDemo.Run) },
    { 10, ("Token Bucket",            TokenBucketDemo.Run) },
    { 11, ("Leaky Bucket",            LeakyBucketDemo.Run) },
};

if (choice == 0)
{
    foreach (var (key, demo) in demos)
    {
        demo.Run();
        Console.WriteLine();
    }
}
else if (demos.TryGetValue(choice, out var selected))
{
    selected.Run();
}
else
{
    Console.WriteLine("  Invalid choice.");
}
