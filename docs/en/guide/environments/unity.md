# Unity

[日本語](../../../guide/environments/unity.md) | English

Unity is the default environment. When no configuration file exists or `environment` is omitted, files are analyzed in the Unity environment
(GLSL, Godot, Slang, WGSL, and Unreal Engine `.usf` / `.ush` files choose their environment by file extension; see [Choosing an environment](../environments.md#choosing-an-environment)).
ShaderLab (`.shader`) and compute shaders (`.compute`) are analyzed after loading headers from the project's packages and the Unity Editor.

See [CLI usage](../cli-usage.md) for usage shared across environments (output formats, exit codes, baselines, etc.), and [configuration](../configuration.md#unity) for configuration file keys.

## Contents

- [Files analyzed](#files-analyzed)
- [Specifying the project](#specifying-the-project)
- [Unity Editor location](#unity-editor-location)
- [Analyzing on a machine without Library or Unity Editor](#analyzing-on-a-machine-without-library-or-unity-editor)
- [`#include` resolution](#include-resolution)
- [Render pipeline](#render-pipeline)
- [Shader compilers](#shader-compilers)
- [Unity-only rules](#unity-only-rules)
- [Configuration file example](#configuration-file-example)

## Files analyzed

When a folder is specified, Shaderlyn searches for `.shader` and `.compute` files.

```bash
shaderlyn Assets/Shaders --unity-project .
```

Because `.hlsl` and `.cginc` files are shader headers that may not be valid on their own, they are not analyzed directly when passing a folder.
Instead, they are checked in the context of each shader that includes them, and diagnostics are reported at the location inside the header.
Even if multiple shaders include the same header, duplicate diagnostics are deduplicated into one.
Headers from Unity and external packages (under `Library/PackageCache` or bundled with the Unity Editor) are not reported because you cannot edit them.

### Limit analysis to your own shaders

When analyzing a Unity project, pass `Assets` (or a subfolder under it).

Passing the project root causes Shaderlyn to analyze shaders bundled with Unity and external packages as well.

```bash
# Good
shaderlyn Assets/Shaders --unity-project .

# Bad (also analyzes Unity packages)
shaderlyn . --unity-project .
```

## Specifying the project

Pass the Unity project root with `--unity-project` (or `unity: project` in the configuration file) so Shaderlyn can find Unity headers and packages.

```bash
shaderlyn Assets --unity-project .
```

If omitted, Shaderlyn searches only installed Unity Editors on the machine and does not guess the project root.
As a result, `Assets/...`, `Packages/...`, and `../...` includes pointing above the target folder cannot be resolved.
These are reported via [CF0021](../../rules/CF0021.md) with the reason and any Unity project detected in a parent directory.
`--env` also displays the detected project and unresolved entries.

If no headers can be found, the following error is reported:

```
Assets/Shaders/Lit.shader(9:9): error TOOL0004: None of the included shader headers could be resolved ('Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl').
    To analyze as a Unity project, specify --unity-project "C:\Work\MyGame".
```

## Unity Editor location

Usually no configuration is needed. Shaderlyn reads the version from `ProjectSettings/ProjectVersion.txt` and looks in the default Unity Hub install path
(`C:\Program Files\Unity\Hub\Editor` on Windows).

If you changed the Unity Hub install location (for example, to another drive), Shaderlyn cannot find it automatically; pass the Editor's data folder with `--unity-editor`
(or `unity: editor` in the configuration file). Without it, bundled headers such as `UnityCG.cginc` cannot be resolved, and [CF0021](../../rules/CF0021.md) or [TOOL0004](../../rules/TOOL0004.md) will suggest passing `--unity-editor`.
Unity 6.3.26f1 and later store bundled headers under `Editor/Data/Resources/CGIncludes`. In all versions, pass `Editor/Data`.

```bash
# Windows
shaderlyn Assets --unity-project . --unity-editor "C:\Program Files\Unity\Hub\Editor\6000.0.30f1\Editor\Data"

# macOS
shaderlyn Assets --unity-project . --unity-editor "/Applications/Unity/Hub/Editor/6000.0.30f1/Unity.app/Contents"

# Linux
shaderlyn Assets --unity-project . --unity-editor "$HOME/Unity/Hub/Editor/6000.0.30f1/Editor/Data"
```

## Analyzing on a machine without Library or Unity Editor

On machines that have neither `Library` nor the Unity Editor installed (such as GitHub-hosted runners), package headers
(`Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl`, etc.) and `UnityCG.cginc` cannot be read.
With `--unity-generate`, you can pre-export only the headers needed for analysis and commit them to your repository so those machines can run analysis as well.

```bash
shaderlyn --unity-project . --unity-generate .shaderlyn/unity
```

```text
Shader files from the following packages will be generated:
  Unity Companion License (5):
    com.unity.render-pipelines.core
    com.unity.render-pipelines.universal
    ...
  Unity Editor headers (CGIncludes; C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Data)
Total: 475 file(s) (3.9 MB).
Check each package's license before committing generated files to a repository. Do not commit them to a public repository.
Proceed with generation? [y/n]
```

- Only includable package files (`.hlsl`, `.cginc`, `.hlsli`, etc.), `package.json`, license notices (`LICENSE.md`, etc.), and Unity Editor headers are exported.
  For a URP project this is around 4 MB (`Library/PackageCache` itself exceeds 1 GB).
- Before writing, Shaderlyn lists the packages and licenses and prompts for confirmation. Entering `n` writes nothing. In non-interactive environments (such as CI), pass `--yes`.
- Headers are copied from the Unity Editor matching the project version. If that version is not found, the command stops; install that version or pass `--unity-editor`.
- The destination must be an empty folder or a folder previously generated by `--unity-generate`. Existing files are deleted before regenerating.

Point `unity: generated` in your configuration file to the exported folder.

```yaml
version: 1
unity:
  generated: .shaderlyn/unity
```

- When `Library/PackageCache` and the matching Unity Editor are available, Shaderlyn reads them as usual. When they are not available, it falls back to the generated files.
- Diagnostics are not reported for the generated files (copies of Unity files).
- `--env` shows which source is being used under "Unity Editor".
- Regenerate whenever you update the Unity version or packages. If `ProjectVersion.txt`, `packages-lock.json`, or packages in `Library/PackageCache` change after generation,
  Shaderlyn prints a notice to stderr when analysis starts (or shows a notification in the VS Code extension) without stopping analysis.
  This check requires the project path (`--unity-project` or `unity: project`) for comparison. Without it, the generated files are still loaded, but staleness is not checked.
  ```text
  The files exported by --unity-generate (.../.shaderlyn/unity) do not match the project. The Unity version has changed (exported with 6000.3.26f1, currently 6000.3.30f1). Re-run --unity-generate.
  ```

> **Licensing note:** The exported files are copies of Unity package and Unity Editor files.
> Most Unity packages use the Unity Companion License, which permits copying and distributing them only for creating Unity content and requires keeping the license notices with the copies
> (`--unity-generate` copies `LICENSE.md` and similar files alongside the headers). Packages from the Asset Store or other sources follow their own licenses.
> Keep exported files in a private repository and review each package's license.

## `#include` resolution

`#include` follows Unity's resolution rules: relative to the file containing `#include`, relative to the shader file when inside a header (with a [UN0102](../../rules/UN0102.md) warning), `Assets/...` and `Packages/...` paths, and Editor bundled headers.

If you store headers in a location not covered by these rules, pass `--include-path` ([CLI usage: Additional `#include` search paths](../cli-usage.md#additional-include-search-paths)).
In most projects, `--unity-project` alone is sufficient.

```bash
shaderlyn Assets --unity-project . --include-path ../SharedShaderLibrary
```

In Unity, `#pragma once` has no effect (verified on Unity 2022.3, 6.3, and 6.6). Shaderlyn likewise ignores it in the Unity environment and reports [UN0101](../../rules/UN0101.md) when it appears.

## Render pipeline

The default profile is `urp`, and you can choose from `urp`, `brp`, and `hdrp`.

Support levels vary by pipeline:

| Profile | Support |
| --- | --- |
| `urp` | All rules (including URP0001 through URP0003) |
| `brp` | Common rules only; no BRP-only rules will be added (BRP is deprecated in Unity 6.5 and supported through 6.7) |
| `hdrp` | Common rules and SRP Batcher checks (URP0001 / URP0002) only |

Reported false positives are fixed for all profiles.

```bash
shaderlyn Assets --unity-project . --profile brp
```

## Shader compilers

Unity uses FXC by default and switches to DXC (HLSL 2018) per pass (or per kernel for compute shaders) and per graphics API.
Syntax availability per compiler and language version is listed in [Plain HLSL: Compiler and language versions](hlsl.md#compiler-and-language-versions).
Unity's DXC accepts `sampler2D` and `tex2D`. Shaderlyn's selection rules vary by Unity version:

| | 2022.3 | 2023.2 to 6.3 | 6.4 to 6.5 | 6.6+ |
| --- | --- | --- | --- | --- |
| `use_dxc` / `require` in included files | Active | Ignored | Ignored | Ignored |
| `use_dxc` (no API) | DXC including DX11 (unusable on DX11) | Same | Same | DXC on DX12 / Vulkan / Metal; FXC on DX11 |
| `use_dxc d3d11` | DXC on DX12 and DX11 | Same | Same | DXC on DX12 (deprecated) |
| `use_dxc dx12` | Ignored | Ignored | Ignored | DXC on DX12 |
| `use_dxc d3d12` | Ignored | Ignored | Ignored | Ignored |
| `require` values requiring DXC (12 total) | DXC (unusable on DX11) | Same | Same | Same |
| `require inlineraytracing` | Unknown value (FXC) | Not compiled | DXC | DXC |
| `never_use_dxc` with a DXC-requiring `require` | FXC | FXC | FXC | DXC |
| Variant with `UNITY_DEVICE_SUPPORTS_NATIVE_16BIT` | DXC | DXC | DXC | DXC |
| Variant with `UNITY_DEVICE_SUPPORTS_INLINE_RAY_TRACING` | FXC | DXC | DXC | DXC |
| Variant with `UNITY_DEVICE_SUPPORTS_WAVE_*` | DXC for compute shaders only | Same | Same | Same |
| Shader Compiler Backend set to DXC | - | - | - | DXC for that API (`never_use_dxc` takes precedence) |

- Unity version, target graphics APIs, and Shader Compiler Backend are read from the `--unity-project` directory and can be overridden in the configuration file
  ([configuration](../configuration.md#unity)). Loaded values are shown by `--env`.
- When the Unity version is unknown, Shaderlyn considers all version behaviors and omits version-dependent diagnostics (parts of UN0201 / UN0203, and UN0202).
- Passes compiled with DXC cannot run on DX11. Because errors on unusable APIs are not surfaced to users, syntax errors for those APIs are not reported.
- These rules are verified against 5,980 measured combinations across Unity 2022.3 through 6.6 (10 projects; DX11, DX12, Vulkan) collected with ShaderProbePack.

## Unity-only rules

ShaderLab rules (`SL`), Unity rules (`UN`), and URP rules (`URP`) are reported only in the Unity environment ([rule list](../../rules/README.md)).
Undeclared symbol checks ([CF0201](../../rules/CF0201.md)) flag uppercase names starting with an underscore (such as `_NORMALMAP`).

Variant axes are read from `#pragma multi_compile`, `shader_feature`, and `dynamic_branch`, and entry points from `#pragma vertex`, `fragment`, `kernel`, and similar directives.
`symbols:` and `units:` in the configuration file are not used.

## Configuration file example

```yaml
version: 1
environment: unity        # Optional
unity:
  profile: urp
  project: .
  # generated: .shaderlyn/unity   # When analyzing on a machine without Library or Unity Editor
```

A template is available in [samples/environments/unity](../../../../samples/environments/unity/).
