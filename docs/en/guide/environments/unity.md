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
- [Stages, color space, XR, and APIs](#stages-color-space-xr-and-apis)
- [Platform and settings macros](#platform-and-settings-macros)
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

## Stages, color space, XR, and APIs

Unity compiles each code block per stage (vertex, fragment, ray tracing, etc.) and defines only `SHADER_STAGE_*` for that stage.
Shaderlyn also checks both branches of `#ifdef SHADER_STAGE_FRAGMENT` and enables stage-scoped symbols such as `multi_compile_fragment` only in that stage.
Both branches are also checked for `UNITY_COLORSPACE_GAMMA` (Gamma color space) and for XR macros `STEREO_INSTANCING_ON` and `STEREO_MULTIVIEW_ON`.
When a project targets two or more graphics APIs, `SHADER_API_*` branches are checked per API as well.
`UNITY_COMPILER_DXC` is defined in variants compiled with DXC ([Shader compilers](#shader-compilers)).
If you define `SHADER_API_VULKAN`, `UNITY_PLATFORM_ANDROID`, `SHADER_API_MOBILE`, or similar with `--define`, only matching platform and API combinations are analyzed.
For details, see [Conditional Compilation](../conditional-compilation.md#31-parsing-condition-expressions).

## Platform and settings macros

Unity varies the macros defined in shaders depending on the platform, graphics API, and project settings.
Shaderlyn defines the following macros for each analyzed platform (`unity: platforms`, all platforms by default) and API pair.
When two or more pairs are active, branches for every pair are checked.

```yaml
unity:
  platforms: [windows, android, ios]
  graphics-apis:
    android: [vulkan]     # Uses project settings if omitted, or Unity defaults if not set
```

| Macro | Defined for |
| --- | --- |
| `SHADER_API_D3D11` (DX11 and DX12), `SHADER_API_VULKAN`, `SHADER_API_METAL`, `SHADER_API_GLCORE`, `SHADER_API_GLES3` | Per API. DX12 on Unity 6.6 also defines `SHADER_API_DX12` |
| `SHADER_API_DESKTOP` / `SHADER_API_MOBILE` | Windows and macOS / Android and iOS |
| `UNITY_PLATFORM_WINDOWS` / `UNITY_PLATFORM_OSX` / `UNITY_PLATFORM_ANDROID` / `UNITY_PLATFORM_IOS` | Per platform |
| `SHADER_API_GLES30` | GLES3 on Android |
| `UNITY_NO_CUBEMAP_ARRAY` | Android |
| `UNITY_FRAMEBUFFER_FETCH_AVAILABLE` | Metal, and GLES3 on Android |
| `UNITY_NEEDS_RENDERPASS_FBFETCH_FALLBACK` | Metal on macOS |
| `UNITY_PLATFORM_SUPPORTS_DEPTH_FETCH` | Non-Metal (Unity 6 and later) |
| `UNITY_NO_RGBM` | Mobile |
| `UNITY_ENABLE_REFLECTION_BUFFERS` | All |

Macros controlled by project settings:

| Setting | Macro |
| --- | --- |
| Lightmap encoding (Player Settings) | Low: `UNITY_LIGHTMAP_DLDR_ENCODING` on mobile, `UNITY_LIGHTMAP_RGBM_ENCODING` on desktop. Normal: `UNITY_LIGHTMAP_RGBM_ENCODING`. High: `UNITY_LIGHTMAP_FULL_HDR` |
| Normal map encoding (mobile only) | XYZ: `UNITY_NO_DXT5nm`. DXT5nm: `UNITY_ASTC_NORMALMAP_ENCODING` |
| Vulkan pretransform | `UNITY_PRETRANSFORM_TO_DISPLAY_ORIENTATION` for Vulkan on Android |
| Tier Standard shader quality | Low / Medium / High: `UNITY_PBS_USE_BRDF3` / `UNITY_PBS_USE_BRDF2` / `UNITY_PBS_USE_BRDF1` (Low on Android in 2022.3 also defines `UNITY_NO_FULL_STANDARD_SHADER`) |
| Tier features | Cascaded shadows disabled: `UNITY_NO_SCREENSPACE_SHADOWS`. Reflection probe box projection and blending: `UNITY_SPECCUBE_BOX_PROJECTION`, `UNITY_SPECCUBE_BLENDING`. Detail normal map: `UNITY_ENABLE_DETAIL_NORMALMAP`. Light Probe Proxy Volume: `UNITY_LIGHT_PROBE_PROXY_VOLUME`. Alpha-blended shadow dither mask: `UNITY_USE_DITHER_MASK_FOR_ALPHABLENDED_SHADOWS` |

- Settings are read from the project's `ProjectSettings.asset` and `GraphicsSettings.asset`, falling back to Unity's defaults when unspecified.
  Desktop defaults to High lightmap encoding and all tier features enabled with High quality.
  Mobile defaults to Low lightmap encoding, XYZ normal map encoding, all tier features disabled, and Low quality for Tier 1 and Medium quality for Tiers 2 and 3.
- Macros that vary across tiers (such as mobile BRDF quality) are checked across all tier branches.
  For macros other than BRDF quality, combinations not present in the tier settings (such as Tier 1 quality with a Tier 2 feature) are also checked.
  This verifies correctness under other tier configurations, though code that relies on relationships between tier settings may trigger false positives.
- XR modes (`STEREO_INSTANCING_ON`, `STEREO_MULTIVIEW_ON`) are enabled only for Windows, macOS, and Android.
  Building with XR enabled in Unity 6.3 produced XR variants for Windows and macOS, but not for iOS (ARKit).
- Loaded platforms and settings are displayed by `--env`.
- WebGL, WebGPU, Linux, visionOS, and consoles are not yet selectable as analysis platforms. Android XR multiview has not yet been measured in Unity.
- These mappings are verified against measurements from Unity 2022.3, 2023.2, 6.3, 6.4, 6.5, and 6.6 using ShaderProbePack.
  In Unity 2022.3 through 6.4, the Editor used the active platform's setting for lightmap encoding; because builds switch to the target platform before compiling, Shaderlyn uses each platform's own setting.

## Render pipeline

The default profile is `urp`, and you can choose from `urp`, `brp`, and `hdrp`. If omitted, Shaderlyn uses `hdrp` when the project's `Packages/manifest.json` includes HDRP and not URP.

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
| `#pragma raytracing` pass | DXC | DXC | DXC | DXC |
| GLES3 | Always FXC | Same as DX12, Vulkan, and Metal (`use_dxc gles3` also active) | Same | DXC with `use_dxc`; variants with DXC-requiring `require` or keywords are not compiled |
| OpenGL Core | Always FXC | Same | Same | FXC; variants with DXC-requiring `require` or keywords are not compiled |

- Unity version, target graphics APIs, and Shader Compiler Backend are read from the `--unity-project` directory and can be overridden in the configuration file
  ([configuration](../configuration.md#unity)). Loaded values are shown by `--env`.
- When the Unity version is unknown, Shaderlyn considers all version behaviors and omits version-dependent diagnostics (parts of UN0201 / UN0203, and UN0202).
- Passes compiled with DXC cannot run on DX11. Because errors on unusable APIs are not surfaced to users, syntax errors for those APIs are not reported.
- Ray tracing passes are compiled with DXC even if `never_use_dxc` is specified, and are not compiled for Vulkan or Metal (verified on 6.3 and 6.6).
  Shaderlyn treats them as usable only on DX12.
- APIs excluded by `#pragma only_renderers` or `exclude_renderers` do not compile that pass and are treated as unusable.
  Renderer name handling (verified on 2022.3 through 6.6):
  - `d3d11` refers to both DX11 and DX12. `dx12` refers to DX12 only starting in 6.6, and is unrecognized in 6.5 and earlier. `d3d12` is unrecognized in all versions.
  - An `only_renderers` directive containing only names Unity does not recognize is ignored.
  - When multiple `only_renderers` lines appear, only the last line takes effect; for `exclude_renderers`, all lines take effect.
  - Directives inside include files take effect via `#include` in 2022.3, and only via `#include_with_pragmas` in 2023.2 and later.
- `UNITY_COMPILER_DXC` is defined in variants compiled with DXC. When the same variant is compiled with both DXC and FXC (such as a 6.6 project using DXC only for DX12), both branches are checked.
- These rules are verified against 5,980 measured combinations across Unity 2022.3 through 6.6 (10 projects; DX11, DX12, Vulkan) collected with ShaderProbePack.

## Unity-only rules

ShaderLab rules (`SL`), Unity rules (`UN`), and URP rules (`URP`) are reported only in the Unity environment ([rule list](../../rules/README.md)).
Undeclared symbol checks ([CF0201](../../rules/CF0201.md)) flag uppercase names starting with an underscore (such as `_NORMALMAP`).

Variant symbols are read from `#pragma multi_compile`, `shader_feature`, and `dynamic_branch`, and entry points from `#pragma vertex`, `fragment`, `kernel`, and similar directives.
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
