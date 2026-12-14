# Design Decisions

[日本語](../../internals/design-decisions.md) | English

This page explains the rationale behind the current implementation where it cannot be inferred from the code alone.
Rejected alternatives are recorded so the same proposals do not have to be revisited repeatedly.

Details on conditional compilation are in [Conditional compilation](../guide/conditional-compilation.md).

## Contents

- [Do not report when uncertain](#do-not-report-when-uncertain)
- [Distribution and extensibility](#distribution-and-extensibility)
- [Syntax trees](#syntax-trees)
- [HLSL analysis units](#hlsl-analysis-units)
- [Environments](#environments)
- [Conditional compilation](#conditional-compilation)
- [Types and names](#types-and-names)
- [User-written headers](#user-written-headers)
- [Performance](#performance)
- [Editors](#editors)
- [Decisions not to implement](#decisions-not-to-implement)
- [Open issues](#open-issues)

---

## Do not report when uncertain

Every rule follows this principle:

1. When knowledge is incomplete, rules based on "something does not exist" report nothing.
2. When a check is skipped, report the fact that it was skipped (`CF0101` / `CF0102` / `CF0103`).
3. When basic prerequisites for analysis are missing, do not silently skip—report an error (e.g., `TOOL0004` when not a single include can be resolved).

A rule that produces false positives erodes trust in the entire tool.
On the other hand, silently skipping checks misleads users into thinking "no diagnostics = no problems", which delays discovering bugs even more than false positives do.

Rules are never guessed; they are verified against the actual output of FXC, DXC, and Unity.

## Distribution and extensibility

- **Distribute the CLI as a single Native AOT binary.** For GitHub Actions runs on every PR, zero runtime installation and fast startup matter greatly.
  `IsAotCompatible` and `TreatWarningsAsErrors` are enabled across all projects so reflection-dependent code fails at build time.
- **Register built-in rules statically in `BuiltInAnalyzers.All`.** Under AOT, assemblies cannot be scanned dynamically to discover analyzers. Missing registrations are caught by a reflection-based unit test.
- **Write custom rules in C# and build your own CLI.** AOT cannot dynamically load plugin DLLs.
  There is no path for authoring rules inside the configuration file: every added capability would expand the syntax, parser, and docs until we ended up with a poor programming language embedded in YAML.
- **Write a minimal YAML parser in-house.** General-purpose libraries rely on reflection and silently ignore unknown keys.
  An in-house parser can report misspelled keys, tab indentation, and duplicate keys. Anchors, multi-document streams, and multiline scalars are intentionally unsupported.
- **Write the language server's JSON-RPC layer in-house.** Same reason as YAML, avoiding unnecessary dependencies.

## Syntax trees

- **Do not use red/green trees.** Use a single-layer tree where each node directly holds its span and parent.
  The benefits of red/green trees (incremental reparsing and node sharing) do not pay off here because macro expansion dominates runtime and shaders fit within a few thousand lines.
  Much of the codebase relies on each node having a unique parent (`ConditionMap`, `LocalScopes`, hover, etc.).
- **Delimit ShaderLab command arguments by line breaks and known command names.** Do not maintain an arity table per command.
  Treating a new command absent from the table as a syntax error would falsely flag valid shaders as broken.
  To handle single-line forms like `Pass { Cull Off ZWrite Off }`, only the list of command names (`ShaderLabParser.CommandNames`) acts as a delimiter.
  Names that can appear as argument values to other commands must never be added to that list.

## HLSL analysis units

- **Build HLSL trees from tokens after macro expansion and `#include` resolution.** Without macro expansion, code like `TEXTURE2D(_BaseMap);` is not even syntactically valid.
  Because original text cannot be reconstructed from expanded tokens, diagnostic locations are computed via `ShaderSyntaxNode.GetLocation()`.
- **Evaluate environment conditions (`SHADER_API_*`, `UNITY_VERSION`) along a single path.** These are fixed by the build target, not chosen by the shader author. Expanding both branches barely finds any additional fixable bugs.
- **Do not slice out embedded HLSL; parse a same-length copy with non-HLSL spans blanked with spaces.**
  This eliminates position remapping and preserves `HLSLINCLUDE` insertion order naturally. Each `HLSLPROGRAM` becomes one analysis unit.
- **Reproduce what Unity injects per block.** This includes `SHADER_TARGET` derived from `#pragma target`, headers implicitly included by `CGPROGRAM`, and headers included by surface shaders. Implicit headers are injected only when all of them are found.
- **Treat standalone HLSL files (`.compute`, `.hlsl`, etc.) as a single `HLSLPROGRAM` covering the whole file.**
  The ShaderLab tree is parsed from an all-blank copy so standalone files follow the exact same pipeline as embedded HLSL. Maintaining a separate code path for standalone files invites checks to be missed on that path.
- **Do not pick up `.hlsl`, `.cginc`, or `.hlslinc` during folder discovery.** A project directory also contains Unity's own headers. Standalone HLSL files are analyzed only when explicitly specified.
- **Create one analysis unit per kernel in `.compute` files.** Definitions from `#pragma kernel K NAME=VALUE` apply only to that kernel.
  Because all units start at the same text offset, rules that aggregate declarations distinguish units by `(position, kernelName)` (`AnalyzedProgram.BlockKey`).

## Environments

- **Keep differences between environments (Unity, plain HLSL, Unreal, custom engines) in the upper layers only.** Lexing, preprocessing (`Shaderlyn.CFamily`), parsing (`Shaderlyn.Hlsl`), semantic analysis, and rules (`Shaderlyn.Semantics` / `Shaderlyn.Rules`) contain no environment-specific logic and instead query `IShaderEnvironment`
  (configuration space, entry points, predefined macros, symbol-like names, generated includes).
  Unity's `#pragma multi_compile`, `symbols:` in config files, and a custom engine's `#pragma variant` all map to the same `VariantSpace`.
- **Ship a single unified CLI.** Per-environment differences are mostly code and tables and barely increase binary size. Splitting would multiply distributions, VS Code extensions, and GitHub Actions by the number of environments.
  Custom engines are added by passing a `HostEnvironment` to a custom host, just like custom rules (AOT cannot load plugins).
- **Reduce valued symbols (`QUALITY ∈ {0, 1, 2}`) to an "exactly one" group of boolean atoms (`QUALITY==2`).**
  This reuses the condition algebra (`SymbolCondition`) and constraint solver (`SymbolConstraints`) unchanged, formatting them back as `QUALITY == 2` for display.
  Embedding integer ranges directly into the algebra was rejected because it would require rewriting all simplification and constraint checks.
- **Declare configuration axes in the config file rather than parsing engine C++.** Extracting Unreal's `SHADER_PERMUTATION_*` macros would require a C++ parser, and macro-constructed declarations still could not be parsed reliably.
- **Do not treat unresolved build-time generated includes (like Unreal's `/Engine/Generated/...`) as errors.**
  Because their contents (uniform buffer declarations) are unknown, checks relying on "not declared" are suppressed (reported as `UE0001` / `UE0002` in Unreal, `CF0101` elsewhere), while checks that do not require the included content (such as type checking) still run.
  Pretending they resolve to empty files would falsely report `View.PreExposure` and similar symbols as undeclared.
- **Do not split rule IDs per environment.** `CF0301` (missing entry point) is a generic rule driven by the entry points supplied by the environment, keeping the Unity wording intact.
  Unity-only rules (`SL`, `URP`, `UN0301`) live in `Shaderlyn.Unity` and become no-ops when Unity metadata (`compilation.GetUnity()`) is absent.
- **Room for non-HLSL languages (such as Godot):** Any language that produces an `AnalysisTarget` automatically gets the rest of the CLI (file discovery, suppression, baselines, reporters, caching).
  Language-specific analyzers are obtained from a single hook `HostEnvironment.CreateAnalysisEnvironment` (currently internal), exercised by tests with a synthetic language (`NonHlslLanguageTests`).
  Adding Godot requires lexing, preprocessing, parsing, types, rules, and making this hook public.
  Presence conditions (`ConditionMapBuilder` and condition hoisting) are coupled to HLSL tokens and must be either rebuilt or generalized.
  The rule ID prefix `GD` is reserved for Godot.

## Conditional compilation

See [Conditional compilation](../guide/conditional-compilation.md) for full details. Key decisions:

- **Never enumerate all combinations.** URP's `Lit.shader` declares 42 keywords, which would be $2^{42}$ combinations.
- **Keep both branches of keyword `#if` blocks in a single tree and attach presence conditions to nodes.**
  Building a separate tree per configuration would expand identical headers once per configuration and prevent cross-configuration checks (such as a call condition not covered by a declaration condition).
- **Conditions apply only to whether a node exists.** A single node does not vary its internal contents per configuration.
  Macros whose definitions depend on conditions are handled by duplicating the statement that uses them once per definition (condition hoisting).
  Because the parser builds one tree without knowing about conditions, merged regions are restricted to complete statements and declarations.
- **Expand separate symbol-enabled configurations only for regions that cannot be merged.** Keywords not inspected by any condition cannot change the code and are not expanded.
- **When in doubt, fall back to not merging.** Merging erroneously corrupts the syntax tree and breaks every downstream check.
- **Represent unexpressible conditions as `Unknown`.** Approximating them with a similar condition leads to false "does not exist in this configuration" diagnostics.
- **Cap expanded configurations (default 8).** We trade completeness for runtime rather than risking false positives, while letting users raise the cap via `--max-symbol-variants`. Truncated variants are reported with `CF0102`.
- **Combine mutually independent keywords into a single expansion.** After expanding, verify that the result matches expanding each keyword individually; if not, re-expand one by one.
- **Treat a `shader_feature` line without `_` as also allowing the "none enabled" configuration.** Unity's documentation is ambiguous here, so we err on the side of configurations that may exist in practice.
- **Built-in keyword sets such as `multi_compile_fog` are tabulated from the Unity manual** (`ShaderSymbols.BuiltInSets`).

## Types and names

- **Return "unknown" when a type cannot be determined.** Guessing a type causes valid shaders to be flagged as errors. Rules do not report when given an unknown type.
- **Compute types from the syntax tree.** Trying to infer expression types directly from token streams only produces a degraded duplicate of the parser.
- **Distinguish two kinds of "unknown".** Cases where rules are inherently unspecified (`real`, `fixed`, `min16float` — design limitations) are kept distinct from intrinsics not yet in the table (unimplemented), rather than lumping both into "unsupported".
- **Avoid selecting a specific overload if unnecessary.** Call errors are only reported when no candidate overload accepts the given arguments.
- **Resolve names inside functions by walking outward brace block by brace block from the use site** (`LocalScopes`, `ExpressionTypeBinder.ResolveName`).
  Declaring temporary variables with different types in separate branches is common; flattening a function into a single symbol table breaks type checking.
  Declaration order is compared by statement order rather than source character offset, because a macro can expand to both a declaration and its use at the same source offset.
- **Let `for`-initializer variables leak into the enclosing block, matching FXC.** DXC's `-HV 2021` scopes them to the loop, but code that compiles in Unity is our baseline.
- **Centralize name resolution in one place.** If individual rules resolved names differently, one rule might treat an identifier as a local variable while another treats it as a global.

## User-written headers

Among files pulled in via `#include`, everything except Unity and external package headers is treated as user code and eligible for diagnostics.

- **Detect what cannot be modified.** Unmodifiable headers live exclusively under the project's `Library` directory or inside the Unity Editor installation.
  Enumerating "modifiable" locations instead would miss places like local packages referenced via `file:`.
- **Analyze headers in the context of the including shader.** Analyzing a header in isolation falsely reports names declared earlier by the includer as undeclared and cannot know which symbol configurations actually exist.
- **Deduplicate identical diagnostics in the same header across multiple including shaders.**
- **Do not run shader-level declaration checks (`CF0201` / `CF0202` / `CF0102` / `CF0103`) on headers.**
  Flagging a header based on one shader's declarations produces false positives for other shaders.

Previously, all included headers were excluded from reporting because only unmodifiable headers like `UnityCG.cginc` were considered and user-written shared headers were overlooked (test fixtures only mocked Unity headers).
Whenever you rely on an assumption like "header = unmodifiable", add a test case that breaks that assumption.

## Performance

- **Measure before changing.** Use `--timings` to inspect per-stage CPU time and keep only changes that measurably improve performance. Always verify that diagnostics remain identical before merging.
- **Benchmark by running the CLI directly.** Running under `dotnet test` alters parallelism. Run the same input twice and compare results (cache bugs surface as nondeterminism).
- **Skip parsing function bodies in Unity and external package headers.** Rules only need their signatures and declarations, and no diagnostics can be reported inside them anyway.
- **Reuse include expansion results by matching the state of the names referenced during expansion.** Referenced names are tracked automatically by the table type; logging accesses manually at each call site would eventually miss a site and reuse stale results.
- **Include the contents of all included files in the cross-run cache key (`--cache`).** Hash the raw config file contents rather than picking individual fields, so newly added config fields are never forgotten.
- **Enable Server GC for the CLI and language server.** Allocation volume is high, and Workstation GC becomes a bottleneck.

## Editors

- **Split analysis into two stages.** Run ShaderLab-only checks on every keystroke (a few ms), and full semantic analysis on open and save (hundreds of ms, proportional to the number of Passes).
- **Discard previous semantic diagnostics when publishing stage-1 results.** Diagnostics shifted to wrong lines after edits are worse than temporarily clearing them.
- **Use a specific keyword configuration for display only when the user selects one.** By default, only dim regions that are inactive in every configuration.
  Pre-selecting a configuration makes shipped code look dead. Only valid configurations may be chosen (one per `#pragma` line; lines without `_` cannot be empty).
- **Never apply the display configuration to diagnostics.** Doing so would analyze impossible combinations.
- **Communicate editor differences through LSP initialization options.** The server never branches on editor names.
  Rider sends `languageFeatures: false` (diagnostics and code actions only), and Visual Studio sends `hoverCodeBlocks: false` (render hover code inline).
  Hover and completion documentation falls back to plain text when the editor does not advertise `markdown` in `contentFormat` / `documentationFormat`.
- **Build the Visual Studio extension on VSSDK's `ILanguageClient`.** The newer `VisualStudio.Extensibility` `LanguageServerProvider` was rejected:
  in Visual Studio 2022, when a shader tab is restored at startup, the IDE attempts to acquire the language server provider before the extension service finishes registering, permanently breaking hover, code actions (and sometimes diagnostics) for that session with no workaround available from the extension side.
- **Report diagnostics on HLSL Tools files as well.** Register a language-server base content type on HLSL Tools' `HLSL` content type from the extension and attach a client that provides diagnostics and code actions only. Rebinding the file extension to Shaderlyn's own content type would break HLSL Tools' completion and syntax highlighting.
- **Provide only diagnostics and code actions in Rider.** Rider already ships native Unity ShaderLab and HLSL support, so adding Shaderlyn's hover and completion would produce duplicates at the same location.
- **Allow specifying the language server executable only in per-user editor settings.** Never allow it in `.shaderlyn.yaml`.
  Allowing an executable path inside a repository file would enable arbitrary code execution simply by opening a repository.

## Decisions not to implement

| Proposal | Reason for rejection |
| --- | --- |
| Loading plugin DLLs | Not supported under Native AOT |
| Writing rules in the config file | Every construct adds syntax and docs while still failing to express general predicates. Load external data from inside a C# rule instead |
| Arity table per ShaderLab command | Would report valid new commands missing from the table as syntax errors |
| Expanding every declared keyword one by one | Keywords never tested by any condition do not alter the code; `Lit.shader` alone would trigger 42 expansions |
| Discarding variants whose token stream matches the default configuration | Checking equality already requires preprocessing, so it would only save part of parsing |
| Merging keywords even when their diff locations overlap | One keyword can hide code that breaks when only another keyword is enabled |
| Storing a child list on every syntax node | Implemented and benchmarked; it was slower |
| `--changed-only` (analyzing only files in `git diff`) | Misses shaders affected by a modified header in a PR. `--cache` delivers the same speedup without false negatives |
| Caching hashes of macro definitions | Implemented and benchmarked; the difference was within measurement noise |
| Re-analyzing only the Pass touched by an edit | Reused results point at pre-edit offsets and easily introduce shifted diagnostics |

## Open issues

The following currently violate principle 2 of [Do not report when uncertain](#do-not-report-when-uncertain) by not reporting when checks are skipped:

- Locations where type-based checks were skipped because an expression's type was unknown (57 sites across 209 bundled Unity `.shader` files)
- Locations left undecided because per-configuration type assumptions exceeded 16
- Combinations not explicitly written together in conditions (separate `#ifdef _A` and `#ifdef _B` enabled simultaneously)
- Shaders containing only `HLSLINCLUDE` (zero analysis units)

Other unaddressed items:

- Macro redefinitions with different bodies inside user headers are not reported (conditional definition tracking currently covers only the file being analyzed)
- Opening a header standalone in VS Code provides no including-shader context
- Declarations from the same header are instantiated once per Pass; sharing nodes would break the single-parent invariant
