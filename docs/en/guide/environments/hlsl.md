# Plain HLSL (DXC)

[日本語](../../../guide/environments/hlsl.md) | English

Use `environment: hlsl` to analyze HLSL compiled directly with DXC (for example, in a DirectX 12 engine). When a folder is specified, Shaderlyn searches for `.hlsl` files.
Because `.hlsli` files are included fragments, they are analyzed only when explicitly specified.

See [CLI usage](../cli-usage.md) for usage shared across environments, and [configuration](../configuration.md#hlsl) for configuration file keys.

## Configuration file

Define compilation units (which files are compiled with which entry point and target) and configuration axes (`-D` combinations) in the configuration file.

```yaml
version: 1
environment: hlsl

hlsl:
  version: 2021            # DXC -HV version. Default is 2021

symbols:
  - name: QUALITY          # Compile with -D QUALITY=0 / 1 / 2
    values: [0, 1, 2]
  - name: USE_FOG          # Defined or undefined

units:
  - files: Shaders/**/*.hlsl
    entry: MainVS
    target: vs_6_6
  - files: Shaders/**/*.hlsl
    entry: MainPS
    target: ps_6_6
```

- Multiple units can match the same file. In the example above, a single file containing both a vertex shader and a pixel shader is analyzed twice.
- If the function named in `entry` does not exist, CF0301 is reported at the top of the file.
- Macros defined by DXC (`__SHADER_TARGET_STAGE`, `__SHADER_TARGET_MAJOR`, `__SHADER_TARGET_MINOR`) are derived from `target`.
  `__HLSL_VERSION` and `__SHADER_STAGE_*` are defined for every unit.
- Symbols with values are analyzed separately for each value in `#if QUALITY == 2`, `#if QUALITY >= 1`, and `#if QUALITY`, and diagnostics note the active condition (for example, when `QUALITY == 2`).
- Shaderlyn knows Shader Model 6.x built-in functions (mesh shaders, wave intrinsics, `Barrier`, and so on) and descriptor heaps (`ResourceDescriptorHeap`).
  `select`, `and`, and `or` are DXC built-in functions (available in all HLSL versions in DXC 1.8; only in HLSL 2021 in DXC 1.6).

Templates and samples are in [samples/environments/hlsl](../../../../samples/environments/hlsl/).

## Compiler and language versions

Which syntax and types are allowed depends on the compiler (FXC or DXC) and the DXC language version (`-HV`).
Shaderlyn keeps a table per combination and reports unsupported syntax with rules such as [HL0003](../../rules/HL0003.md).
The table below was verified locally with FXC (Windows SDK 10.0.26100) and DXC 1.6 / 1.8.

| | FXC | DXC 2016 | 2017 | 2018 | 2021 |
| --- | --- | --- | --- | --- | --- |
| `template` / operator overloading / bit fields | No | No | No | No | Yes |
| `enum` / `enum class` | No | No | Yes | Yes | Yes |
| `int64_t` | No | Yes | Yes | Yes | Yes |
| Explicit bit-width types such as `float32_t` | No | No | No | Yes | Yes |
| `float16_t`, etc. (`-enable-16bit-types`) | No | No | No | Yes | Yes |
| `&&` / `?:` on vectors | Yes | Yes | Yes | Yes | No ([HL0349](../../rules/HL0349.md)) |
| Using a `for` loop variable outside the loop | Yes | Yes | Yes | Yes | No |
| `and()` / `or()` / `select()` | No | Yes | Yes | Yes | Yes |
| `++` on a struct | No-op ([HL0348](../../rules/HL0348.md)) | No | No | No | No |
| `sampler2D` / `tex2D` (DX9 syntax) | Yes | No | No | No | No |

Set the compiler with `hlsl: compiler` and the language version with `hlsl: version` (default is DXC 2021).
To see which compiler Unity uses per pass, see [Unity: Shader compilers](unity.md#shader-compilers).

## Custom engines

Engines without custom syntax (those that simply compile with DXC using different `-D` flags) can use this environment directly.
For engines with custom syntax, such as declaring variants with engine-specific `#pragma` directives, see [Environments: Custom engines](../environments.md#custom-engines).
