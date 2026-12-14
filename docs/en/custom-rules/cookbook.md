# Rule Cookbook

[日本語](../../custom-rules/cookbook.md) | English

Use this page to find an example close to the rule you want to write. You can use the examples as is or copy and adapt them.
For the step-by-step workflow of creating a rule, see [Writing Custom Rules](tutorial.md).

* **Reference implementations**: `samples/Shaderlyn.Cookbook/` (one class per file; both the project and namespace are `Shaderlyn.Cookbook`).
  Every example uses only the public API, so you can drop any file straight into a project referencing `Shaderlyn.Semantics`.
  Diagnostic descriptors are collected in `CookbookRules.cs`.
* **Reference tests**: `CookbookTests.cs`
* **Code on this page**: `using` directives and diagnostic descriptor definitions (`Rule`, etc.) are omitted for readability.
  Define descriptors as shown in [Writing Custom Rules: Define the rule](tutorial.md#3-1-define-the-rule).

## Table of contents

- [Loading configuration dynamically from external files](#loading-configuration-dynamically-from-external-files)
- [HLSL and syntax analysis rules](#hlsl-and-syntax-analysis-rules)
- [Type evaluation and overload resolution](#type-evaluation-and-overload-resolution)
- [ShaderLab syntax analysis rules](#shaderlab-syntax-analysis-rules)
- [Custom engine environments](#custom-engine-environments)
- [Languages and environments beyond Unity](#languages-and-environments-beyond-unity)
- [Other examples](#other-examples)
- [Common guidelines for analyzer implementations](#common-guidelines-for-analyzer-implementations)

---

## Loading configuration dynamically from external files

Passing configuration values through the analyzer constructor lets you drive rules dynamically from external files (YAML, CSV, JSON) or CLI options.

```csharp
// Load the banned list from an external file
string[] banned = File.ReadAllLines("banned-functions.txt")
    .Select(line => line.Trim())
    .Where(line => line.Length > 0 && !line.StartsWith('#'))
    .ToArray();

ImmutableArray<DiagnosticAnalyzer> analyzers =
[
    .. BuiltInAnalyzers.All,
    new BannedFunctionAnalyzer(banned),
];

return (int)await Program.RunAsync(args, analyzers, Console.Out, Console.Error);
```

> **Note**: Analyzer instances run in parallel across files, so **holding mutable state is prohibited**. Storing read-only / immutable data passed via the constructor is safe.

### Reading thresholds from `options` in the configuration file

Numeric thresholds can be read from `.shaderlyn.yaml` instead of being passed through a constructor.
Each rule chooses its own option names; writing options in the config file has no effect unless your rule explicitly reads them (none of the built-in rules read custom options).

The full implementation is in `samples/Shaderlyn.Cookbook/Budget/ParameterCountLimitAnalyzer.cs`.

```csharp
public sealed class ParameterCountLimitAnalyzer(int defaultMaxParameters = 8) : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
    {
        context.RegisterNodeAction<FunctionDeclarationSyntax>(c =>
        {
            // Falls back to the default if the option is missing or not a valid integer
            int maximum = c.Options.GetIntOption(
                Rule.Id,
                "maxParameters",
                defaultMaxParameters);

            if (!c.Compilation.IsReportable(c.Node.NameToken))
            {
                return;
            }

            int parameters = c.Node.ParameterList.Count();

            if (parameters > maximum)
            {
                c.ReportDiagnostic(
                    Rule,
                    c.Node.NameToken.Span,
                    c.Node.Name,
                    parameters,
                    maximum);
            }
        });
    }
}
```

Users configure it like this:

```yaml
rules:
  COOK0030:
    severity: warning
    options: { maxParameters: 4 }
```

- **Values are passed as strings.** Use `GetIntOption` for integers, or `TryGetOption` to read and parse other types yourself.
- **Fall back to the default on invalid values.** Invalid config syntax is reported by the config loader as `TOOL0003`.
- **Best suited for thresholds.** Growing lists such as banned names are cleaner and better typed when passed via the constructor.
- **Document the option names in the rule's description.** That is the only way users discover which option keys a rule supports.

---

## Which code should be reported

The example above uses `IsReportable(token)` to limit diagnostics to **code the user can actually fix**.
Reporting problems in Unity or external package headers is unhelpful because users cannot edit those files.
Code in headers written and included by the user (such as shared `.hlsl` files) is visited in the context of the including shader, and diagnostics point into that header.

You have two checks to choose from:

| Method | Scope | Diagnostic location |
| --- | --- | --- |
| `IsReportable(node)` | Code written in user files (this file and user-written included headers) plus code expanded from macros defined in those files | That code's location; for macro-body code, the macro body (`node.GetLocation()` resolves this automatically) |
| `IsWrittenHere(node)` | Code written directly in this file only | That code's location |

Built-in rules use `IsReportable`. `IsWrittenHere` is intended for editor features and skips code in shared headers. No matter how many times a user macro is expanded, diagnostics merge onto a single location in the macro body:

```hlsl
#define HELPER_DECL half4 helper() { return undeclared; }
                                  // ^^^^^^^^^^ Reported here with IsReportable
HELPER_DECL
```

**Macro bodies from Unity or external package headers are excluded by both methods.** Tokens passed as macro arguments were written at the call site, so diagnostics on those tokens are reported at the call site.

---

## HLSL and syntax analysis rules

### 1. Detecting banned macros

Macros are expanded during preprocessing and do not appear in the syntax tree (AST), so inspect the pre-expansion token stream via `ShaderCompilation.CodeTokens`.
Tokens from user-written included headers are in `UserIncludeCodeTokens`; because those point into headers, build locations directly from the token.

```csharp
internal sealed class BannedMacroAnalyzer(params string[] banned) : DiagnosticAnalyzer
{
    private readonly ImmutableHashSet<string> _banned = [.. banned];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
        => context.RegisterSyntaxTreeAction(c =>
        {
            if (c.Unit.GetModel<ShaderCompilation>() is not { } compilation) return;

            foreach (ShaderSyntaxToken token in compilation.CodeTokens)
            {
                if (token.Kind == ShaderSyntaxKind.IdentifierToken && _banned.Contains(token.Text))
                {
                    c.ReportDiagnostic(Rule, token.Span, token.Text);
                }
            }

            foreach (ShaderSyntaxToken token in compilation.UserIncludeCodeTokens)
            {
                if (token.Kind == ShaderSyntaxKind.IdentifierToken && _banned.Contains(token.Text))
                {
                    c.ReportDiagnostic(Diagnostic.Create(Rule, token.GetLocation(), token.Text));
                }
            }
        });
}
```

### 2. Detecting banned function calls

Inspect function call nodes (`InvocationExpressionSyntax`) in the syntax tree.

```csharp
internal sealed class BannedFunctionAnalyzer(params string[] banned) : ShaderRuleAnalyzer
{
    private readonly ImmutableHashSet<string> _banned = [.. banned];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<InvocationExpressionSyntax>(c =>
        {
            // Highlight only the function name identifier to avoid multiline squiggles
            if (c.Node.Target is IdentifierExpressionSyntax name && _banned.Contains(name.Name))
            {
                c.ReportDiagnostic(Rule, name.Span, name.Name);
            }
        });
}
```

### 3. Prohibiting `if` branches

Example that reports every `if` statement in HLSL:

```csharp
internal sealed class NoBranchAnalyzer : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<IfStatementSyntax>(
            c => c.ReportDiagnostic(Rule, c.Node.IfKeyword.Span));
}
```

### 4. Limiting chained `else if` branches

In the syntax tree, `else if` is represented as an `IfStatementSyntax` nested under its parent's `ElseStatement`. Evaluate only the head of the chain to avoid duplicate diagnostics.

```csharp
internal sealed class TooManyBranchesAnalyzer(int maxElseCount) : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<IfStatementSyntax>(c =>
        {
            // Skip intermediate nodes in the chain; let the outermost if handle it
            if (c.Node.Parent is IfStatementSyntax parent && ReferenceEquals(parent.ElseStatement, c.Node))
            {
                return;
            }

            int elseCount = 0;
            for (IfStatementSyntax? current = c.Node; current?.ElseStatement is not null;)
            {
                elseCount++;
                current = current.ElseStatement as IfStatementSyntax;
            }

            if (elseCount > maxElseCount)
            {
                c.ReportDiagnostic(Rule, c.Node.IfKeyword.Span, elseCount, maxElseCount);
            }
        });
}
```

### 5. Restricting functions by conditional compilation symbol

Checks rules such as "forbid calling a specific function in configurations where a given symbol is defined."

```csharp
// Rule format: "{0}Function '{1}' cannot be used." ({0} receives the configuration prefix)
internal sealed class BannedUnderSymbolAnalyzer(string keyword, string function) : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<InvocationExpressionSyntax>(
            c =>
            {
                if (c.Node.Target is IdentifierExpressionSyntax name
                    && string.Equals(name.Name, function, StringComparison.Ordinal))
                {
                    c.ReportWhen(SymbolCondition.Always, Rule, name.Span, function);
                }
            },
            // Only visit calls that can exist in this configuration. ReportWhen also intersects this condition.
            new NodeActionOptions { When = $"defined({keyword})" });
}
```

```text
When _LOW_QUALITY is defined, Function 'ExpensiveCall' cannot be used.
```

- Calls outside `#ifdef _LOW_QUALITY` are still reported because they execute in that configuration. Calls inside `#ifndef _LOW_QUALITY` are never passed to the callback.
- `ReportWhen` and `NodeActionOptions` handle intersecting conditions (node condition, tree configuration, filtering out impossible or `#error` configurations, and merging across passes and configurations). See [API Reference: `ReportWhen`](api-reference.md#reportwhen).
- Conditions can be written either with `#if` string syntax (such as `"defined(_A) && QUALITY >= 2"`) or with `SymbolCondition`.

---

## Type evaluation and overload resolution

### 6. Checking argument types and overloads

#### Evaluating argument types (`ExpressionTypeBinder`)

Obtain and reuse the binder from `c.Compilation.GetExpressionTypeBinder(c.Program)` (constructing new binders repeatedly degrades performance).

```csharp
internal sealed class ArgumentTypeAnalyzer(string function, int parameter, string expectedType)
    : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<InvocationExpressionSyntax>(c =>
        {
            if (c.Node.Target is not IdentifierExpressionSyntax name
                || !string.Equals(name.Name, function, StringComparison.Ordinal))
            {
                return;
            }

            ImmutableArray<ExpressionSyntax> arguments =
                [.. c.Node.Arguments.Select(a => a.Node).OfType<ExpressionSyntax>()];

            if (parameter >= arguments.Length) return;

            ExpressionSyntax argument = arguments[parameter];
            string? actual = c.Compilation.GetExpressionTypeBinder(c.Program)
                .GetEvaluatorFor(argument)
                .Evaluate(argument);

            // Do not report when the type cannot be determined (null)
            if (actual is null || string.Equals(actual, expectedType, StringComparison.Ordinal))
            {
                return;
            }

            c.ReportDiagnostic(Rule, argument.Span, function, parameter + 1, expectedType, actual);
        });
}
```

#### Checking resolved overloads (`ResolveCall`)

Match against the resolved declaration's parameter types rather than the raw argument types so HLSL implicit conversions are handled accurately.

```csharp
internal sealed class BannedOverloadAnalyzer(string function, params string?[] parameterTypes)
    : ShaderRuleAnalyzer
{
    private readonly ImmutableArray<string?> _parameters = [.. parameterTypes];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<InvocationExpressionSyntax>(c =>
        {
            if (c.Node.TargetName is not { } name || !string.Equals(name, function, StringComparison.Ordinal))
            {
                return;
            }

            OverloadResolution resolution = c.Compilation.ResolveCall(c.Node, c.Program);

            // Skip when the target overload could not be uniquely resolved
            if (!resolution.IsResolved || !Matches(resolution.ParameterTypes))
            {
                return;
            }

            c.ReportDiagnostic(Rule, c.Node.Target.Span, function, string.Join(", ", resolution.ParameterTypes));
        });

    private bool Matches(ImmutableArray<string> resolved)
    {
        if (resolved.Length != _parameters.Length) return false;

        for (int i = 0; i < _parameters.Length; i++)
        {
            if (_parameters[i] is { } expected && !string.Equals(resolved[i], expected, StringComparison.Ordinal))
            {
                return false;
            }
        }
        return true;
    }
}
```

---

## ShaderLab syntax analysis rules

### 7. Requiring a tag on `SubShader`

Verifies that every `SubShader` defines a required tag, walking parent pointers so tags inside `Pass` blocks are not confused with `SubShader` tags.

```csharp
internal sealed class RequiredTagAnalyzer(string tag, params string[] allowedValues) : DiagnosticAnalyzer
{
    private readonly ImmutableHashSet<string> _allowed =
        allowedValues.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [MissingRule, ValueRule];

    public override void Initialize(AnalysisContext context)
        => context.RegisterAnalysisStartAction(start =>
        {
            List<SubShaderSyntax> subShaders = [];
            HashSet<SyntaxNode> withTag = [];

            start.RegisterNodeAction<SubShaderSyntax>(c => subShaders.Add(c.Node));
            start.RegisterNodeAction<TagSyntax>(c =>
            {
                if (!string.Equals(c.Node.Key, tag, StringComparison.OrdinalIgnoreCase)) return;

                if (FindSubShader(c.Node) is { } subShader)
                {
                    withTag.Add(subShader);
                }

                if (!_allowed.IsEmpty && !_allowed.Contains(c.Node.Value))
                {
                    c.ReportDiagnostic(ValueRule, c.Node.ValueToken.Span, tag, c.Node.Value);
                }
            });

            start.RegisterAnalysisEndAction(end =>
            {
                foreach (SubShaderSyntax subShader in subShaders.Where(s => !withTag.Contains(s)))
                {
                    end.ReportDiagnostic(MissingRule, subShader.Keyword.Span, tag);
                }
            });
        });

    private static SubShaderSyntax? FindSubShader(TagSyntax tag)
    {
        for (SyntaxNode? node = tag.Parent; node is not null; node = node.Parent)
        {
            switch (node)
            {
                case SubShaderSyntax subShader: return subShader;
                case PassSyntax: return null; // Ignore tags inside Pass blocks
            }
        }
        return null;
    }
}
```

---

## Custom engine environments

If your engine does not match Unity, Unreal, or plain HLSL (DXC), you can implement a custom environment.
Lexing, preprocessing, type checking, and built-in rules all work out of the box; you only supply your engine's conventions.

* **Reference implementation**: `samples/Shaderlyn.Cookbook/Environment/MyEngineEnvironment.cs`
* **Reference tests**: `HostEnvironmentTests.cs`

### 8. Declaring configurations and entry points with custom `#pragma` directives

Suppose a fictional engine "MyEngine" uses the following directives:

```hlsl
#pragma variant QUALITY 0 1 2     // Valued variant axis; the first value is the default
#pragma variant USE_FOG           // Boolean variant axis (defined or undefined)
#pragma entry MainPS ps_6_6       // Entry point and compilation target
```

An environment implements `IHlslEnvironment` (`Shaderlyn.Semantics.Environments`):

| Member | What it tells Shaderlyn |
| --- | --- |
| `ConfigurePreprocessor` | Settings shared across all units: language version and engine-predefined macros |
| `PrepareUnit` | Per-unit settings: target-dependent macros (`HlslShaderTarget.CreateDxcMacros`) |
| `ReadDeclaredVariants` / `ReadVariants` | Variant axes, read twice: before preprocessing (raw lexed tokens) and after preprocessing (including directives from included headers) |
| `ReadEntryPoints` | Entry points. Missing functions trigger CF0301; supplying `Stage` enables system-value semantic checks (CF0302) |
| `LooksLikeVariantSymbol` | Whether an undeclared name should be reported as a missing variant declaration (CF0201) |
| `IsGeneratedInclude` | Whether an include is generated at build time (suppresses CF0021 when unresolved) |
| `GetFunctionsDeclaredIn` | (Optional) Function names that an unresolved include might declare; when known, calls to other names can still be checked by CF0401 / CF0402 |

```csharp
public sealed class MyEngineEnvironment : IHlslEnvironment
{
    public string Name => "myengine";

    public PreprocessorOptions ConfigurePreprocessor(PreprocessorOptions options, SemanticsOptions semantics)
        => options with
        {
            Language = new HlslLanguageOptions { LanguageVersion = HlslLanguageVersion.Hlsl2021 },
            PredefinedMacros = HlslShaderTarget.CreateCommonDxcMacros(HlslLanguageVersion.Hlsl2021)
                .SetItem("MYENGINE", "1")
                .SetItems(semantics.PredefinedMacros ?? ImmutableDictionary<string, string>.Empty),
        };

    public PreprocessorOptions PrepareUnit(
        ShaderCompilationUnit unit, ImmutableArray<ShaderSyntaxToken> tokens, PreprocessorOptions options, string filePath)
    {
        foreach (PragmaDirective pragma in ReadPragmas(tokens))
        {
            if (pragma.Name == "entry"
                && pragma.Arguments.Skip(1).FirstOrDefault() is { } target
                && HlslShaderTarget.TryParse(target.Text, out HlslShaderTarget? parsed))
            {
                return options with
                {
                    PredefinedMacros = parsed.Value.CreateDxcMacros(HlslLanguageVersion.Hlsl2021).SetItems(options.PredefinedMacros),
                };
            }
        }

        return options;
    }

    public VariantSpace ReadDeclaredVariants(ShaderCompilationUnit unit, ImmutableArray<ShaderSyntaxToken> tokens)
        => ReadVariantSpace(ReadPragmas(tokens));

    public VariantSpace ReadVariants(ShaderCompilationUnit unit, PreprocessResult result)
        => ReadVariantSpace(result.Pragmas);

    public ImmutableArray<ShaderEntryPoint> ReadEntryPoints(ShaderCompilationUnit unit, PreprocessResult result)
    {
        List<ShaderEntryPoint> entryPoints = [];

        foreach (PragmaDirective pragma in result.Pragmas.Where(pragma => pragma.Name == "entry"))
        {
            ImmutableArray<ShaderSyntaxToken> arguments = [.. pragma.Arguments];

            if (arguments.IsEmpty)
            {
                continue;
            }

            // Infer the stage from the second argument (ps_6_6). Providing Stage enables CF0302.
            HlslShaderStage? stage = arguments.Length > 1
                                     && HlslShaderTarget.TryParse(arguments[1].Text, out HlslShaderTarget? target)
                                     && target.Value.Stage != HlslShaderStage.Library
                ? target.Value.Stage
                : null;

            entryPoints.Add(new ShaderEntryPoint(arguments[0].Text, "#pragma entry", arguments[0].GetLocation(), stage));
        }

        return [.. entryPoints];
    }

    public bool LooksLikeVariantSymbol(string name) => name.StartsWith("USE_", StringComparison.Ordinal);

    public bool IsGeneratedInclude(string path) => path.StartsWith("Generated/", StringComparison.Ordinal);

    private static VariantSpace ReadVariantSpace(IEnumerable<PragmaDirective> pragmas)
    {
        VariantSpace space = VariantSpace.Empty;

        foreach (PragmaDirective pragma in pragmas.Where(p => p.Name == "variant"))
        {
            ImmutableArray<ShaderSyntaxToken> arguments = [.. pragma.Arguments];

            if (arguments.IsEmpty)
            {
                continue;
            }

            ShaderSyntaxToken name = arguments[0];
            List<int> values = [.. arguments.Skip(1).Select(v => int.TryParse(v.Text, out int n) ? n : -1).Where(n => n >= 0)];

            // Supplying the declaration location enables CF0202 to report unused declarations.
            space = space.Union(values.Count >= 2
                ? VariantSpace.ForValues(name.Text, values, name.GetLocation())
                : new VariantSpace([new VariantDeclaration(name.Text, VariantSymbolKind.Compiled, name.GetLocation())], []));
        }

        return space;
    }

    // Read #pragma lines from raw lexed tokens so variant axes are known before preprocessing.
    private static IEnumerable<PragmaDirective> ReadPragmas(ImmutableArray<ShaderSyntaxToken> tokens)
    {
        for (int i = 0; i + 2 < tokens.Length; i++)
        {
            if (tokens[i].Kind != ShaderSyntaxKind.HashToken || !tokens[i].IsAtLineStart
                || tokens[i + 1].Text != "pragma" || tokens[i + 2].IsAtLineStart)
            {
                continue;
            }

            int end = i + 2;

            while (end < tokens.Length && !tokens[end].IsAtLineStart && tokens[end].Kind != ShaderSyntaxKind.EndOfFileToken)
            {
                end++;
            }

            ImmutableArray<ShaderSyntaxToken> line = tokens[(i + 2)..end];
            yield return new PragmaDirective(line, line[0]);
            i = end - 1;
        }
    }
}
```

Valued symbols (`VariantSpace.ForValues`) distinguish each value in `#if QUALITY == 2`, `#if QUALITY >= 1`, and `#if QUALITY`, attaching conditions like `QUALITY == 2` to diagnostics.

### 9. Registering a custom environment in your CLI and language server

Just like custom rules, pass custom environments when constructing the host (required because Native AOT cannot load dynamic plugins).
Setting `environment` in `.shaderlyn.yaml` (or passing `--environment`) selects it by name.

```csharp
HostEnvironment myEngine = new("myengine", "MyEngine", [".fx"], () => new MyEngineEnvironment());

return (int)await Program.RunAsync(args, BuiltInAnalyzers.All, [myEngine], Console.Out, Console.Error);
```

```yaml
# .shaderlyn.yaml
environment: myengine
```

For the language server, construct `new ShaderLanguageServer(connection, analyzers, [myEngine])`.

* Compilation units are created from `units:` in `.shaderlyn.yaml`, just like in the plain HLSL environment. Unmatched files are analyzed as a single whole-file unit.
* `symbols:` and `units:` `entry` entries from `.shaderlyn.yaml` populate the unit's `Variants` and `EntryPoints`. Each environment decides whether to use them (the example above reads only `#pragma` directives from source).
* Environment names cannot collide with built-in environments (`unity`, `hlsl`, `unreal`, `glsl`, `godot`, `slang`, `wgsl`).

## Languages and environments beyond Unity

By default, rules run only on HLSL files. HLSL includes Unity `.shader`, `.hlsl`, and `.compute` files, as well as plain HLSL (`environment: hlsl`), Unreal Engine (`environment: unreal`), and [custom engine environments](#custom-engine-environments).
To target GLSL, Godot, Slang, or WGSL as well, override `Languages`.

| `ShaderLanguages` | Targets |
| --- | --- |
| `Hlsl` (default) | Unity, plain HLSL, Unreal Engine, custom engine environments |
| `Glsl` | `.vert`, `.frag`, `.comp`, `.glsl`, etc. |
| `Godot` | `.gdshader`, `.gdshaderinc` |
| `Slang` | `.slang` |
| `Wgsl` | `.wgsl` |
| `All` | Everything |

Syntax tree node types (`FunctionDeclarationSyntax`, `InvocationExpressionSyntax`, etc.) are shared across all languages.
However, type names, built-in functions, and declaration conventions differ by language. Running HLSL assumptions against GLSL causes false positives, so always test with target-language shaders before widening `Languages`. Inspect the active language via `c.Compilation.Language`.

`samples/Shaderlyn.Cookbook/` organizes examples by language folder:

| Folder | Example |
| --- | --- |
| `Glsl/` | [11. Reporting deprecated GLSL built-in functions](#11-reporting-deprecated-glsl-built-in-functions) |
| `Slang/` | [12. Checking Slang interface names](#12-checking-slang-interface-names) |
| `Godot/` | [13. Requiring `source_color` on Godot color textures](#13-requiring-source_color-on-godot-color-textures) |
| `Wgsl/` | [14. Checking WGSL function names](#14-checking-wgsl-function-names) |
| `Unreal/` | [15. Using `Texture2DSample` in Unreal Engine](#15-using-texture2dsample-in-unreal-engine) |

### 10. Applying a language-agnostic rule to all languages

Rules that inspect purely structural syntax—such as function parameter counts—can target `ShaderLanguages.All` (see `ParameterCountLimitAnalyzer` and `FunctionLengthLimitAnalyzer` in `samples`; below is a condensed version of the former).

```csharp
public sealed class AnyLanguageParameterCountAnalyzer(int defaultMaxParameters = 8) : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    // Depends only on function structure, so it applies to every language.
    protected override ShaderLanguages Languages => ShaderLanguages.All;

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<FunctionDeclarationSyntax>(c =>
        {
            int maximum = c.Options.GetIntOption(Rule.Id, "maxParameters", defaultMaxParameters);
            int parameters = c.Node.ParameterList.Count();

            if (c.Compilation.IsReportable(c.Node.NameToken) && parameters > maximum)
            {
                c.ReportDiagnostic(Rule, c.Node.NameToken.Span, c.Node.Name, parameters, maximum);
            }
        });
}
```

Both WGSL `fn f(a: f32, b: f32) -> f32` and Godot functions arrive as the same `FunctionDeclarationSyntax` node.

### 11. Reporting deprecated GLSL built-in functions

Setting `Languages` to `ShaderLanguages.Glsl` restricts the rule to GLSL files (`DeprecatedGlslFunctionAnalyzer`).
Functions like `texture2D` were deprecated in GLSL 1.30 and are invalid in core profiles and GLSL ES 3.00.

```csharp
public sealed class DeprecatedGlslFunctionAnalyzer : ShaderRuleAnalyzer
{
    private static readonly ImmutableDictionary<string, string> Replacements = new Dictionary<string, string>
    {
        ["texture2D"] = "texture",
        ["texture2DLod"] = "textureLod",
        ["textureCube"] = "texture",
    }.ToImmutableDictionary(StringComparer.Ordinal);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override ShaderLanguages Languages => ShaderLanguages.Glsl;

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<InvocationExpressionSyntax>(c =>
        {
            // If the user defines a function with the same name, it is not a built-in call.
            if (c.Node.Target is IdentifierExpressionSyntax name
                && Replacements.TryGetValue(name.Name, out string? replacement)
                && !c.Program.Tree.Root.Declarations.OfType<FunctionDeclarationSyntax>().Any(f => f.Name == name.Name))
            {
                c.ReportDiagnostic(Rule, name.Span, name.Name, replacement);
            }
        });
}
```

### 12. Checking Slang interface names

Slang `interface` declarations arrive as `StructDeclarationSyntax` with `Keyword.Text == "interface"` (`SlangInterfaceNamingAnalyzer`).
Although HLSL also supports `interface`, this naming convention is specific to Slang projects, so target `ShaderLanguages.Slang`.

```csharp
public sealed class SlangInterfaceNamingAnalyzer : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override ShaderLanguages Languages => ShaderLanguages.Slang;

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<StructDeclarationSyntax>(c =>
        {
            // Require IFoo form (I followed by an uppercase letter) so names like Image do not pass.
            if (c.Node.Keyword.Text == "interface"
                && c.Node.NameToken is { } name
                && (name.Text.Length < 2 || name.Text[0] != 'I' || !char.IsUpper(name.Text[1])))
            {
                c.ReportDiagnostic(Rule, name.Span, name.Text);
            }
        });
}
```

### 13. Requiring `source_color` on Godot color textures

Godot 4 does not convert textures from sRGB to linear unless they carry `source_color`. Omitting it on color textures makes colors look washed out.
This rule reports `uniform sampler2D` (and `sampler2DArray`) uniforms whose names contain words like `albedo` or `color` without `source_color` (`GodotSourceColorAnalyzer`).
Hints such as `: source_color, filter_linear` are parsed into each declarator's `Semantics`.

```csharp
public sealed class GodotSourceColorAnalyzer : ShaderRuleAnalyzer
{
    private static readonly ImmutableArray<string> ColorWords = ["albedo", "color", "colour", "diffuse", "base_col"];

    // Exclude built-in screen, depth, and normal-roughness textures even if their names contain "color".
    private static readonly ImmutableHashSet<string> EngineTextureHints =
        ["hint_screen_texture", "hint_depth_texture", "hint_normal_roughness_texture"];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override ShaderLanguages Languages => ShaderLanguages.Godot;

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<VariableDeclarationSyntax>(c =>
        {
            if (!c.Node.HasModifier("uniform") || c.Node.Type.Name is not ("sampler2D" or "sampler2DArray"))
            {
                return;
            }

            foreach (VariableDeclaratorSyntax variable in c.Node.Variables)
            {
                string[] hints = [.. variable.Semantics.Select(s => s.Name)];

                if (c.Compilation.IsReportable(variable.NameToken)
                    && ColorWords.Any(w => variable.Name.Contains(w, StringComparison.OrdinalIgnoreCase))
                    && !hints.Contains("source_color")
                    && !hints.Any(EngineTextureHints.Contains))
                {
                    c.ReportDiagnostic(Rule, variable.NameToken.Span, variable.Name);
                }
            }
        });
}
```

### 14. Checking WGSL function names

Enforces `snake_case` naming (lowercase and `_`) for WGSL functions (`WgslFunctionNamingAnalyzer`).
Because `camelCase` is standard in HLSL and GLSL, narrow `Languages` to `ShaderLanguages.Wgsl` to avoid false positives.
`fn` declarations arrive as the same `FunctionDeclarationSyntax` as functions in other languages.

```csharp
public sealed class WgslFunctionNamingAnalyzer : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override ShaderLanguages Languages => ShaderLanguages.Wgsl;

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<FunctionDeclarationSyntax>(c =>
        {
            string name = c.Node.Name;

            // Message format: "Function '{0}' should use lowercase and '_' ('{1}').", passing the suggested name in {1}.
            if (c.Compilation.IsReportable(c.Node.NameToken) && name.Any(char.IsUpper))
            {
                c.ReportDiagnostic(Rule, c.Node.NameToken.Span, name, ToSnakeCase(name));
            }
        });

    // Convert shadeSurface to shade_surface.
    private static string ToSnakeCase(string name)
    {
        System.Text.StringBuilder builder = new();

        for (int i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0 && name[i - 1] != '_' && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(name[i]));
        }

        return builder.ToString();
    }
}
```

### 15. Using `Texture2DSample` in Unreal Engine

Unreal Engine `.usf` and `.ush` files are HLSL, so leave `Languages` at its default and filter by `c.Compilation.Environment.Name`.
This rule reports direct `Texture2D.Sample` calls and recommends `Texture2DSample` from `/Engine/Private/Common.ush` (`UnrealTextureSampleAnalyzer`). Because files that do not include `Common.ush` cannot use `Texture2DSample`, it checks `c.Program.FunctionNames` first.

```csharp
public sealed class UnrealTextureSampleAnalyzer : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    protected override void InitializeShader(ShaderAnalysisContext context)
        => context.RegisterNodeAction<InvocationExpressionSyntax>(c =>
        {
            if (c.Compilation.Environment.Name != "unreal"
                || c.Node.Target is not MemberAccessExpressionSyntax { Name: "Sample" } member
                || !c.Program.FunctionNames.Contains("Texture2DSample")
                || c.Node.FirstAncestorOrDefault<FunctionDeclarationSyntax>()?.Name == "Texture2DSample"
                || !c.Compilation.IsReportable(member.NameToken))
            {
                return;
            }

            // Skip if the type cannot be resolved, and do not flag Sample on TextureCube, etc.
            string? type = c.Compilation.GetExpressionTypeBinder(c.Program)
                .GetEvaluatorFor(member.Target)
                .Evaluate(member.Target);

            if (type is "Texture2D" or "Texture2D<float4>")
            {
                c.ReportDiagnostic(Rule, member.NameToken.Span, "Texture2DSample");
            }
        });
}
```

### Testing non-Unity files

`ShaderRuleVerifier` infers the language and environment from the file path passed to `Analyze` (`.usf` / `.ush` -> Unreal Engine, `.slang` -> Slang, `.vert` / `.frag` / `.glsl` etc. -> GLSL, `.gdshader` -> Godot, `.wgsl` -> WGSL, everything else -> Unity).
This matches running the CLI directly on a file without a configuration file.
Because `.hlsl` defaults to Unity HLSL, call `WithEnvironment("hlsl")` to test plain HLSL.
Likewise, `.mesh` collides with Unity mesh assets and defaults to Unity, so call `WithEnvironment("glsl")` when testing GLSL mesh shaders.
In non-Unity environments, the whole file is analyzed as one compilation unit with no predefined macros (matching the CLI without a config file).
Because Unreal Engine C++ shader registrations are not parsed, supply headers like `Common.ush` via `AddInclude("/Engine/Private/Common.ush", ...)`.

```csharp
public sealed class LanguageRuleTests
{
    [Fact]
    public void ReportsDeprecatedGlslFunctions()
    {
        ImmutableArray<Diagnostic> diagnostics = new ShaderRuleVerifier(new DeprecatedGlslFunctionAnalyzer()).Analyze("""
            #version 330
            uniform sampler2D tex;
            in vec2 uv;
            out vec4 color;
            void main() { color = texture2D(tex, uv); }
            """, "shaders/old.frag");

        Assert.Single(diagnostics);
    }

    [Fact]
    public void ChecksParameterCountInPlainHlsl()
    {
        ImmutableArray<Diagnostic> diagnostics = new ShaderRuleVerifier(new AnyLanguageParameterCountAnalyzer(defaultMaxParameters: 2))
            .WithEnvironment("hlsl")
            .Analyze("float f(float a, float b, float c) { return a + b + c; }\n", "Shaders/Lit.hlsl");

        Assert.Single(diagnostics);
    }
}
```

## Other examples

Additional examples not shown in full on this page also have implementations and tests in `samples/Shaderlyn.Cookbook/`. Like the examples above, they are configured simply through their constructor arguments:

| Class | What it checks |
| --- | --- |
| `LiteralLimitAnalyzer` | Upper limit on numeric literals |
| `PropertyNamePrefixAnalyzer` | Naming prefix for ShaderLab properties |
| `PassCountLimitAnalyzer` | Maximum number of `Pass` blocks per `SubShader` |
| `CommandValueAnalyzer` | Allowed values for ShaderLab commands such as `Cull` |
| `ThreadGroupSizeAnalyzer` | Whether `[numthreads]` is a multiple of a given size |
| `KernelNamePrefixAnalyzer` | Naming prefix for `#pragma kernel` names |
| `WritableBufferNamingAnalyzer` | Naming prefix for writable buffers and textures |
| `BannedTypeAnalyzer` | Disallowed types (banning `half` also reports `half4`) |
| `BannedOperatorAnalyzer` | Disallowed operators (such as `%`) |
| `BannedSemanticAnalyzer` | Disallowed semantics |
| `RequiredPragmaAnalyzer` | Required `#pragma` directives |
| `ShaderModelMinimumAnalyzer` | Minimum `#pragma target` level |
| `SymbolBudgetAnalyzer` | Maximum number of declared symbols |
| `BannedIncludeAnalyzer` | Disallowed `#include` headers |
| `RequiredIncludeAnalyzer` | Required `#include` headers |
| `SampleBudgetAnalyzer` | Maximum texture sample count |
| `NestingDepthLimitAnalyzer` | Maximum control-flow nesting depth |
| `FunctionLengthLimitAnalyzer` | Maximum statements per function |
| `LoopBoundAnalyzer` | Maximum loop iteration count |
| `ConstantBufferSizeLimitAnalyzer` | Maximum constant buffer size |
| `ParameterCountLimitAnalyzer` | Maximum function parameters (limit read from `options` in `.shaderlyn.yaml`) |

---

## Common guidelines for analyzer implementations

| Situation / condition | Recommended behavior | Reason |
| --- | --- | --- |
| **Type cannot be evaluated** (`Evaluate` returns `null`) | **Skip (ignore)** | Prevents false positives from reporting indeterminate states as errors. |
| **Unknown symbol condition** (`IsUnknown`) | **Skip (ignore)** | Avoids making judgments when compilation conditions cannot be tracked. |
| **Unexpanded macros present** | **Skip (ignore)** | No concrete value exists at syntax evaluation time. |
| **Missing model** (`GetModel` returns `null`) | **Skip (ignore)** | The section is out of scope or could not be analyzed. |
| **Unity / external package headers** | **Exclude from reporting** | Users cannot edit external libraries. User-written included headers are included via `IsReportable`. |
| **Uncertain struct size estimate** | **Do not report total size** | Avoids reporting an incomplete estimate as an accurate size. |
| **Diagnostic highlight (`Span`)** | **Narrow to the smallest relevant token** | Prevents multiline squiggles and pinpoints what to fix. |
| **Reporting absence ("X is missing")** | **Collect with `RegisterAnalysisStartAction` and evaluate at end** | A single node cannot prove absence across the whole file. |

---

## Related

- [Writing Custom Rules](tutorial.md)
- [Custom Rule Writing Guide](guide.md)
- [Rule Public API Reference](api-reference.md)
