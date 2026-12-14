---
name: shaderlyn-custom-rule
description: Use when creating or modifying custom rules (C# analyzers) for Shaderlyn (a shader static analysis tool). Always read before writing code whenever asked to add a shader inspection rule, add new diagnostics to Shaderlyn, or write a DiagnosticAnalyzer / ShaderRuleAnalyzer.
---

# Creating a Shaderlyn Custom Rule

Shaderlyn rules are C# classes that inspect the syntax tree (AST) and semantic model.
Skipping this workflow leads to re-implementing built-in rules or writing brittle string-matching rules.
Follow these steps in order.

## 1. Check built-in rules first

Before writing any code, check whether the requested check already exists.

1. Run `shaderlyn --list-rules` and review the IDs, default severities, and descriptions.
2. If something looks close, read its rule documentation (`https://github.com/OmojiP/shaderlyn/blob/main/docs/en/rules/<ID>.md`).
   It documents exactly what the rule reports and what it intentionally skips.
3. Share your findings with the user before implementing:
   - **Already covered**: Do not implement a new rule. If only the severity needs to change, configure `rules:` in `.shaderlyn.yaml`
     (`CF0310: warning`, or regexes like `/SL.*/: error`).
   - **Partially covered**: Explain what the built-in rule covers and what the custom rule would add, then confirm with the user.
   - **Not covered**: Proceed to step 2.

Never use built-in rule prefixes (`CF`, `HL`, `SL`, `UN`, `URP`, `UE`, `TOOL`) for custom rules.
Agree on a project-specific prefix (uppercase letters + 4 digits, such as `MY0001`) with the user before starting.

## 2. Decide what API to inspect (never inspect raw strings)

**Never inspect source text with regexes, `Contains`, `IndexOf`, or `Split`.**
String searches cannot distinguish comments, string literals, macro expansions, included files, or inactive `#if` branches, causing both false positives and false negatives.
Always use one of the following APIs:

| What you want to inspect | API to use |
| --- | --- |
| HLSL statements, expressions, declarations | `RegisterNodeAction<TNode>` on `ShaderRuleAnalyzer` (`InvocationExpressionSyntax`, `TypeSyntax`, etc.) |
| ShaderLab (`Properties`, `Tags`, `Pass`) | `RegisterNodeAction<PassSyntax>` etc. on `DiagnosticAnalyzer` |
| Macros (expanded away before AST construction) | Tokens in `ShaderCompilation.CodeTokens` / `UserIncludeCodeTokens` (`Kind` and `Text`) |
| What an identifier refers to | `compilation.GetExpressionTypeBinder(program).ResolveName(identifier)` |
| Called function / overload | `ResolveCall` — only act on `Resolved` |
| Expression type | Evaluation result from `GetExpressionTypeBinder(program)` — do not `new` one yourself |
| Breaking down type names (`float3`, `Texture2D`) | `compilation.TypeSystem` (`ShaderTypeSystem`), `HlslTypeClassifier` |
| Literal values (`0x10`, `2u`) | `ShaderLiteral` — do not use `int.TryParse(token.Text)` |
| Array length | `TryGetArrayLength` |
| Whether a function is an intrinsic | `HlslIntrinsics` |
| Which configurations (`#pragma multi_compile`, etc.) a node exists in | `GetEffectiveCondition(node, program)`, `ConditionMap`, `TryEnumerateConfigurations` |
| Configurable thresholds and options | `c.Options.GetIntOption("MY0001", "maxValue", defaultValue: 64)` |

When unsure which syntax node type to register on, do not guess—run
`shaderlyn <shader> --inspect tree.html` (or ask the user to run it) to inspect the actual syntax tree.

## 3. Write the rule

Start by reading these pages (if you have the Shaderlyn repository locally, read the same files under `docs/en/custom-rules/`):

- Step-by-step tutorial (project setup, descriptors, analyzers, tests, CLI integration):
  https://github.com/OmojiP/shaderlyn/blob/main/docs/en/custom-rules/tutorial.md
- Authoring principles and semantic model usage:
  https://github.com/OmojiP/shaderlyn/blob/main/docs/en/custom-rules/guide.md
- Copy-and-adapt cookbook examples (banned functions, banned macros, per-configuration limits, overloads, ShaderLab tags):
  https://github.com/OmojiP/shaderlyn/blob/main/docs/en/custom-rules/cookbook.md
- Public types and members reference:
  https://github.com/OmojiP/shaderlyn/blob/main/docs/en/custom-rules/api-reference.md

If a cookbook example is close, base your implementation on it.

Rules to follow:

- Include every reported `DiagnosticDescriptor` in `SupportedDiagnostics` (missing entries trigger `TOOL0005`).
- Match the number of `{0}` placeholders in the message format to the arguments passed (mismatches trigger `TOOL0006`).
- Do not store mutable state in analyzer fields. Analyzer instances are shared across all files and executed concurrently.
  For per-file aggregation, create local variables inside `RegisterAnalysisStartAction`.
- Do not report when uncertain. Rules with false positives cause teams to disable the whole tool:
  - If `GetModel<ShaderCompilation>()` is `null` or `HasCompleteDependencies` is `false`, do not report diagnostics based on absence.
  - Never report on `IsMissing` tokens (synthesized during syntax error recovery).
  - Never report based on `ResolveName` returning `Undecidable` or `ResolveCall` returning `Ambiguous` / `Unknown`.
- Rules that count or sum must count per configuration (`TryEnumerateConfigurations`), never across a merged tree containing both branches.
- Use `ReportWhen` for diagnostics conditioned on symbol configurations. Do not manually intersect conditions, filter impossible or `#error`-reaching configurations, or merge duplicate locations.
  Use `NodeActionOptions.When` to inspect nodes only under a condition, and `ReachableFromEntryPoints` to restrict to functions reachable from entry points.
- Use `EnumerateCallees` to walk call graphs, `TryGetIdentifierUndeclaredCondition` for configurations where a global variable is undeclared, and `GetTypesByConfiguration` for per-configuration types.
- Report diagnostics on the offending token only—do not underline an entire statement or node.

## 4. Write tests and verify

Write unit tests using `ShaderRuleVerifier` from `Shaderlyn.Testing` (see the "Writing tests" section of the tutorial).
Always cover all three categories:

- Invalid code that should be reported.
- Similar valid code that must not be reported (inside comments or strings, similarly named functions, inactive `#if` branches).
- Conditional code with `#pragma multi_compile` (or similar) where the problem occurs only in certain configurations (verify conditional reporting or non-reporting).

Once tests pass, run the CLI on the user's real shaders to verify there are no false positives.
