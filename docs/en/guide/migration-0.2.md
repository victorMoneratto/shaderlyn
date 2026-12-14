# Migrating from 0.1 to 0.2

[日本語](../../guide/migration-0.2.md) | English

This page summarizes what needs to be updated when upgrading from 0.1.x to 0.2.0.
For the full list of changes, see the [CHANGELOG](../../../CHANGELOG.en.md).

> In 0.3.1, rules shared across C-family languages were renumbered from `HL` to `CF`. The `HL` IDs on this page are from before that change.
> For the current IDs, see the mapping table in [Migrating from 0.3.0 to 0.3.1](migration-0.3.1.md).

## Contents

- [Do you need to make changes?](#do-you-need-to-make-changes)
- [New diagnostics](#new-diagnostics)
- [Diagnostic messages](#diagnostic-messages)
- [Configuration file](#configuration-file)
- [CLI and CI](#cli-and-ci)
- [VS Code extension](#vs-code-extension)
- [Custom rules](#custom-rules)
- [Custom CLI and language server](#custom-cli-and-language-server)
- [Using environments other than Unity](#using-environments-other-than-unity)

## Do you need to make changes?

**Diagnostics reported in 0.1.1 keep the same IDs and locations.** Existing baselines continue to work as-is (matching uses the content of the reported line, not the message text).
**Most diagnostic messages were revised** ([see below](#diagnostic-messages)). If you match the output `message` string directly, you will need to update those checks.

Because Shaderlyn now determines which compiler (FXC or DXC) compiles each pass, some new diagnostics are reported and some previous false positives are no longer reported ([see below](#new-diagnostics)).
On Unity's built-in shaders, the diagnostic IDs and locations are identical to 0.1.1 (529 diagnostics; only the message wording changed).

| Usage | Required changes |
| --- | --- |
| Using the CLI, GitHub Action, or VS Code extension | If `profile` is set in your config file, move it under the `unity:` section ([see below](#configuration-file)). No other changes are required |
| Writing custom rules | If your rules access Unity-specific information (`Properties`, `Pass`, the ShaderLab syntax tree, or the profile), update how they retrieve it ([see below](#custom-rules)) |
| Building a custom CLI or language server with custom rules | None. Calls to `Program.RunAsync` and `ShaderLanguageServer` work as in 0.1 |

## New diagnostics

These diagnostics were added for the Unity environment in 0.2. All of them are based on measured behavior across Unity 2022.3 through 6.6.

| ID | Description |
| --- | --- |
| [HL0003](../rules/HL0003.md) | Types such as `int64_t` / `float32_t` / `float16_t` in code compiled by FXC, global variables of an `interface` type, `uniform` parameters on entry-point functions compiled by DXC, and `enum` in a `#pragma use_dxc` pass that still falls back to FXC on DX11 |
| [HL0346](../rules/CF0406.md) | `++` / `--` on a struct compiled by DXC |
| [HL0348](../rules/HL0348.md) | `++` / `--` on a struct compiled only by FXC (no error, silently does nothing) |
| [UN0201](../rules/UN0201.md) | `#pragma use_dxc` / `require` directive is ignored (such as `use_dxc d3d12`) |
| [UN0203](../rules/UN0203.md) | Compiler directive that stops working on DX11 (missing keyword condition, a `require` that needs DXC, and so on) |
| [UN0204](../rules/UN0204.md) | Directives whose compiler selection changes depending on the Unity version (`never_use_dxc` combined with a `require` that needs DXC) |
| [UN0202](../rules/UN0202.md) | Notice about compiler selection directives (only reported when the Unity version is known) |
| [UN0205](../rules/UN0205.md) | `half` in a constant buffer in a pass with 16-bit types enabled |
| [UN0101](../rules/UN0101.md) | `#pragma once` (ignored by Unity, causing redefinition errors when included twice) |
| [UN0001](../rules/UN0001.md) | File saved as UTF-16 (Unity cannot load it even with a BOM) |
| [HL0354](../rules/HL0354.md) | (Info) Variable declared in a `for` initializer is used outside the loop (prevents migrating to HLSL 2021) |

Diagnostics no longer reported (0.1 false positives): `class` / `interface` declarations (valid in all dialects), and `enum` in passes compiled by DXC via `#pragma use_dxc` or similar.

Diagnostics with changed counts: syntax errors (`HL0001`) are now reported only once per location. In 0.1, parser recovery could emit multiple errors at the same location.
An undefined function-like macro (`DECLARE_TEX(_Main);`) now produces a single diagnostic explaining that cause.

**The default target graphics APIs are DX11 and DX12.** If your project targets only DX12 and you see DX11-specific diagnostics, pass the project path with `--unity-project` (which reads the Windows APIs from `ProjectSettings.asset`) or specify them in your configuration file:

```yaml
unity:
  version: 6.3              # Read from ProjectSettings/ProjectVersion.txt if omitted
  graphics-apis: [dx12]
```

## Diagnostic messages

In 0.2, the wording of most diagnostic messages was revised. IDs, locations, and severities did not change. The main changes are:

- Configuration conditions are prefixed with a configuration label (for example, `'x' is not declared in configuration: _FOG && _SHADOWS.`)
- Sentence endings were standardized and fix guidance was made shorter and more specific
- Examples (0.1.1 -> 0.2):
  - `HL0331`: `Symbol '_EMISSION' is declared, but does not appear in any condition.` -> `Symbol '_EMISSION' is not used in any preprocessor condition.`
  - `HL0312`: `float2 has no 'z'. Only x, y are available.` -> `Component z does not exist on float2. Available components are x, y.`
  - `HL0006`: `Configuration with ... enabled was not checked. Branches split by this symbol were not read.` -> `Configuration with ... enabled was not analyzed.`
  - `HL0321` / `TOOL0004`: Now include the reason resolution failed (missing project path, outside the allowed search roots, and so on) along with how to fix it
  - `UN0201`: Directives from 0.1's `UN0201` that stop working on DX11 were split into [UN0203](../rules/UN0203.md), and combinations whose outcome depends on the Unity version were split into [UN0204](../rules/UN0204.md)

In text output, each sentence is printed on its own line. In JSON and SARIF output, `message` remains a single string.

## Configuration file

Because `profile` is specific to the Unity environment, move it under the `unity:` section:

```yaml
# 0.1
version: 1
profile: urp

# 0.2
version: 1
unity:
  profile: urp
```

> **CI may fail if you do not move it.**
> Top-level `profile` is still loaded, but it emits a warning (`TOOL0003`) asking you to move it.
> Under the default `--error-on warning`, that warning causes exit code `1`. Move it before upgrading.

Settings corresponding to `--unity-project` and `--unity-editor` can also be written as `project` and `editor` under `unity:` (new in 0.2; no migration required).

## CLI and CI

- Added `--min-severity` and the [`report: min-severity`](configuration.md#report) config option to filter reported diagnostics by severity.
  Filtering output does not change the exit code (`--error-on` still considers filtered-out diagnostics)
- Existing CLI options continue to work as before. `--profile`, `--unity-project`, and `--unity-editor` are now Unity-specific, but behave identically under the default Unity environment
- The `--cache` cache detects the tool version change and rebuilds automatically. You do not need to delete it manually
- Existing GitHub Action inputs remain unchanged. A new `environment` input was added for non-Unity environments

## VS Code extension

The extension and language server are upgraded together (bundled in the Marketplace extension).
If you use a custom language server via `shaderlyn.serverPath`, rebuild your language server against 0.2 as well.

Even if the extension and server versions differ, Unity shaders continue to work as before.
With a 0.1 extension and a 0.2 server, features added for non-Unity environments (opening `.usf` / `.ush` / `.hlsli` files, and displaying valued symbols as `QUALITY = 2`) will not work.

## Custom rules

Unity-specific types and APIs were moved into a separate `Shaderlyn.Unity` package.
**If your custom rules inspect Unity-specific information, add a reference to `Shaderlyn.Unity`.** (Projects referencing `Shaderlyn.Cli` already get it transitively.)

```xml
<PackageReference Include="Shaderlyn.Semantics" Version="0.2.0" />
<PackageReference Include="Shaderlyn.Unity" Version="0.2.0" />
```

### API mapping

| 0.1 | 0.2 |
| --- | --- |
| `compilation.Properties` | `compilation.GetUnity()?.Properties` |
| `compilation.ShaderLabTree` | `compilation.GetUnity()?.Tree` |
| `compilation.ShaderName` / `Profile` / `IsStandaloneHlsl` | Same-named members on `compilation.GetUnity()` |
| `compilation.IsReferencedFromShaderLab(name)` / `IsDeclaredButNeverUsed(name)` / `CountIdentifierOccurrences(name)` / `GetMaterialConstantBuffers()` | Same-named methods on `compilation.GetUnity()` |
| `program.Pass` / `program.PassName` / `program.Block` / `program.IncludeBlocks` | Same-named members on `program.GetUnityBlock()` |
| `ShaderCompilation.Create(text, tree, options)` | `UnityCompilation.Create(text, tree, options)` |
| `ShaderCompilation.CreateForHlsl(text, options)` | `UnityCompilation.CreateForHlsl(text, options)` |
| `SemanticsOptions.Profile` / `UseFallbackMacros` | Same-named properties on `UnityOptions`, passed as the last argument to `UnityCompilation.Create` |
| `SemanticsOptions.DefaultPredefinedMacros` | `UnityOptions.DefaultPredefinedMacros` |

Some types also moved to different namespaces. Update your `using` directives accordingly:

| Type | 0.1 | 0.2 |
| --- | --- | --- |
| `PropertySymbol` / `ShaderPropertyKind` | `Shaderlyn.Semantics.Symbols` | `Shaderlyn.Unity` |
| `IRenderPipelineProfile` | `Shaderlyn.Semantics.Profiles` | `Shaderlyn.Unity.Profiles` |
| `ShaderSymbols` | `Shaderlyn.Hlsl.Preprocessing` | `Shaderlyn.Unity` |
| `SymbolGroup` | `Shaderlyn.Hlsl.Preprocessing` | Removed. Use `program.Variants` (`VariantSpace` / `VariantGroup` in `Shaderlyn.Core.Syntax`) |

### Migration examples

```csharp
// 0.1
foreach (PropertySymbol property in compilation.Properties)
{
    ...
}

// 0.2
// Returns null for models created in non-Unity environments (plain HLSL, Unreal). Do nothing in that case
if (compilation.GetUnity() is not { } unity)
{
    return;
}

foreach (PropertySymbol property in unity.Properties)
{
    ...
}
```

```csharp
// 0.1
string? pass = program.PassName;

// 0.2
string? pass = program.GetUnityBlock()?.PassName;
```

```csharp
// 0.1
ShaderCompilation compilation = ShaderCompilation.Create(text, tree, new SemanticsOptions { Profile = profile });

// 0.2
ShaderCompilation compilation = UnityCompilation.Create(text, tree, new SemanticsOptions(), new UnityOptions { Profile = profile });
```

**Make sure your rule does nothing when Unity data is absent.** In 0.2, the same rules run in non-Unity environments as well.
Throwing an exception when `GetUnity()` or `GetUnityBlock()` returns `null` will halt analysis on files in those environments.

Rules that inspect only HLSL code (expressions and declarations via `HlslRuleAnalyzer`) continue to work without changes across all environments.

### Testing

`ShaderRuleVerifier` (`Shaderlyn.Testing`) works the same way as before and analyzes in the Unity environment.
To test a rule in a non-Unity environment, create a compilation by passing an environment (such as `HlslEnvironment`) to `ShaderCompilation.Create` and run it with `AnalyzerDriver` (see [API Reference: Environments](../custom-rules/api-reference.md#environments)).

## Custom CLI and language server

`Program.RunAsync(args, analyzers, output, error)` and `new ShaderLanguageServer(connection, analyzers)` remain compatible with 0.1.
Additional overloads were added for registering custom engine environments (see [Cookbook: Custom Engine Environment](../custom-rules/cookbook.md#custom-engine-environments)).

## Using environments other than Unity

For plain HLSL compiled directly with DXC and for Unreal Engine, see [Environments](environments.md).
Sample configuration templates for each environment are available in [samples/environments](../../../samples/environments/).
