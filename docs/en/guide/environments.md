# Using Shaderlyn by Environment

[日本語](../../guide/environments.md) | English

Shaderlyn analyzes shaders for Unity, plain HLSL compiled directly with DXC (such as DirectX 12 engines), Unreal Engine, GLSL, Godot, Slang, WGSL, and custom engines. The target engine and language mode is called an **environment**, selected via `environment` in `.shaderlyn.yaml`. This page summarizes environment configuration and differences. Analysis rules and output methods (CLI, VS Code extension, GitHub Actions) are shared across all environments.

Per-environment configuration templates and sample shaders to try out are available in [samples/environments](../../../samples/environments/). Copy a template and adjust it for your project to get started quickly.

## Table of contents

- [Choosing an environment](#choosing-an-environment)
- [Environment guides](#environment-guides)
- [What differs by environment](#what-differs-by-environment)
- [Custom engines](#custom-engines)
- [Using in CI](#using-in-ci)

## Choosing an environment

Set `environment` in `.shaderlyn.yaml`. Passing `--environment` on the command line takes precedence.

| `environment` | Target | Files discovered when passing a folder |
| --- | --- | --- |
| `unity` (default) | Unity ShaderLab and HLSL ([Unity](environments/unity.md)) | `.shader` / `.compute` |
| `hlsl` | Plain HLSL compiled directly with DXC ([Plain HLSL](environments/hlsl.md)) | `.hlsl` |
| `unreal` | Unreal Engine shaders ([Unreal Engine](environments/unreal.md)) | `.usf` |
| `glsl` | GLSL (OpenGL, Vulkan, GLSL ES; [GLSL](environments/glsl.md)) | Stage extensions (`.vert` / `.frag` / `.comp`, etc.) and `.glsl` |
| `godot` | Godot shading language (Godot 4; [Godot](environments/godot.md)) | `.gdshader` / `.gdshaderinc` |
| `slang` | Slang (slangc 2026; [Slang](environments/slang.md)) | `.slang` |
| `wgsl` | WGSL (WebGPU; [WGSL](environments/wgsl.md)) | `.wgsl` |
| (name registered by a custom host) | Custom engine ([below](#custom-engines)) | Defined by the host |

When no environment is set (neither `environment` nor `--environment`), Shaderlyn defaults to Unity, except that files with the following extensions are routed by extension:

| Extension | Environment | When an environment is explicitly set |
| --- | --- | --- |
| GLSL, Godot, Slang, and WGSL extensions (`.vert` / `.gdshader` / `.slang` / `.wgsl`, etc.) | That language's environment | Still analyzed in that language's environment if the configured environment does not collect that extension |
| `.usf` / `.ush` | Unreal Engine | Analyzed in the configured environment (`.usf` is HLSL, so any HLSL environment can analyze it) |

When passing a folder, `.ush` files (included headers) are not analyzed standalone. Because `.mesh` collides with Unity mesh assets, `.mesh` is not auto-detected as GLSL; set `environment: glsl` explicitly to analyze GLSL mesh shaders.

Included fragments (`.hlsli` / `.ush` / `.cginc`, etc.) are analyzed standalone only when passed explicitly.

Non-HLSL languages (GLSL, Godot, Slang, WGSL) are analyzed in their respective environments regardless of `environment`. For example, a `.wgsl` file inside a Unity project is still analyzed as WGSL. The sole exception is `.mesh` (GLSL mesh shaders), which is analyzed only when `environment: glsl` is specified because it overlaps with Unity's mesh asset extension.

```sh
shaderlyn Shaders --env      # Show which environment and files will be analyzed (without running analysis)
```

## Environment guides

| Guide | Contents |
| --- | --- |
| [Unity](environments/unity.md) | Specifying the project and Unity Editor, analyzing without `Library` (`--unity-generate`), render pipelines, and FXC vs. DXC selection |
| [Plain HLSL (DXC)](environments/hlsl.md) | Compilation units (`units:`) and configuration axes (`symbols:`), and syntax allowed by compiler and HLSL version |
| [Unreal Engine](environments/unreal.md) | Engine and project virtual paths, files generated from C++ (`--unreal-generate`), and analysis assumptions |
| [GLSL](environments/glsl.md) | glslang-equivalent checks, `glsl: target` (Vulkan / OpenGL), and stage / `#version` resolution |
| [Godot](environments/godot.md) | Godot 4.7.2-equivalent checks, `project.godot` and `res://`, and renderer resolution |
| [Slang](environments/slang.md) | slangc 2026.19-equivalent checks, `import` module resolution, `slang: target` / `unscoped-enums` / `experimental-features` / `generic-entry-points`, and current limitations |
| [WGSL](environments/wgsl.md) | naga 30-equivalent checks, features requiring `enable`, and differences from naga |

## What differs by environment

| | Unity | Plain HLSL / Unreal |
| --- | --- | --- |
| Configuration axes | `#pragma multi_compile` / `shader_feature` / `dynamic_branch` | `symbols:` in `.shaderlyn.yaml` |
| Entry points | `#pragma vertex` / `fragment` / `kernel`, etc. | `entry` in `units:` in `.shaderlyn.yaml` |
| Compiler and language version | Determined per Pass and API. Defaults to FXC; switches to DXC 2018 on `#pragma use_dxc`, etc. ([Unity](environments/unity.md#shader-compilers)) | `hlsl: compiler` and `hlsl: version` (Plain HLSL defaults to DXC 2021; Unreal determines per shader to match engine settings) |
| Undeclared symbols (`CF0201`) | Reports uppercase names starting with an underscore (`_NORMALMAP`) | Not reported (since symbols such as `_DEBUG` are commonly used in conditions) |
| Unity-only rules | `SL` / `UN` / `URP` | Not reported |
| Unity-only CLI options | `--profile` / `--unity-project` / `--unity-editor` | Error if specified |
| VS Code configuration selector | Symbols declared via `#pragma` | Symbols from `symbols:`; valued symbols select a value such as `QUALITY = 2` |

In GLSL, allowed syntax is determined by `#version` and extensions, configuration axes come from `symbols:`, and the entry point is `main` ([GLSL](environments/glsl.md)).

## Custom engines

For engines with custom syntax (such as engine-specific `#pragma` directives declaring variants), implement a custom environment in C# and register it in your custom CLI and language server just like custom rules. See [Rule Cookbook: Custom engine environments](../custom-rules/cookbook.md#custom-engine-environments).

Engines without custom syntax (compiling HLSL with DXC using different `-D` flags) can use [Plain HLSL](environments/hlsl.md) directly.

## Using in CI

The GitHub Action follows `environment` in `.shaderlyn.yaml`. If you do not use a configuration file, pass the `environment` input. Non-Unity environments do not need a Unity project's `Library/` folder and run directly on GitHub-hosted runners. Even for Unity, you can run on GitHub-hosted runners by generating required headers with `--unity-generate` and committing them to a private repository ([CI Setup: Running on a GitHub-hosted runner](ci-setup.md#1-running-on-a-github-hosted-runner)).

```yaml
- uses: OmojiP/shaderlyn/action@v0.3.6
  with:
    paths: Shaders
    environment: hlsl      # Defaults to environment in .shaderlyn.yaml if omitted
```
