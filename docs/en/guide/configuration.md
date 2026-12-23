# Configuration

[日本語](../../guide/configuration.md) | English

Configure project-wide analysis settings such as rule severities, include search paths, and predefined macros in `.shaderlyn.yaml`. Source-level suppression comments and CLI baselines are configured outside `.shaderlyn.yaml` (see [Settings outside the configuration file](#settings-outside-the-configuration-file)).

# Configuration file `.shaderlyn.yaml`

For each analyzed file, Shaderlyn walks up parent folders and uses the nearest `.shaderlyn.yaml` (this applies to both the CLI and the VS Code extension). Placing a `.shaderlyn.yaml` inside a subfolder scopes those settings to files under that folder.

You can pass `--config <path>` to specify a file explicitly, or `--no-config` to disable searching for configuration files.

## Example

Below is an example for Unity. Templates for plain HLSL, Unreal Engine, and other environments are available in [samples/environments](../../../samples/environments/).

```yaml
version: 1

unity:
  profile: urp
  project: .         # Unity project root. Same as --unity-project

include-paths:
  - Assets/ShaderLibrary

defines:
  - _NORMALMAP
  - SHADER_API_D3D11=1

rules:
  SL1001: error      # Treat properties without a matching HLSL declaration as errors
  SL1004: none       # Disable unused property diagnostics
  COOK0030:
    severity: warning
    options: { maxParameters: 4 }   # Options passed to a custom rule that reads options
```

## Key reference

| Key             | Description                                                                                                                                                                                                 |
| --------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `version`       | Configuration schema version. Currently `1`                                                                                                                                                                 |
| `environment`   | Target environment: `unity` (default) / `hlsl` (plain HLSL compiled directly with DXC) / `unreal` / `glsl` / `godot` / `slang` / `wgsl`                                                                     |
| `unity`         | Unity environment settings ([below](#unity))                                                                                                                                                                |
| `unreal`        | Unreal Engine environment settings ([below](#unreal))                                                                                                                                                       |
| `hlsl`          | Plain HLSL environment settings ([below](#hlsl))                                                                                                                                                            |
| `glsl`          | GLSL settings ([below](#glsl))                                                                                                                                                                              |
| `godot`         | Godot settings ([below](#godot))                                                                                                                                                                            |
| `slang`         | Slang settings ([below](#slang))                                                                                                                                                                            |
| `symbols`       | Variant symbols used in plain HLSL and similar environments ([below](#symbols))                                                                                                                             |
| `units`         | Compilation units used in plain HLSL and similar environments ([below](#units))                                                                                                                             |
| `include-paths` | Additional `#include` search paths, resolved relative to the configuration file. These paths and the folder containing `.shaderlyn.yaml` are added to the allowed `#include` scope ([Allowed `#include` scope](cli-usage.md#allowed-include-scope)) |
| `defines`       | Predefined macros in `NAME` or `NAME=VALUE` form. A bare `NAME` without a value defines `1` in HLSL and an empty macro in GLSL and Slang (matching `-D` in DXC, glslang, and slangc)                        |
| `rules`         | Per-rule severities and options                                                                                                                                                                             |
| `report`        | Display severity filters and include trace settings, configurable per output format ([below](#report))                                                                                                      |

## unity

Settings used only in the Unity environment.

| Key                       | Description                                                                                                                                                                                                                                 |
| ------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `profile`                 | Render pipeline: `urp` / `brp` / `hdrp`. Overridden by `--profile`. If omitted, uses `hdrp` when the project's `Packages/manifest.json` includes HDRP and not URP, and `urp` otherwise                                                      |
| `project`                 | Unity project root, resolved relative to the configuration file. Overridden by `--unity-project`                                                                                                                                            |
| `editor`                  | Unity Editor data folder. Overridden by `--unity-editor`                                                                                                                                                                                    |
| `generated`               | Folder of files generated by `--unity-generate`, resolved relative to the configuration file. Used as a fallback when `Library/PackageCache` or a matching Unity Editor version is not found. Loaded even if `project` is omitted ([Analyzing without Library in CI](environments/unity.md#analyzing-on-a-machine-without-library-or-unity-editor)) |
| `version`                 | Unity version (such as `6.3`, `6000.3.0f1`, or `2022.3`). If omitted, read from `ProjectSettings/ProjectVersion.txt`                                                                                                                        |
| `platforms`               | List of build target platforms: `windows` / `macos` / `android` / `ios`. If omitted, all platforms are analyzed. Narrowing to a subset such as `[windows]` skips branches for macros specific to other platforms (such as `SHADER_API_MOBILE`). Analysis takes 1.2 to 1.8x as long as Windows alone (measured on URP and HDRP) ([Platform and settings macros](environments/unity.md#platform-and-settings-macros)) |
| `graphics-apis`           | List of graphics APIs to compile shaders for: `dx11` / `dx12` / `vulkan` / `metal` / `gles3` / `glcore`. A list specifies Windows APIs (`metal` is treated as macOS). You can also specify APIs per platform, such as `android: [vulkan]`. If omitted, read from the project's settings for that platform, falling back to Unity's defaults (Windows: `[dx11, dx12]`, Android: `[vulkan, gles3]`, macOS and iOS: `[metal]`). If you define `SHADER_API_VULKAN`, `UNITY_PLATFORM_ANDROID`, `SHADER_API_MOBILE`, or similar via `defines` or `--define`, only matching platform and API combinations are analyzed. When two or more APIs are active, `SHADER_API_*` branches are checked per API ([Conditional compilation](conditional-compilation.md#31-parsing-condition-expressions)) |
| `shader-compiler-backend` | Shader Compiler Backend (Unity 6.6+): `fxc` / `dxc`. Setting `dxc` compiles all APIs except DX11 with DXC. If omitted, read from the project's build profile                                                                                |

### Shader compiler

Unity uses FXC by default and switches a Pass (or compute shader kernel) to DXC (HLSL 2018) in the following cases. Shaderlyn determines which compiler is used per Pass and per API, and validates allowed syntax accordingly.

- `#pragma use_dxc` (if specific APIs are listed, only for those APIs)
- `#pragma require` directives that require DXC (12 features including `int64`, `native16bit`, and wave intrinsics; `inlineraytracing` starting in Unity 6.4)
- Variants where `multi_compile` symbols `UNITY_DEVICE_SUPPORTS_NATIVE_16BIT` or `UNITY_DEVICE_SUPPORTS_INLINE_RAY_TRACING` are enabled (and `UNITY_DEVICE_SUPPORTS_WAVE_*` in compute shaders)
- APIs configured with the DXC Shader Compiler Backend in Unity 6.6+

The rules depend on the Unity version (for example, `use_dxc dx12` takes effect starting in 6.6, whereas in 6.5 and earlier `use_dxc` also compiles DX11 with DXC). When the version is unknown, Shaderlyn reports results across all applicable versions. The resolved compiler settings are shown under "Shader compiler" in `--env`.

`#pragma` directives are read directly from code blocks and `HLSLINCLUDE`. Because `use_dxc` / `require` inside included headers only take effect in Unity 2022.3, Shaderlyn reads them from included headers only when targeting 2022.3 (or when the version is unknown); in that case `#if` conditions are not evaluated and all written `#include` directives are followed.

These decisions have been verified against 5,980 combinations measured with ShaderProbePack across Unity 2022.3 through 6.6 (10 projects, DX11 / DX12 / Vulkan).

Top-level `profile` (the v0.1 syntax) is still read, but emits a warning (`TOOL0003`) advising you to move it under `unity:`. With the default `--error-on warning`, this warning causes exit code `1` ([Migrating from 0.1 to 0.2](migration-0.2.md#configuration-file)). If both are present, the value under `unity:` wins.

The `unity:` section is ignored in other environments. Passing `--profile`, `--unity-project`, or `--unity-editor` in any non-Unity environment is an error.

## hlsl

Settings used with `environment: hlsl`.

| Key                  | Description                                                                                                                                                                                                              |
| -------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `compiler`           | Compiler: `dxc` (default) / `fxc`. When set to `fxc`, `version` is unused and DXC macros are not defined                                                                                                                 |
| `version`            | HLSL language version (DXC `-HV`): `2016` / `2017` / `2018` / `2021` (default). `2015` is rejected because DXC 1.8 cannot compile it                                                                                     |
| `enable-16bit-types` | Enable 16-bit types (DXC `-enable-16bit-types`). Setting `true` defines `__HLSL_ENABLE_16_BIT=1`. Default is `false`. Invalid with `compiler: fxc`, `version` earlier than `2018`, or a `units:` `target` below Shader Model 6.2, reporting `TOOL0003` (matching DXC) |

Allowed syntax is determined by the compiler and HLSL version ([HL0003 environment matrix](../rules/HL0003.md#differences-across-environments)).

The plain HLSL environment defines standard DXC predefined macros (`__HLSL_VERSION`, `__SHADER_TARGET_STAGE`, `__SHADER_TARGET_MAJOR`, `__SHADER_TARGET_MINOR`, stage constants such as `__SHADER_STAGE_PIXEL`, and `__hlsl_dx_compiler`). Target-dependent macros are derived from `target` in `units:`. If the same macro name is listed in `defines`, the value in `defines` takes precedence.

When given a folder, Shaderlyn searches for `.hlsl` files. Because `.hlsli` files are include files, they are analyzed only when specified explicitly.

## glsl

Settings used for GLSL files.

| Key                  | Description                                                                                     |
| -------------------- | ----------------------------------------------------------------------------------------------- |
| `compiler`           | Compiler: `glslang` (`glslangValidator`) / `glslc` (`shaderc`)                                  |
| `target`             | Compilation target: `vulkan` / `vulkan1.0` through `vulkan1.4` / `opengl` (glslang `--target-env`) |
| `spirv`              | Target SPIR-V version (`1.0` through `1.6`)                                                     |
| `auto-map-locations` | Whether the compiler automatically assigns `location` to inputs and outputs                     |
| `auto-map-bindings`  | Whether the compiler automatically assigns `binding` to uniforms and buffers                    |

If `compiler` is omitted, Shaderlyn behaves like `glslc`. Currently, the only difference between compilers is `#include` handling: `glslc` implicitly enables `GL_GOOGLE_include_directive` at the start of every file, so `#include` without an explicit `#extension` directive is allowed when `compiler` is `glslc` or omitted. When `compiler: glslang` is set, an `#include` before enabling `GL_GOOGLE_include_directive` or `GL_ARB_shading_language_include` is reported as [GL0003](../rules/GL0003.md), matching `glslangValidator`. Under either compiler, using `#include` after `#extension GL_GOOGLE_include_directive : disable` is an error.

If `target` is omitted, the compilation target is treated as unknown, so syntax valid in only one of Vulkan or OpenGL is not flagged as an error.

If `spirv` is omitted, Shaderlyn infers it from the Vulkan version in `target`: `vulkan1.0` uses `1.0`, `vulkan1.1` uses `1.3`, `vulkan1.2` uses `1.5`, and `vulkan1.3` / `vulkan1.4` use `1.6` (matching glslang). Combining `target: opengl` with `spirv` selects OpenGL-targeted SPIR-V (glslang `-G`).

`auto-map-locations` and `auto-map-bindings` default to `false`. When set to `true`, omitting `location` or `binding` respectively when targeting SPIR-V does not trigger [GL0104](../rules/GL0104.md).

Corresponding compiler flags:

| Setting              | glslang                | glslc                  |
| -------------------- | ---------------------- | ---------------------- |
| `auto-map-locations` | `--auto-map-locations` | `-fauto-map-locations` |
| `auto-map-bindings`  | `--auto-map-bindings`  | `-fauto-bind-uniforms` |

When `target` is Vulkan, `VULKAN` is defined as `100` (matching glslang `-V`) and Vulkan built-in functions and variables are loaded. When `opengl` is paired with `spirv`, `GL_SPIRV` is defined as `100`. Because `target: vulkan` alone does not specify a version, SPIR-V version-dependent checks are skipped.

```yaml
glsl:
  target: vulkan1.3   # Compile as glslang -V --target-env vulkan1.3
```

## godot

Settings used for Godot shaders (`.gdshader` / `.gdshaderinc`).

| Key        | Description                                                                                                                       |
| ---------- | --------------------------------------------------------------------------------------------------------------------------------- |
| `project`  | Godot project folder (the folder containing `project.godot`), resolved relative to the configuration file                         |
| `renderer` | Renderer: `forward_plus` / `mobile` / `gl_compatibility` (matches `rendering/renderer/rendering_method` in Godot project settings) |

If `project` is omitted, Shaderlyn walks up parent folders from the analyzed file and uses the first folder containing `project.godot`. That folder is the root for `res://`, so `#include "res://shaders/common.gdshaderinc"` resolves from there. Files inside the project can also be included via relative paths with `../`.

If `renderer` is omitted, Shaderlyn reads `rendering/renderer/rendering_method` from `project.godot`, falling back to Godot's default (`forward_plus`). The renderer affects:

- The preprocessor value of `CURRENT_RENDERER` (`RENDERER_FORWARD_PLUS` is `2`, `RENDERER_MOBILE` is `1`, `RENDERER_COMPATIBILITY` is `0`)
- High-end built-in functions unavailable in Compatibility, and `hint_normal_roughness_texture` available only in Forward+ ([GD0001](../rules/GD0001.md))
- Maximum varying count ([GD0104](../rules/GD0104.md))

Per-export overrides in `project.godot` (`rendering_method.mobile` and `rendering_method.web`) are not read. Set `renderer` explicitly when checking shaders for a specific export renderer.

```yaml
godot:
  renderer: gl_compatibility   # Check with Compatibility renderer for Web export
```

## slang

Settings used for Slang files (`.slang`).

| Key                     | Description                                                                                                                                                                                                                   |
| ----------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `target`                | Compilation target: `spirv` / `glsl` / `hlsl` / `dxil` / `metal` / `wgsl` / `cuda` / `ptx` / `cpp` (slangc `-target`)                                                                                                         |
| `unscoped-enums`        | When `true`, enumerators of all enum types may be written without type qualification (slangc `-unscoped-enum`). Default is `false`, allowing unqualified enumerators only on enums marked `[UnscopedEnum]`                     |
| `experimental-features` | When `true`, allows importing experimental modules (`slang.neural`, `slang.numerics`, `slang.functional`, `experimental.workgraph`; slangc `-experimental-feature`). Default is `false`, reporting such imports as [SG0362](../rules/SG0362.md) |
| `generic-entry-points`  | When `true`, treats generic entry points (`void main<T>(...)`) and file-level generic type parameters (`type_param`) as specialized externally (via slangc `-specialize`, `-entry main<Foo>`, or Slang API `specialize`). Default is `false`, reporting [SG0358](../rules/SG0358.md) just like unspecialized slangc |

If `target` is omitted, Shaderlyn assumes a GPU target (such as SPIR-V or HLSL). Specifying `cpp`, `cuda`, or `ptx` suppresses errors that apply only to GPU targets (such as storing a resource-containing struct in a `StructuredBuffer`, [SG0404](../rules/SG0404.md)). `metal` also allows resource-containing structs in `StructuredBuffer` (matching slangc).

```yaml
slang:
  target: cuda                 # Compile with slangc -target cuda
  unscoped-enums: true         # Compile with slangc -unscoped-enum
  experimental-features: true  # Compile with slangc -experimental-feature
  generic-entry-points: true   # Entry point type args provided via slangc -specialize or Slang API
```

If you select entry points with slangc `-entry` and `-stage` instead of `[shader("...")]` attributes, declare `entry` and `stage` in [units](#units). For entry points with a known stage, Shaderlyn checks system-value semantics ([CF0302](../rules/CF0302.md)) and stage-restricted features ([SG0365](../rules/SG0365.md)).

```yaml
units:
  - files: shaders/**/*.slang
    entry: computeMain   # slangc -entry computeMain
    stage: compute       # slangc -stage compute
```

## unreal

Settings used with `environment: unreal`. Compilation units and variant symbols (permutations) are declared in `units:` and `symbols:`, just like in plain HLSL. You can override the compiler and HLSL version with `hlsl: compiler` and `hlsl: version` (Unreal defaults to DXC `2018`; this has not been verified against every Unreal Engine compiler configuration).

| Key             | Description                                                                                                                                                                            |
| --------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `engine`        | Engine folder (e.g., `.../UE_5.4/Engine`). Maps `/Engine` to its `Shaders` subfolder. Auto-detected from the analyzed file if omitted ([Engine and project locations](environments/unreal.md#engine-and-project-locations)) |
| `project`       | Project folder. Maps `/Project` to its `Shaders` subfolder. Auto-detected from a `.uproject` in parent folders if omitted                                                              |
| `generated`     | Folder generated from C++ via `--unreal-generate`. Mapped to `/Engine/Generated` ([Generating files from C++](environments/unreal.md#generating-files-from-c))                         |
| `virtual-paths` | Additional virtual path mappings (for example, `/Plugin/MyPlugin: Plugins/MyPlugin/Shaders`)                                                                                           |
| `permutations`  | When `true`, uses permutation sets generated under `generated` as variant symbols (default: `false`)                                                                                   |

```yaml
environment: unreal
unreal:
  engine: C:/Program Files/Epic Games/UE_5.4/Engine
  project: .
  virtual-paths:
    /Plugin/MyPlugin: Plugins/MyPlugin/Shaders
symbols:
  - name: PERMUTATION_HIGH_QUALITY   # SHADER_PERMUTATION_BOOL is defined as 0 or 1
    values: [0, 1]
units:
  - files: Shaders/**/*.usf
    entry: MainPS
    target: ps_6_6
```

- When given a folder, Shaderlyn searches for `.usf` files. `.ush` files are analyzed only when specified explicitly.
- Build-time engine-generated files (`/Engine/Generated/...`) cannot be resolved without `generated`. Shaderlyn does not flag those `#include` directives as errors, but because their contents (such as uniform buffer declarations) are unknown, checks that rely on missing declarations (`CF0301`, `CF0310`, etc.) are skipped and reported via `UE0001` / `UE0002`. When only uniform buffer declarations are missing, function call argument checks (`CF0401`, `CF0402`) still run ([When generated files do not exist](environments/unreal.md#when-generated-files-do-not-exist)).
- Shader compiler macros default to PC Direct3D 12: `COMPILER_HLSL=1`, `COMPILER_DXC=1`, `SM6_PROFILE=1`. Override them in `defines` if your project targets a different platform.
- Permutations are not read from C++ by default; declare them in `symbols:` to match your `SHADER_PERMUTATION_BOOL` / `SHADER_PERMUTATION_INT` definitions.
- Setting `permutations: true` uses permutations extracted from C++ by `--unreal-generate` as variant symbols. During generation, Shaderlyn analyzes `ShouldCompilePermutation`, `RemapPermutation`, and `ModifyCompilationEnvironment` for each value combination and drops combinations that are not compiled. Definitions (`SetDefine`) and flags (`CFLAG_AllowRealTypes`, etc.) that vary across combinations become variant symbols, recording mutually exclusive value combinations. Platform query functions are evaluated as PC Direct3D 12 (SM6); if an expression cannot be analyzed, that combination is kept. Shader classes sharing an entry point and stage but producing different definitions are treated as separate compilation units.

## symbols

Declares symbols that switch variants. This is the equivalent of Unity's `#pragma multi_compile`: Shaderlyn analyzes code across each shader variant. Unused in the Unity environment (which reads `#pragma` directives instead).

```yaml
symbols:
  - name: QUALITY
    values: [0, 1, 2]          # Multi-value symbol; the first value is the default
  - name: USE_FOG              # Omitting values means defined vs. undefined
  - one-of: [MODE_A, MODE_B]   # Mutually exclusive; exactly one is always enabled
  - at-most-one: [FX_A, FX_B]  # Mutually exclusive; zero or one may be enabled
```

For multi-value symbols, `#if QUALITY == 2`, `#if QUALITY >= 1`, and `#if QUALITY` are evaluated distinctly per value, and diagnostics note the active value (such as `when QUALITY == 2`).

## units

Declares compilation units. Multiple units can match the same file (for example, a single file containing both a vertex shader and a pixel shader). Files that match no unit are analyzed as a single unit using all declared `symbols:` as variant symbols.

```yaml
units:
  - files: Shaders/**/*.hlsl   # Glob relative to the configuration file
    entry: MainPS              # Reports CF0301 if no function with this name exists
    target: ps_6_6             # Same format as DXC -T
    defines: [USE_FOO=1]       # Macros defined only for this unit
    symbols: [QUALITY]         # Variant symbols used by this unit (all if omitted)
```

For Slang files, only `entry` and `stage` (matching slangc `-stage`: `vertex`, `fragment`, `compute`, `geometry`, `hull`, `domain`, `mesh`, `amplification`, etc.) are read. The whole file remains a single compilation unit with all matching entry points attached. Ray tracing stages are not yet used by stage checks.

## rules

Rules can be configured in two forms. Allowed severities are `none`, `info`, `warning`, and `error`; `none` disables the rule.

```yaml
rules:
  SL1003: error

  COOK0030:
    severity: warning
    options: { maxParameters: 4 }
```

Specifying an ID that does not match any known rule emits `TOOL0003` (warning) on that line and ignores the entry. Run `shaderlyn --list-rules` to list all valid IDs (including custom rules).

### Matching rules with regular expressions

Wrap a key in `/` to match rule IDs with a regular expression. This is useful for changing severities across an entire rule prefix.

```yaml
rules:
  /SL.*/: error          # Make all ShaderLab diagnostics errors
  SL1003: warning        # Exact ID entries take precedence over regexes
  "/(CF|UN)03[0-9]{2}/": none
```

- Matches only against the **entire** rule ID: `/SL/` does not match `SL0001` (write `/SL.*/`). Matching is case-insensitive.
- Exact rule IDs take precedence over regexes. When multiple regexes match, the last one wins.
- Quote patterns containing `:`, whitespace, `#`, `{`, or other YAML special characters with `"..."`.
- Regex entries can set only severity (not `options`).

### options

`options` holds per-rule settings such as custom thresholds. Check each rule's documentation for the option names it reads. To read options in a custom rule, see [Custom Rules Cookbook: Reading thresholds from options](../custom-rules/cookbook.md#reading-thresholds-from-options-in-the-configuration-file).

> Currently, no built-in rules use `options`.

## report

`min-severity` restricts output to diagnostics at or above the specified severity (`info`, `warning`, or `error`). You can set a single value for all formats or separate values per format (`text`, `json`, `sarif`, `github`). When configuring per format, omitted formats output all diagnostics.

```yaml
report:
  min-severity: warning      # All formats

report:
  min-severity:              # Per format
    text: error              # Show only errors locally
    sarif: info              # Upload everything to Code Scanning
```

- Filtering affects output only. The exit code still considers all diagnostics (including filtered ones) according to `--error-on`, so filtering display does not change CI pass/fail status.
- In `text` format, the summary line notes how many diagnostics were hidden by the filter.
- Configuration errors (such as `TOOL0003`) are never filtered out.
- Annotations emitted by `--annotate` use the `github` setting.
- `--write-baseline` always records all diagnostics without filtering.
- `--min-severity` on the command line overrides this setting for all formats.

`include-trace` controls how many include chains are attached to diagnostics inside shared headers: `first` (default: first chain plus remaining count), `all`, or `none` ([Tracing header diagnostics](cli-usage.md#tracing-header-diagnostics---include-trace)). Command-line `--include-trace` takes precedence.

```yaml
report:
  include-trace: all
```

## Configuration error reporting

Unrecognized keys in `.shaderlyn.yaml` are reported as `TOOL0003`:

```
.shaderlyn.yaml(8:1): warning TOOL0003: Unknown configuration key 'banned-symbol'.
```

The following mistakes are also reported:

- Tabs used for indentation
- Duplicate keys
- Unclosed brackets or quotes
- Unrecognized severity names
- A `version` newer than supported by this version of Shaderlyn
- Invalid `symbols:` or `units:` entries (such as an unparseable `target` or an undeclared symbol name)
- Using `symbols:` or `units:` in the Unity environment

Configuration errors do not abort loading; all valid portions of the file are still applied.

## Precedence with command-line options

Command-line options always take precedence over `.shaderlyn.yaml`.

# Settings outside the configuration file

## Suppression comments

You can suppress diagnostics directly in shader source when a particular construct is intentional.

| Syntax                                               | Scope                         |
| ---------------------------------------------------- | ----------------------------- |
| `// shaderlyn-disable-next-line ID`                  | Next line only                |
| `// shaderlyn-disable-line ID`                       | Current line only (end of line) |
| `// shaderlyn-disable ID` ... `// shaderlyn-enable ID` | Lines between the two comments |
| `// shaderlyn-disable-file ID`                       | Entire file (place anywhere)  |

```hlsl
// shaderlyn-disable-next-line SL1003 during migration (#1234)
half _Color;

Cull Sideways // shaderlyn-disable-line SL1021

// shaderlyn-disable SL1020
...
// shaderlyn-enable SL1020

// shaderlyn-disable-file UN0301
```

Omitting the rule ID suppresses all rules. Multiple rule IDs can be separated by commas or spaces. Any comment text after the IDs is ignored.

Suppression comments work identically in ShaderLab, embedded HLSL, and `#include`d headers.

## Baseline

When adopting Shaderlyn in an existing project, you can freeze existing diagnostics so only newly introduced issues are reported. Configure baselines with command-line flags; they are not supported in `.shaderlyn.yaml`. See [CLI Usage: 6. Baseline](cli-usage.md#6-baseline).

## Related

- [CLI Usage](cli-usage.md): command-line options
- [Rules](../rules/README.md): rule IDs for configuring severities
- [Troubleshooting: Configuration file](troubleshooting.md#configuration-file)
