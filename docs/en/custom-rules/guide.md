# Custom Rule Writing Guide

[日本語](../../custom-rules/guide.md) | English

Read this page after getting your first rule running with [Writing Custom Rules](tutorial.md).
It covers rules that inspect ShaderLab, per-file aggregation, using the semantic model, passing external data, and principles for writing rules.

## Contents

- [1. Rules that inspect ShaderLab](#1-rules-that-inspect-shaderlab)
- [2. Per-file aggregation](#2-per-file-aggregation)
- [3. Using the semantic model](#3-using-the-semantic-model)
- [4. Passing external data](#4-passing-external-data)
  - [A single threshold only needs a configuration option](#a-single-threshold-only-needs-a-configuration-option)
- [5. Principles for writing rules](#5-principles-for-writing-rules)
  - [Do not reimplement language rules inside your analyzer](#do-not-reimplement-language-rules-inside-your-analyzer)

---

## 1. Rules that inspect ShaderLab

Rules that inspect `Properties`, `Tags`, or `Pass` structure inherit directly from `DiagnosticAnalyzer`.

```csharp
using System.Collections.Immutable;
using Shaderlyn.Core.Analysis;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.ShaderLab.Syntax;

public sealed class PassNeedsNameAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [MyRules.PassNeedsName];

    public override void Initialize(AnalysisContext context)
        => context.RegisterNodeAction<PassSyntax>(c =>
        {
            if (!HasName(c.Node))
            {
                c.ReportDiagnostic(MyRules.PassNeedsName);
            }
        });
}
```

`RegisterNodeAction` walks only the ShaderLab syntax tree.
Embedded HLSL is parsed into a separate syntax tree per code block only after macro expansion and `#include` resolution, so it cannot be reached from the ShaderLab tree.
When you need to inspect HLSL, use `ShaderRuleAnalyzer` from [Section 3](tutorial.md#3-write-the-rule).

---

## 2. Per-file aggregation

Use this pattern for rules that must collect information before deciding, such as "declared but never referenced".

```csharp
public override void Initialize(AnalysisContext context)
    => context.RegisterAnalysisStartAction(start =>
    {
        HashSet<string> declared = new(StringComparer.Ordinal);
        HashSet<string> used = new(StringComparer.Ordinal);

        start.RegisterNodeAction<PropertySyntax>(c => declared.Add(c.Node.Name));
        start.RegisterNodeAction<IdentifierExpressionSyntax>(c => used.Add(c.Node.Name));

        start.RegisterAnalysisEndAction(end =>
        {
            foreach (string name in declared.Except(used))
            {
                end.ReportDiagnostic(MyRules.Unused, ..., name);
            }
        });
    });
```

Never store mutable state in analyzer fields. A single analyzer instance is shared across all files and runs concurrently on multiple files, so data from other files would mix together.
Variables created inside `RegisterAnalysisStartAction` are scoped to a single file.

This follows the same idea as Roslyn's `RegisterCompilationStartAction` / `RegisterSymbolStartAction`, except with only one nesting level where the callback parameter type makes the scope clear.

---

## 3. Using the semantic model

When you need cross-layer information, such as matching `Properties` with uniforms, query the semantic model.
With `ShaderRuleAnalyzer`, it is available directly via `c.Compilation`.

```csharp
context.RegisterSyntaxTreeAction(c =>
{
    if (c.Unit.GetModel<ShaderCompilation>() is not { } compilation)
    {
        return;   // Semantic analysis did not run
    }

    ...
});
```

| `ShaderCompilation` | What you can retrieve |
| --- | --- |
| `Programs` | Analysis results per code block |
| `TryGetUniform(name, out _)` | Uniform declaration |
| `HasCompleteDependencies` | Whether all `#include` directives were resolved |
| `GetConditionMap()` | Which symbol configurations a node exists in |
| `EnumerateRuleNodes()` | Nodes to inspect: yields nodes from the default tree and each variant tree paired with their owning program |
| `GetEffectiveCondition(node, program)` | Condition under which the node exists, combined with the configuration used to analyze that tree |
| `TryEnumerateConfigurations(nodes, program, out _)` | Nodes present in each configuration; counting rules should use this |

Unity `Properties`, the ShaderLab syntax tree, and `Pass` blocks are retrieved via `compilation.GetUnity()` (`UnityShaderModel`) and `program.GetUnityBlock()` (`UnityProgramBlock`) from the `Shaderlyn.Unity` package. In non-Unity environments these return `null`, so return early when `null`.

```csharp
if (compilation.GetUnity() is not { } unity)
{
    return;   // Not a Unity environment
}

foreach (PropertySymbol property in unity.Properties)
{
    ...
}
```

When using `ShaderRuleAnalyzer`, the base class performs this traversal for you.
Nodes arrive from both the default tree and variant trees together with their context (`c.Program`).
Code at the same source location may be visited once per `Pass` and configuration, and identical diagnostics are deduplicated automatically.

**Rules that count or sum nodes must count per configuration.**
A merged tree contains both `#ifdef _A` and `#else` branches side by side. Counting directly across the tree produces totals that never occur in any single configuration
([API Reference](api-reference.md#count-per-configuration-in-counting-rules)).

To determine which variable an identifier refers to, do not look up declarations by name yourself; call
`c.Compilation.GetExpressionTypeBinder(c.Program).ResolveName(identifier)`.
It avoids confusing local variables with the same name in different functions and returns `Undecidable` when resolution is uncertain
([Rule API](api-reference.md#resolvename)).
Because a usage and its declaration can live in different configuration trees, never report an error solely because `ResolveName` returned `NotFound` in a single tree.

---

## 4. Passing external data

Data such as a list of banned function names can live outside your code. Shaderlyn imposes no file format.
Analyzers are ordinary C# classes, so pass the data via the constructor.

```csharp
public sealed class BannedFunctionAnalyzer(params string[] banned) : ShaderRuleAnalyzer
{
    private readonly ImmutableHashSet<string> _banned = [.. banned];
    ...
}
```

Load the file in your CLI and pass the data when constructing the analyzer:

```csharp
string[] banned = File.ReadAllLines("banned-functions.txt")
    .Select(line => line.Trim())
    .Where(line => line.Length > 0 && !line.StartsWith('#'))
    .ToArray();

ImmutableArray<DiagnosticAnalyzer> analyzers =
[
    .. BuiltInAnalyzers.All,
    new BannedFunctionAnalyzer(banned),
];

return (int)await Shaderlyn.Cli.Program.RunAsync(args, analyzers, Console.Out, Console.Error);
```

You can use `YamlDotNet` for YAML, `CsvHelper` for CSV, or `System.Text.Json` for JSON.
For INI files, a few lines of custom parsing are enough.

While mutable state is forbidden on an analyzer, read-only data is fine because it is shared across files and only read concurrently.

### A single threshold only needs a configuration option

Options written under `rules:` in `.shaderlyn.yaml` can be read directly from a rule.
Use an external file for lists or tables instead.

```yaml
rules:
  MY0001:
    options: { maxValue: 64 }
```

```csharp
int maximum = c.Options.GetIntOption("MY0001", "maxValue", defaultValue: 64);
```

---

## 5. Principles for writing rules

Never report something you cannot decide as an error. This is the most important principle.
Rules that produce false positives eventually cause teams to disable the entire tool.

- Do not report on tokens where `IsMissing` is `true`. They are already reported as syntax errors, and stacking extra diagnostics makes the output unreadable.
- Before reporting a diagnostic based on something "not existing", confirm that your knowledge is complete. If `HasCompleteDependencies` is `false`, analysis is incomplete.
- Do not report if `GetModel<ShaderCompilation>()` returns `null`.
- Do not flag unknown command names, tag names, or attribute names as errors. New ones are added in newer Unity versions.
- Do not validate property references such as `Cull [_Cull]`. The actual value comes from the material.
- Keep squiggles as narrow as possible. Point to the offending token rather than the entire node.
- Report when a check is skipped due to incomplete information.
- Attach `WithSuggestedReplacement` or `WithFix` with `IsPreferred = true` only when the fix is uniquely determined. Editors can apply preferred fixes in a single action, so speculative fixes spread bugs. For fixes where the user should pick among options, set `IsPreferred` to `false`.
- A `null` `Declaration` from `ResolveCall` does not necessarily mean the function is missing. `Ambiguous` and `Unknown` mean resolution could not decide; only `Resolved` is a valid basis for reporting.

### Do not reimplement language rules inside your analyzer

Parsing text by splitting strings silently misses valid syntax as soon as another form appears.
Use the built-in helpers that implement the language rules:

- Parse literal values with `ShaderLiteral`. `int.TryParse(token.Text)` cannot parse `0x10` or `2u`, causing your check to silently skip them as "not a number".
- Get array lengths with `TryGetArrayLength`. It also returns the total product for multidimensional arrays.
- Decompose type names with `compilation.TypeSystem` (`ShaderTypeSystem`). It will not confuse `2D` in `Texture2D` with a component count, and it handles non-HLSL types (such as `vec3`) uniformly.
- Query expression types through `GetExpressionTypeBinder(program)`. Constructing `ExpressionTypeBinder` yourself with `new` re-collects declarations and struct fields on every node, making traversal quadratic.

---

## Related

- [Writing Custom Rules](tutorial.md): from setting up a project to running rules in the CLI and editors
- [Rule Cookbook](cookbook.md): working examples you can copy and adapt
- [Rule API Reference](api-reference.md): complete list of types and members
- [Troubleshooting: Custom rules](../guide/troubleshooting.md#custom-rules): when no diagnostics appear, or TOOL0001 / 0005 / 0006 is reported
