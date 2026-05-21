# Contributing

Thanks for wanting to contribute! Here's how to help make this the best system design resource for .NET developers.

## What We're Looking For

- **New C# implementations** — algorithms or data structures relevant to system design (circuit breaker, bloom filter, LRU cache, etc.)
- **README improvements** — better explanations, new .NET-specific context, fixing inaccuracies
- **New sections** — topics we haven't covered yet
- **Bug fixes** — typos, broken links, code issues

## Guidelines

### For Code Contributions

- Target **.NET 8+** with file-scoped namespaces
- Follow existing code style — check `.editorconfig`
- Include **XML documentation** explaining the algorithm, its tradeoffs, and .NET ecosystem usage
- Include a **Demo class** with a static `Run()` method showing the algorithm in action
- Add your demo to `Program.cs` menu
- Make sure `dotnet build` passes with zero warnings

### For README Contributions

- Keep the **.NET focus** — every concept should reference actual .NET libraries, tools, or patterns
- Keep the **casual, practical tone** — write like you're explaining to a colleague, not writing a textbook
- External links should point to reputable sources (official docs, well-known blogs, published papers)

## How to Submit

1. Fork the repo
2. Create a branch (`git checkout -b add-circuit-breaker-implementation`)
3. Make your changes
4. Run `dotnet build` to verify everything compiles
5. Submit a PR with a clear description of what you added/changed

## Code of Conduct

Be respectful, constructive, and focused on making the resource better for everyone.
