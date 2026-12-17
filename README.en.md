<p align="center">
  <img src="docs/images/icon.png" alt="Shaderlyn" width="160">
</p>

# Shaderlyn

[日本語](README.md) | English

A static analysis tool for shaders supporting multiple engines and shader languages.
It analyzes conditional compilation (`#if` branches and keyword combinations), and its custom rule architecture is modeled after Roslyn.

| Environment | Target | Checks |
| --- | --- | --- |
| [Unity](docs/en/guide/environments/unity.md) | ShaderLab and HLSL (`.shader`, `.compute`) | Checks property-to-HLSL mappings and keyword combinations such as `multi_compile` |
| [Plain HLSL](docs/en/guide/environments/hlsl.md) | HLSL compiled directly with DXC (DirectX 12 engines, etc., `.hlsl`) | Checks declarations, types, and function calls |
| [Unreal Engine](docs/en/guide/environments/unreal.md) | `.usf`, `.ush` | Resolves virtual paths (`/Engine/...`, etc.) and models permutations as shader variants |
| [GLSL](docs/en/guide/environments/glsl.md) | `.vert`, `.frag`, `.comp`, etc. | Reports the same errors as glslang |
| [Godot](docs/en/guide/environments/godot.md) | `.gdshader`, `.gdshaderinc` | Reports the same errors as Godot 4 |
| [Slang](docs/en/guide/environments/slang.md) | `.slang` | Reports the same errors as slangc |
| [WGSL](docs/en/guide/environments/wgsl.md) | `.wgsl` | Reports the same errors as naga (wgpu) |

You can also analyze shaders for custom engines by adding your own environment ([Environments](docs/en/guide/environments.md)).
Shaderlyn runs from the CLI, VS Code extension, Visual Studio extension, Rider plugin, and GitHub Actions, and supports custom analysis rules.

## Features

### 1. Analyzes shader files and reports diagnostics at info / warning / error levels

In addition to syntax errors, Shaderlyn reports code that compiles but may contain bugs. Diagnostics have three severity levels: `error`, `warning`, and `info`.

In the following code, the `Color` property `_BaseColor` (expected to be a `float4`) is declared as `float`. Because implicit conversion occurs, it compiles without error.

```shaderlab
Shader "Custom/Lit"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Pass
        {
            HLSLPROGRAM

            // ...

            CBUFFER_START(UnityPerMaterial)
                float _BaseColor; // Color property declared as float
            CBUFFER_END

            // ...

            ENDHLSL
        }
    }
}
```

Shaderlyn reports:

```
Assets/Shaders/Lit.shader(5:21): warning SL1003: Property '_BaseColor' is Color, but declared as 'float' in HLSL. A vector type such as float4 / half4 is required.
```

It also reports potential typos in tag values, unused symbols, and more.
See [Rules](docs/en/rules/README.md) for the complete list of diagnostics.

For Unity, Shaderlyn determines per pass and per graphics API whether FXC or DXC (HLSL 2018) compiles the shader, matching the Unity version.
It reports shaders that cannot run on DX11 due to `#pragma use_dxc` / `#pragma require` (`UN0203`), and syntax unsupported by the selected compiler (such as using `int64_t` with FXC, `HL0003`).
See [Unity environment: Shader compilers](docs/en/guide/environments/unity.md#shader-compilers) for the selection table.
Beyond Unity, you can select an environment in the configuration file to analyze HLSL compiled directly with DXC, Unreal Engine, or custom engine shaders.

### 2. Variant-aware analysis across `#if` branches

The following code works when `_A && _C` is enabled, but `a` does not exist when `_B` is enabled, and `b` does not exist when `_A` is enabled.

```hlsl
float ReturnFloat()
{
    #pragma multi_compile _A _B
    #pragma multi_compile _C _D

    #if defined(_A)
    float a = 1.0;
    #elif defined(_B)
    float b = 0;
    #endif

    #if defined(_C)
    a = 5;
    #elif defined(_D)
    b = 2;
    #endif

    return a;
}
```

Shaderlyn tracks the `#if` and keyword conditions under which each declaration and variable is active, and reports errors that occur only in specific variants.

```
D:\...\Shader.shader(68:17): error CF0310: 'a' is not declared when !_A && _C.
 68 |                 a = 5;
    |                 ^

D:\...\Shader.shader(70:17): error CF0310: 'b' is not declared when (_A && !_C && _D) || (!_B && !_C && _D).
 70 |                 b = 2;
    |                 ^

D:\...\Shader.shader(73:24): error CF0310: 'a' is not declared when !_A.
 73 |                 return a;
    |                        ^

Analyzed 1 file: 3 errors, 0 warnings, 0 info
```

For branches that cannot be handled directly by variant-aware analysis, Shaderlyn separately expands variants with symbols enabled up to a limit (default 8).

How it works: [Conditional compilation](docs/en/guide/conditional-compilation.md)

### 3. Add custom rules in a Roslyn-like style

You can write custom analysis rules for your project's conventions.

- Writing custom rules: [docs/en/custom-rules/tutorial.md](docs/en/custom-rules/tutorial.md)
- Custom rule cookbook: [docs/en/custom-rules/cookbook.md](docs/en/custom-rules/cookbook.md)

Example custom rule that forbids the `half` type:

```csharp
public sealed class NoHalfAnalyzer : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [MyRules.NoHalf];

    protected override void InitializeShader(ShaderAnalysisContext context)
    {
        context.RegisterNodeAction<TypeSyntax>(c =>
        {
            if (c.Node.Name.StartsWith("half", StringComparison.Ordinal))
            {
                c.ReportDiagnostic(MyRules.NoHalf, c.Node.Name);
            }
        });
    }
}
```

### 4. Editor integration

Diagnostics appear directly in VS Code, Visual Studio, and Rider.
You can also point the editor to a language server built with your custom rules to display custom diagnostics.

VS Code extension language server usage: [editors/vscode/README.md](editors/vscode/README.md)

Visual Studio extension: [editors/visualstudio/README.md](editors/visualstudio/README.md) / Rider plugin: [editors/rider/README.md](editors/rider/README.md)

![Diagnostics shown as squiggles and in the Problems panel in VS Code](./editors/vscode/images/error_hide.png)

*Screenshot (Japanese UI): Problems panel shows `HL0351` ("Function 'NoReturn' has return type 'float', but does not return a value."), with the inactive `#if defined(NO_DEFINED)` block dimmed.*

### 5. CI integration

Set `--format` to `json`, `sarif`, or `github` to integrate directly with CI pipelines.

Example using a GitHub Actions self-hosted runner on pull requests: [docs/en/guide/ci-setup.md](docs/en/guide/ci-setup.md)

![Diagnostics displayed as annotations on a PR diff](./docs/images/format-github.png)

*Screenshot (Japanese UI): Three PR annotations on line 58 for `COOK0007` ("Literal is too large": `1000.1`, `100000000.0`, and `10000000000000000000000000000000.0` exceed `1000`).*

## Installation and usage

### 1. CLI

For full details, see [docs/en/guide/cli-usage.md](docs/en/guide/cli-usage.md).

Download and extract the archive for your platform from the [releases page](https://github.com/OmojiP/shaderlyn/releases), and place `shaderlyn` on your `PATH`.
Archive names per platform, PATH setup, and building from source are covered in [CLI usage](docs/en/guide/cli-usage.md#1-installation).

```bash
shaderlyn --version

# Basic run
shaderlyn /.../UnityProject/Assets --unity-project /.../UnityProject
```

#### Common command-line options

| Option | Description |
| --- | --- |
| `--unity-project <path>` | Root of the Unity project. Required to resolve headers under packages |
| `--format <format>` | Output format: `text` (default), `json`, `sarif`, `github` |
| `--error-on <severity>` | Failure threshold for exit code: `info`, `warning` (default), `error` |
| `--min-severity <severity>` | Minimum severity to display: `info` (default), `warning`, `error`. Does not affect exit code |
| `--config <path>` | Path to configuration file (searches for `.shaderlyn.yaml` when omitted) |
| `--baseline <path>` | Baseline file used to suppress pre-existing diagnostics |
| `--cache <path>` | Cache file used to skip re-analyzing unchanged files |
| `-o, --output <path>` | Output file path for diagnostic results |
| `--list-rules` | Lists all implemented rules |

### 2. GitHub Actions

See [CI setup](docs/en/guide/ci-setup.md) for setup instructions.

![Diagnostics displayed as annotations on a PR diff](docs/images/format-github.png)

*Screenshot (Japanese UI): Three PR annotations on line 58 for `COOK0007` ("Literal is too large": `1000.1`, `100000000.0`, and `10000000000000000000000000000000.0` exceed `1000`).*

### 3. VS Code extension

Search for **Shaderlyn** in the VS Code Extensions view and install it ([Marketplace](https://marketplace.visualstudio.com/items?itemName=OmojiP.shaderlyn)).

Installation and options: [editors/vscode/README.md](editors/vscode/README.md#installation)

![Fixing a typo with a quick fix](./editors/vscode/images/typo.gif)

*Screenshot (Japanese UI): Quick Fix menu on `"Opaqeu"` showing "Change to `"Opaque"`" and "Suppress `SL1012` on this line".*

| Feature | Description |
| --- | --- |
| Analysis | ShaderLab-only checks as you type; full HLSL consistency checks on open and save |
| Hover | Property-to-HLSL mappings, expression types, macro expansions, constant buffer layouts, `#pragma` meanings |
| Navigation & completion | Go to definition (`F12`), find references (`Shift+F12`), rename (`F2`), completion, signature help |
| Quick fixes | Typo fixes, inserting suppression comments |
| Standalone HLSL | Analyzes `.hlsl` / `.cginc` / `.hlslinc` / `.compute` files; select `#ifdef` symbols from the top-right button to check inside conditional branches |
| Inactive regions | Dims `#if` / `#ifdef` blocks that are false in every variant (branches enabled by a symbol variant are not dimmed) |

### 4. Visual Studio extension

Supports Visual Studio 2022 (17.14 and later) and Visual Studio 2026. Search for **Shaderlyn** in **Manage Extensions** and install it ([Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=OmojiP.shaderlyn-visualstudio)).
It provides diagnostics, quick fixes, hover, completion, and go to definition just like the VS Code extension (inactive region dimming and symbol selection are VS Code only).
If HLSL Tools is installed, Shaderlyn works alongside HLSL Tools for `.hlsl` and related files.

Installation and settings: [editors/visualstudio/README.md](editors/visualstudio/README.md)

### 5. Rider plugin

Supports Rider 2026.3 and later. Open **Settings** > **Plugins** > **Marketplace**, search for **Shaderlyn**, and install it (JetBrains Marketplace).
It provides diagnostics and quick fixes, while Rider's built-in shader support handles hover and completion.

Installation and settings: [editors/rider/README.md](editors/rider/README.md)

## Team and CI workflows

### Detect only newly introduced errors

Freeze existing diagnostics and report only newly introduced ones (see [CLI usage: 6. Baseline](docs/en/guide/cli-usage.md#6-baseline)).

```bash
shaderlyn Assets --write-baseline .shaderlyn-baseline.json   # Record existing diagnostics
shaderlyn Assets --baseline .shaderlyn-baseline.json         # Compare against the baseline
```

### Suppress diagnostics with comments

Suppress intentional exceptions with inline comments (see [Configuration: Suppression comments](docs/en/guide/configuration.md#suppression-comments)).

```hlsl
// shaderlyn-disable-next-line SL1003 Reason comment
half _Color;
```

### Add custom rules

Implement project-specific conventions in C# as custom rules.
See [Writing custom rules](docs/en/custom-rules/tutorial.md) for a step-by-step walkthrough.

```csharp
ImmutableArray<DiagnosticAnalyzer> analyzers =
[
    .. BuiltInAnalyzers.All,      // Built-in rules
    new NoHalfAnalyzer(),         // Custom rule
];

return (int)await Shaderlyn.Cli.Program.RunAsync(args, analyzers, Console.Out, Console.Error);
```

## Built-in static analysis rules

See [docs/en/rules/](docs/en/rules/) for the full list and per-rule explanations.

## Documentation

See [docs/en/README.md](docs/en/README.md) (or the bilingual hub at [docs/README.md](docs/README.md)) for documentation organized by audience.

| Audience | Where to start |
| --- | --- |
| Using the tool | [CLI usage](docs/en/guide/cli-usage.md) / [Configuration](docs/en/guide/configuration.md) / [Environments](docs/en/guide/environments.md) / [Migrating to 0.2](docs/en/guide/migration-0.2.md) / [Migrating to 0.2.1](docs/en/guide/migration-0.2.1.md) / [Migrating to 0.3.0](docs/en/guide/migration-0.3.0.md) / [Migrating to 0.3.1](docs/en/guide/migration-0.3.1.md) |
| Using in CI or editors | [CI setup](docs/en/guide/ci-setup.md) / [VS Code extension](editors/vscode/README.md) / [Visual Studio extension](editors/visualstudio/README.md) / [Rider plugin](editors/rider/README.md) |
| Troubleshooting | [Troubleshooting](docs/en/guide/troubleshooting.md) |
| Writing custom rules | [Tutorial](docs/en/custom-rules/tutorial.md), then [Guide](docs/en/custom-rules/guide.md) / [Cookbook](docs/en/custom-rules/cookbook.md) / [API reference](docs/en/custom-rules/api-reference.md) |
| Contributing | [Contributing](CONTRIBUTING.en.md) |
| Reporting vulnerabilities | [Security](SECURITY.en.md) |

## License

[MIT License](LICENSE)

The intrinsic function tables are generated from DirectXShaderCompiler data. Its copyright notice and license are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
