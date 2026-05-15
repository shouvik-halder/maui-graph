# MauiGraph

A CLI tool that analyzes a .NET MAUI solution and generates a structured knowledge graph report (`GRAPH_REPORT.md`). Maps project references, interfaces, implementations, and constructor dependencies. Optionally enriches the analysis with semantic summaries using the Anthropic API.

**Status:** Phase 1 ✓ Complete — CLI foundation and project scaffold ready.

## Building

```bash
dotnet build mauigraph.sln
```

## Running

```bash
# Display help
dotnet run --project src/MauiGraph -- --help

# Analyze current directory (looks for .sln in current dir)
dotnet run --project src/MauiGraph

# Analyze a specific solution directory
dotnet run --project src/MauiGraph -- --path /path/to/solution

# Skip LLM enrichment (static report only)
dotnet run --project src/MauiGraph -- --skip-llm
```

## Testing

```bash
dotnet test mauigraph.sln
```

## Options

- **`--path <DIR>`** — Path to the MAUI solution directory (default: current directory)
- **`--skip-llm`** — Skip LLM enrichment and generate a static report only

## Project Structure

```
src/MauiGraph/              Main CLI application
  ├── Program.cs           Entry point with System.CommandLine setup
  ├── Commands/             Command handlers
  ├── Analysis/             Roslyn-based code analysis
  ├── Graph/                Graph construction and clustering
  ├── Enrichment/           LLM enrichment (Anthropic API)
  ├── Reporting/            Markdown report generation
  └── Config/               Configuration management

tests/MauiGraph.Tests/     Unit tests
```

## Requirements

- .NET 8.0 SDK or later

## Design Goals

- Single self-contained executable (publish with self-contained flag)
- Zero external dependencies for distribution (raw HttpClient for API calls)
- Clear, structured knowledge graph output
- Optional semantic AI enrichment

## Copilot Integration

After running `mauigraph`, your `.github/copilot-instructions.md` is automatically updated.
GitHub Copilot loads this file into every chat session — giving it complete context of your
solution's architecture, interface registry, and DI wiring without any manual pasting.

**What Copilot gains:**
- Which interfaces exist and what implements them
- Full constructor dependency map (DI wiring)
- Project ownership of every type
- Detected architectural patterns and naming conventions

Re-run `mauigraph` whenever you add new interfaces, refactor projects, or change DI wiring.

## License

MIT

