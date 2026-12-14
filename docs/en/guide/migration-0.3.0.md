# Migrating from 0.2.1 to 0.3.0

[日本語](../../guide/migration-0.3.0.md) | English

This page summarizes what needs to be updated when upgrading from 0.2.1 to 0.3.0.
For the full list of changes, see the [CHANGELOG](../../../CHANGELOG.en.md).

## Contents

- [Migrating from 0.2.1 to 0.3.0](#migrating-from-021-to-030)
  - [Contents](#contents)
  - [Do you need to make changes?](#do-you-need-to-make-changes)
  - [Migration steps](#migration-steps)
    - [Changes not handled by the script](#changes-not-handled-by-the-script)
  - [Rule base class](#rule-base-class)
  - [Shared C-family types](#shared-c-family-types)
    - [Type names](#type-names)
    - [Namespaces](#namespaces)
    - [HLSL compiler and version settings](#hlsl-compiler-and-version-settings)
  - [Environments](#environments)
  - [Types and built-in functions](#types-and-built-in-functions)

## Do you need to make changes?

If you only use Shaderlyn as a tool (CLI, VS Code extension, or GitHub Action), no changes are required.
Rule IDs, configuration files, CLI options, and output formats are unchanged.

If you write custom rules, custom environments, or a custom CLI, you need to apply the updates below.
Rules that use syntax tree nodes (such as `InvocationExpressionSyntax`) will need their `using` directives updated.

## Migration steps

You can apply the symbol and namespace renames automatically with [tools/migrate/0.3.0.mjs](../../../tools/migrate/0.3.0.mjs) (runs on Node.js on any OS).
It covers every rename listed in the tables on this page.

1. Commit your custom rules project first (the script modifies files in place)
2. Update your NuGet package references to 0.3.0
3. Run the script. It updates `.cs` files under the given directory and prints the modified files (`bin` and `obj` directories are skipped):

   ```sh
   node path/to/0.3.0.mjs <custom-rules-directory>
   ```

4. Build the project and fix any remaining compiler errors using [Changes not handled by the script](#changes-not-handled-by-the-script) below

When run on the 0.2.1 cookbook sample (`samples/Shaderlyn.Cookbook`), only a single error remains (`PreprocessorOptions.LanguageVersion`).

### Changes not handled by the script

- **HLSL compiler and version settings on `PreprocessorOptions`** (`Dialects`, `LanguageVersion`, `CompileTargets`, `DialectName`, `Features`).
  Because `HlslEnvironmentOptions` has properties with the same names (which did not change), they cannot be distinguished by name alone.
  Update them as shown in [HLSL compiler and version settings](#hlsl-compiler-and-version-settings)
- **`using` for `tree.Hlsl()`.** The script replaces `program.Tree.CompileTargets` with `program.Tree.Hlsl().CompileTargets`,
  but `Hlsl()` requires `using Shaderlyn.Hlsl.Parsing;`. Add it if you see an error stating that `ShaderSyntaxTree` does not contain a definition for `Hlsl`
- **Unused `using` directives.** The script adds `using Shaderlyn.CFamily.Syntax;` while keeping `using Shaderlyn.Hlsl.Syntax;`.
  In files that do not reference HLSL-only nodes (`ConstantBufferDeclarationSyntax` or `NamespaceDeclarationSyntax`), you may remove `using Shaderlyn.Hlsl.Syntax;`

## Rule base class

The `Hlsl` prefix was removed from the custom rule base class and related context types because rules inspect a C-family syntax tree that is not limited to HLSL.

| 0.2.1 | 0.3.0 |
| --- | --- |
| `HlslRuleAnalyzer` | `ShaderRuleAnalyzer` |
| `InitializeHlsl(HlslAnalysisContext context)` | `InitializeShader(ShaderAnalysisContext context)` |
| `HlslAnalysisContext` | `ShaderAnalysisContext` |
| `HlslNodeAnalysisContext<TNode>` | `ShaderNodeAnalysisContext<TNode>` |

The namespace (`Shaderlyn.Semantics.Analysis`) and usage remain unchanged.

```csharp
// 0.2.1
public sealed class NoHalfAnalyzer : HlslRuleAnalyzer
{
    protected override void InitializeHlsl(HlslAnalysisContext context) { ... }
}

// 0.3.0
public sealed class NoHalfAnalyzer : ShaderRuleAnalyzer
{
    protected override void InitializeShader(ShaderAnalysisContext context) { ... }
}
```

## Shared C-family types

The lexer, preprocessor, and most of the syntax tree (expressions, statements, functions, structs, and variables) are shared across C-family languages such as GLSL, not just HLSL, so they were moved into a new `Shaderlyn.CFamily` package.
Because `Shaderlyn.Hlsl` references `Shaderlyn.CFamily`, you do not need to add an extra package reference.

### Type names

Types that are not HLSL-specific had the `Hlsl` prefix removed:

| 0.2.1 | 0.3.0 |
| --- | --- |
| `HlslSyntaxToken` | `ShaderSyntaxToken` |
| `HlslSyntaxKind` | `ShaderSyntaxKind` |
| `HlslSyntaxTrivia` | `ShaderSyntaxTrivia` |
| `HlslLexer` | `ShaderLexer` |
| `HlslIncludeCache` | `IncludeCache` |
| `HlslTokenCache` | `TokenCache` |
| `HlslSyntaxNode` | `ShaderSyntaxNode` |
| `HlslNodeOrToken` | `ShaderNodeOrToken` |
| `HlslNodeOrTokenEntry` | `ShaderNodeOrTokenEntry` |
| `HlslCompilationUnitSyntax` | `CompilationUnitSyntax` |
| `HlslDeclarationSyntax` | `DeclarationSyntax` |
| `HlslExpressionSyntax` | `ExpressionSyntax` |
| `HlslStatementSyntax` | `StatementSyntax` |
| `HlslTypeSyntax` | `TypeSyntax` |
| `HlslAttributeSyntax` | `AttributeSyntax` |
| `HlslLiteral` / `HlslLiteralKind` | `ShaderLiteral` / `ShaderLiteralKind` |
| `HlslSyntaxFacts` | `ShaderSyntaxFacts` |

Other syntax nodes (`InvocationExpressionSyntax`, `FunctionDeclarationSyntax`, and so on) kept the same names and only moved namespaces.

### Namespaces

Update your `using` directives as follows:

| Type | 0.2.1 | 0.3.0 |
| --- | --- | --- |
| `ShaderSyntaxToken` / `ShaderSyntaxKind` / `ShaderSyntaxTrivia` | `Shaderlyn.Hlsl.Syntax` | `Shaderlyn.CFamily.Syntax` |
| `ShaderLexer` | `Shaderlyn.Hlsl.Parsing` | `Shaderlyn.CFamily.Syntax` |
| Syntax tree nodes (`ShaderSyntaxNode` and derived types), `ShaderLiteral`, `ShaderSyntaxFacts` | `Shaderlyn.Hlsl.Syntax` | `Shaderlyn.CFamily.Syntax` |
| `ConstantBufferDeclarationSyntax` / `NamespaceDeclarationSyntax` (HLSL-only nodes) | `Shaderlyn.Hlsl.Syntax` | Unchanged |
| All types in `Shaderlyn.Hlsl.Preprocessing` (`PreprocessorOptions`, `PragmaDirective`, `IIncludeResolver`, and so on) | `Shaderlyn.Hlsl.Preprocessing` | `Shaderlyn.CFamily.Preprocessing` |

The type representing a parsed shader tree is now `ShaderSyntaxTree` (`Shaderlyn.CFamily.Syntax`).
`HlslSyntaxTree` is now a static class providing only the HLSL parse entry points (`HlslSyntaxTree.Parse`), returning `ShaderSyntaxTree`.
HLSL-specific metadata on the tree is accessed via `tree.Hlsl()` (`Shaderlyn.Hlsl.Parsing`):

| 0.2.1 | 0.3.0 |
| --- | --- |
| `HlslSyntaxTree tree = HlslSyntaxTree.Parse(...)` | `ShaderSyntaxTree tree = HlslSyntaxTree.Parse(...)` |
| `program.Tree.CompileTargets` | `program.Tree.Hlsl().CompileTargets` |
| `program.Tree.Dialects` / `LanguageVersion` / `Features` | `program.Tree.Hlsl().Dialects` / `LanguageVersion` / `Features` |

`Root`, `PreprocessResult`, `Pragmas`, `Diagnostics`, `Text`, and `UnanalyzedIdentifiers` remain directly accessible on the tree.

For most rules, replacing `using Shaderlyn.Hlsl.Syntax;` with `using Shaderlyn.CFamily.Syntax;` is sufficient
(keep both if you use `cbuffer` or `namespace` nodes).

### HLSL compiler and version settings

HLSL compiler and version settings on `PreprocessorOptions` (`Dialects`, `LanguageVersion`, `CompileTargets`, `DialectName`, `Features`) were moved into `HlslLanguageOptions` (`Shaderlyn.Hlsl.Parsing`), passed via `PreprocessorOptions.Language`:

```csharp
// 0.2.1
PreprocessorOptions options = new() { LanguageVersion = HlslLanguageVersion.Hlsl2021 };
options = options with { Dialects = [HlslDialect.Fxc] };
HlslLanguageVersion version = options.LanguageVersion;

// 0.3.0
PreprocessorOptions options = new() { Language = new HlslLanguageOptions { LanguageVersion = HlslLanguageVersion.Hlsl2021 } };
options = options.WithHlsl(h => h with { Dialects = [HlslDialect.Fxc] });
HlslLanguageVersion version = options.Hlsl().LanguageVersion;
```

`options.Hlsl()` returns the default options (FXC) when none are set.
When modifying compiler or HLSL version settings in a custom environment (`IHlslEnvironment`), use `WithHlsl` on the incoming options so settings provided by other layers (such as `DialectName`) are preserved.

## Environments

This section applies to authors of custom environments (custom engines). It does not affect custom rule authors.

The environment interface was split into the language-agnostic `IShaderEnvironment` and the HLSL-specific `IHlslEnvironment`.
`IHlslEnvironment` extends `IShaderEnvironment` with HLSL parsing support and can be implemented just as before.
Its required members are unchanged (the new `Parse` method has a default implementation on `IHlslEnvironment`, so you do not need to implement it).

Renamed types:

| 0.2.1 | 0.3.0 |
| --- | --- |
| `HlslCompilationUnit` | `ShaderCompilationUnit` |
| `HlslEntryPoint` | `ShaderEntryPoint` |

Updated consumer types:

| 0.2.1 | 0.3.0 |
| --- | --- |
| `compilation.Environment` (`IHlslEnvironment`) | `compilation.Environment` (`IShaderEnvironment`) |
| `Func<IHlslEnvironment>` on `HostEnvironment` | `Func<IShaderEnvironment>` (lambdas returning `IHlslEnvironment` remain valid) |

If your custom environment implements `IShaderEnvironment` directly, you must also implement `TypeSystem` (the language's type system: types and built-in functions).
If you implement `IHlslEnvironment`, it provides the HLSL type system by default, so you do not need to implement it.

## Types and built-in functions

The `Hlsl` prefix was removed from language-agnostic type classification and shape types (handled automatically by the migration script).
Classification helpers (`IsNumeric`, `IsTexture`, `IsTextureOrSampler`) moved to `ShaderTypeClassExtensions`. If you call them as extension methods (`typeClass.IsTexture()`), no change is needed.

| 0.2.1 | 0.3.0 |
| --- | --- |
| `HlslTypeClass` | `ShaderTypeClass` |
| `HlslNumericShape` | `ShaderNumericShape` |
| `HlslNumericKind` | `ShaderNumericKind` |

Added `compilation.TypeSystem` (`ShaderTypeSystem`) for querying type names, conversions, and built-in functions.
`HlslTypeClassifier`, `HlslConversion`, and `HlslIntrinsics` are still available, but they are hardcoded to HLSL.
If you want a rule to work on non-HLSL languages (such as GLSL, added in 0.3.0), query `compilation.TypeSystem` instead:

```csharp
// 0.2.1
HlslTypeClassifier.TryDescribeNumeric(typeName, out HlslNumericShape shape);

// 0.3.0 (works for any language)
compilation.TypeSystem.TryDescribeNumeric(typeName, out ShaderNumericShape shape);
```
