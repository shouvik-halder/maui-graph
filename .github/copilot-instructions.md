<!-- Use this file to provide workspace-specific custom instructions to Copilot. For more details, visit https://code.visualstudio.com/docs/copilot/copilot-customization#_use-a-githubcopilotinstructionsmd-file -->

## Project: MauiGraph

Analyze a .NET MAUI solution and produce a structured knowledge graph (`GRAPH_REPORT.md`). Map project references, interfaces, implementations, and constructor dependencies with optional Anthropic API enrichment.

### Current Phase: Phase 5 ✓ COMPLETE

- [x] MarkdownReporter with 7 sections
- [x] Write GRAPH_REPORT.md to .mauigraph/
- [x] --skip-llm note at top of report
- [x] All 11 unit tests passing
- [x] Phase acceptance criteria met

### Next Phase: Phase 6 — LLM Enrichment (Anthropic API)

### Tech Stack
- .NET 8.0, C# 12, nullable enabled, implicit usings enabled
- Microsoft.Build.Locator + Roslyn CSharp syntax analysis
- QuikGraph for graph data structure
- Spectre.Console for terminal output
- System.CommandLine (beta4) for CLI parsing
- xUnit for tests

### Repository Structure
```
mauigraph/
├── .github/workflows/
├── src/MauiGraph/
│   ├── Program.cs
│   ├── Commands/RunCommand.cs
│   ├── Analysis/
│   │   ├── SolutionLoader.cs
│   │   ├── RoslynExtractor.cs
│   │   └── ProjectReferenceParser.cs
│   ├── Graph/Models/
│   │   ├── TypeNode.cs
│   │   ├── RelationshipEdge.cs
│   │   └── (SolutionGraph.cs - Phase 4)
│   ├── Enrichment/
│   ├── Reporting/
│   └── Config/ConfigManager.cs
├── tests/MauiGraph.Tests/
├── mauigraph.sln
└── README.md
```
