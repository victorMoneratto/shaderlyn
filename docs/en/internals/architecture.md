# Analysis Pipeline

[日本語](../../internals/architecture.md) | English

This page traces how Shaderlyn processes a `.shader` or `.compute` file through to returning diagnostics, covering both the CLI and language server paths.

## Contents

- [Analysis Pipeline](#analysis-pipeline)
  - [Contents](#contents)
  - [1. Overview](#1-overview)
  - [2. From CLI to diagnostics](#2-from-cli-to-diagnostics)
  - [3. From editor to diagnostics](#3-from-editor-to-diagnostics)
  - [4. Lexing and parsing](#4-lexing-and-parsing)
  - [5. Building the semantic model](#5-building-the-semantic-model)
  - [6. Running rules](#6-running-rules)
  - [7. Tracing through the code](#7-tracing-through-the-code)
  - [Related](#related)

---

## 1. Overview

Because a `.shader` file embeds HLSL program blocks inside ShaderLab, analyzing the ShaderLab syntax tree alone is not enough.
Both the CLI and the language server go through the same `AnalysisRunner` and follow the same analysis pipeline; only the entry point and how results are emitted differ.

```mermaid
flowchart TD
  Input[File or in-memory editor text] --> Entry[CLI / Language Server]
  Entry --> Text[SourceText]
  Text --> Lab[ShaderLab lexer / parser]
  Lab --> Tree[ShaderLab AST and syntax diagnostics]
  Tree --> Compilation[ShaderCompilation]
  Text --> Preprocess[HLSL preprocess: define / include / conditions]
  Preprocess --> Hlsl[HLSL lexer / parser]
  Hlsl --> Compilation
  Compilation --> Target[AnalysisTarget]
  Tree --> Target
  Target --> Driver[AnalyzerDriver]
  Driver --> Diagnostics[Validate, suppress, and collect via DiagnosticCollector]
  Diagnostics --> Output[CLI reporter / LSP publishDiagnostics]
```

---

## 2. From CLI to diagnostics

1. The executable entry point [Shaderlyn.Cli.App/Program.cs](../../../src/Shaderlyn.Cli.App/Program.cs) passes the built-in analyzers to `Program.RunAsync`, and [Program.cs](../../../src/Shaderlyn.Cli/Program.cs) prepares CLI arguments, target files, configuration, and the semantic analysis environment.
   Custom CLIs with user-defined rules call the same `Program.RunAsync`.
2. [AnalysisRunner.cs](../../../src/Shaderlyn.Cli/AnalysisRunner.cs) loads each file as a `SourceText` and hands it to the environment selected by `environment` in the configuration file ([Environments](../../../src/Shaderlyn.Cli/Environments/)).
   The environment splits the file into compilation units. Unity determines this by file extension: `.shader` is treated as ShaderLab, and `.compute` or HLSL files are treated as HLSL.
   Plain HLSL and Unreal produce one unit per matching entry in `units:` from the configuration file, or treat the entire file as a single unit if nothing matches.
3. Lexing and parsing run ([Section 4](#4-lexing-and-parsing)).
4. The semantic model `ShaderCompilation` is constructed ([Section 5](#5-building-the-semantic-model)).
5. Rules execute and diagnostics are collected ([Section 6](#6-running-rules)).
6. Diagnostics from user-written included headers are produced for each shader that includes them, so identical diagnostics at the same location are deduplicated (`AnalysisRunner.RunAsync`).
7. Results are written through the text / JSON / SARIF / GitHub reporter (`src/Shaderlyn.Cli/Reporting`). When `--cache` is enabled, unchanged files skip steps 2 to 5 and reuse the previous results.

---

## 3. From editor to diagnostics

1. The executable entry point [Shaderlyn.LanguageServer.App/Program.cs](../../../src/Shaderlyn.LanguageServer.App/Program.cs) connects standard I/O and starts [ShaderLanguageServer](../../../src/Shaderlyn.LanguageServer/ShaderLanguageServer.cs).
2. `ShaderLanguageServer` receives `textDocument/didOpen`, `didChange`, and `didSave` notifications (`OnDidOpenAsync`, etc.) and keeps unsaved buffer contents in [OpenDocument](../../../src/Shaderlyn.LanguageServer/OpenDocument.cs). This allows analyzing unsaved edits.
3. `PublishAsync` starts analysis on a background thread and cancels any older analysis for the same document. Analysis depth (`AnalysisDepth`) has two levels:

   | Trigger | Depth | Work performed |
   | --- | --- | --- |
   | On open / save | `Full` | Resolves `#include` directives, builds the semantic model, and runs all rules |
   | On each edit | `Syntax` | Runs checks that only require the ShaderLab syntax tree |

4. [AnalysisSession](../../../src/Shaderlyn.LanguageServer/AnalysisSession.cs) builds a `SemanticsOptions` incorporating workspace settings and any user-selected condition symbols, then calls `AnalysisRunner.Analyze`. From there the pipeline is identical to the CLI.
5. Collected diagnostics are grouped per file and sent via `textDocument/publishDiagnostics` (`PublishAnalysisAsync`).
   Diagnostics in user-written included headers are published to the header's URI, merged across all open shaders that include that header.
   Header diagnostics are only updated during `Full` analysis. Inactive branch ranges are sent separately via `PublishInactiveRegionsAsync`.

---

## 4. Lexing and parsing

- **ShaderLab:** [ShaderLabSyntaxTree](../../../src/Shaderlyn.ShaderLab/ShaderLabSyntaxTree.cs) runs [ShaderLabLexer](../../../src/Shaderlyn.ShaderLab/Parsing/ShaderLabLexer.cs) and [ShaderLabParser](../../../src/Shaderlyn.ShaderLab/Parsing/ShaderLabParser.cs) to produce tokens, the syntax tree (`ShaderLabCompilationUnitSyntax`), and syntax diagnostics.
- **HLSL:** First, the preprocessor ([ShaderPreprocessor](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessor.cs), shared with the lexer across C-family languages in `Shaderlyn.CFamily`) handles macro definitions, `#include`, and conditional compilation. Then [HlslParser](../../../src/Shaderlyn.Hlsl/Parsing/HlslParser.cs) builds a `CompilationUnitSyntax` and syntax diagnostics from the expanded token stream. The shared parser ([ShaderParser](../../../src/Shaderlyn.CFamily/Parsing/ShaderParser.cs)) and expression/statement/declaration nodes are shared across C-family languages, while `HlslParser` handles HLSL-specific constructs (built-in types, `cbuffer`, etc.) and syntax availability differences across compilers and HLSL versions.
  HLSL embedded inside `.shader` files is not extracted into substrings; it is parsed over a copy of the text with ShaderLab sections masked out with whitespace.
- **Included headers:** For speed, function bodies in Unity and external package headers are not parsed into syntax trees.
  User-written included headers (files for which `SemanticsOptions.IsUserInclude` returns true) have their function bodies parsed into syntax trees as well.
- **Error recovery:** Both parsers recover without throwing exceptions. Unparseable spans are wrapped into `SkippedTokens` or `Incomplete` nodes with diagnostics attached at their locations. Because a syntax tree is still returned for broken input, checks on the rest of the file can continue.

---

## 5. Building the semantic model

[ShaderCompilationBuilder](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) preprocesses and parses HLSL for each compilation unit and builds a [ShaderCompilation](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs).
Construction is separated into its own type because `ShaderCompilation` serves as the query surface for rules and does not need to carry build logic.

- The entry point is `ShaderCompilation.Create(text, units, codeText, environment, source, semantics)`.
  For Unity, `Create` (ShaderLab) and `CreateForHlsl` (standalone HLSL) on [UnityCompilation](../../../src/Shaderlyn.Unity/UnityCompilation.cs) extract units and call it.
- Environment-specific conventions (configuration axes, entry points, predefined macros, generated includes) are obtained through [IShaderEnvironment](../../../src/Shaderlyn.Semantics/Environments/IShaderEnvironment.cs).
  The builder itself contains no environment-specific rules ([Design decisions: Environments](design-decisions.md#environments)).
- Unity header resolution is handled by the include resolver passed in `SemanticsOptions`.
  Whether an included file belongs to the user is decided by `SemanticsOptions.IsUserInclude`, which the CLI and language server construct via `SemanticsSetup.CreateUserIncludePredicate`
  (anything outside the project's `Library` directory and Unity Editor bundled files).
- Code split by `#ifdef` has both branches placed in the default configuration tree; regions that cannot be represented in a single tree are expanded separately as symbol-enabled configurations (`SymbolVariants`) ([Conditional compilation](../guide/conditional-compilation.md)).
- The list of all included files is recorded in `AllIncludePaths`, which `AnalysisRunner` uses as part of its cache key.
- `ShaderCompilation.CreateAnalysisTarget()` bundles the syntax trees and semantic model into an `AnalysisTarget` for rule execution. When semantic analysis is skipped, the target contains only the ShaderLab syntax tree, and rules requiring a semantic model report nothing.

Detailed symbol handling is documented in the appendix of [Conditional compilation](../guide/conditional-compilation.md#appendix-implementation-details).

---

## 6. Running rules

[AnalyzerDriver](../../../src/Shaderlyn.Core/Analysis/AnalyzerDriver.cs) executes the actions registered by each [DiagnosticAnalyzer](../../../src/Shaderlyn.Core/Analysis/DiagnosticAnalyzer.cs).
Analyzers register interest in syntax nodes or semantic models (the same pattern as Roslyn). Built-in rules are listed statically in `BuiltInAnalyzers.All`.

[DiagnosticCollector](../../../src/Shaderlyn.Core/Analysis/DiagnosticCollector.cs) verifies that each diagnostic belongs to a declared rule (`TOOL0005`), checks format argument counts (`TOOL0006`), applies severity overrides, and filters suppression comments before collecting diagnostics.
If a rule throws an exception, `AnalyzerDriver` aborts only that rule and reports `TOOL0001` without halting the rest of the analysis.

Whether a diagnostic may be reported is determined by `ShaderCompilation.IsReportable`. It allows code in the primary file and user-written included headers, while filtering out Unity and external package headers. Header code is analyzed in the context of the including shader (previously declared names and symbol configurations).

---

## 7. Tracing through the code

1. **Pick an entry point:** Start at `Program.RunAsync` for the CLI, or `ShaderLanguageServer.OnDidOpenAsync` for the editor.
2. **Follow to `AnalysisRunner.Analyze`:** The language server goes through `PublishAsync` → `AnalysisSession.Analyze`.
3. **Inspect parsing:** Look at `ParseCompilationUnit` in `ShaderLabParser` / `HlslParser` to see how errors are reported and recovered.
4. **Inspect rules:** Check `Initialize` on subclasses of `DiagnosticAnalyzer` to see which nodes they register on.
5. **Check against real input:** Pass `--inspect` to the CLI to view the syntax tree, tokens, and expression types in a single HTML file ([CLI usage, Section 9](../guide/cli-usage.md#9-inspecting-analysis)).

---

## Related

- [Conditional compilation](../guide/conditional-compilation.md) — implementation details in the appendix
- [Design decisions](design-decisions.md)
