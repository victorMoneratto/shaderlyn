# GLSL

[日本語](../../../guide/environments/glsl.md) | English

GLSL files (`.vert`, `.frag`, `.comp`, `.geom`, `.tesc`, `.tese`, `.task`, ray tracing extensions such as `.rgen`, and `.glsl`) are analyzed as GLSL even without a configuration file, and even when located under a configuration file for another environment. The VS Code extension behaves the same way.

Files are checked with common C-family rules (prefix `CF`) and GLSL-specific rules (prefix `GL`; [rule list](../../rules/README.md)). HLSL-specific rules (prefix `HL`) are not reported.
The `GL` rules report the same errors as glslang 16.6.0 (features unavailable in the active `#version` or extensions, invalid `layout` qualifiers, and so on) on the same line as glslang.

- All syntax accepted by glslang 16.6.0 is parsed, including extensions (cooperative matrices `coopmat<...>`, long vectors `vector<T, N>`, `GL_EXT_spirv_intrinsics`, and so on).
  Whether a word is a keyword depends on `#version` and enabled extensions, matching glslang. For example, `sample` can be used as an identifier before 4.00. Using a reserved word (such as `class`) as an identifier reports [CF0001](../../rules/CF0001.md).
- Types follow GLSL rules. Whether implicit conversions are allowed depends on `#version` and enabled extensions, matching glslang. Implicit conversions are not allowed before GLSL ES 3.10 or in GLSL 1.10. From GLSL 4.00 onward, conversions follow `int` -> `uint` -> `float` -> `double`. Extensions such as `GL_ARB_gpu_shader5` and `GL_EXT_shader_explicit_arithmetic_types` allow additional conversions.
  Values with different component counts cannot be converted (both `vec3 c = 1.0;` and `vec3 c = vec4(1.0);` are errors). Multiplication `*` involving a matrix performs matrix multiplication.
- Built-in functions and variables available for the file's stage and `#version` (such as `texture` and `gl_FragCoord`) are loaded from tables generated from glslang.
  Using `gl_FragCoord` in a vertex shader reports an undeclared name ([CF0310](../../rules/CF0310.md)).
- Whether the target is Vulkan or OpenGL is configured with [`glsl: target`](../configuration.md#glsl). If omitted, both Vulkan and OpenGL built-ins are accepted.
- The entry point for a stage file is `main`. If it is missing, [CF0301](../../rules/CF0301.md) is reported.
- When an include file (`.glsl`) is analyzed on its own, names declared by the including file cannot be known, so checks based on missing declarations are skipped (reported with [CF0101](../../rules/CF0101.md)). Analyzing the including stage file checks the include file as well.
  Any file without a stage extension is treated as an include file, so if a standalone shader uses `.glsl`, give it a stage extension such as `shadow.vert.glsl` so it is checked in full.

Tested against public GLSL shader collections (Vulkan's SaschaWillems and Vulkan-Samples, and ARM OpenGL ES SDK for GLSL ES; about 790 files), Shaderlyn reports zero errors and zero warnings.

Hover, go to definition, completion, and signature help in the VS Code extension also use GLSL types and built-ins (hover and signature help for built-in functions list overloads from the glslang tables).

- `#include` (`GL_GOOGLE_include_directive`) searches relative to the including file and in `include-paths` from the configuration file.
  As in HLSL, files outside the analysis scope are not read.
  An `#include` without enabling the extension is accepted by glslc and rejected by glslangValidator. If you compile with glslangValidator, set [`glsl: compiler: glslang`](../configuration.md#glsl).
- `.mesh` (mesh shaders) shares its extension with Unity mesh assets, so it is analyzed only when `environment: glsl` is specified.
- Included `.glsl` files are also analyzed individually when a folder is specified.
- The stage is determined from the file extension (same as glslang). If a stage extension appears before `.glsl`, such as `shadow.vert.glsl`, that stage is used.
- The language version comes from `#version` in the file, and the same macros as glslang are defined (`__VERSION__`, `GL_ES` for ES, `GL_core_profile` for 1.50 and later, extension macros recognized by glslang such as `GL_EXT_ray_tracing`, and desktop stage macros such as `GL_FRAGMENT_SHADER`).
  A stage file without `#version` is treated as ES 100, matching glslang. A `.glsl` file without `#version` does not fix a version because it depends on the including file.
- `VULKAN` and `GL_SPIRV` are set by [`glsl: target`](../configuration.md#glsl) and `glsl: spirv` (matching glslang's `-V` / `-G`). Writing them in `defines:` has the same effect.
- Branches switched with `#if` can be analyzed on both sides by listing symbols under `symbols:` in the configuration file (same format as [plain HLSL](hlsl.md)).

## Configuration file example

```yaml
version: 1
environment: glsl
include-paths:
  - shaders/include
glsl:
  compiler: glslc    # When compiling with glslc (use glslang for glslangValidator)
  target: vulkan1.3  # When compiling with --target-env vulkan1.3
symbols:
  - name: USE_FOG    # Analyze both branches of #ifdef USE_FOG
```

See [configuration](../configuration.md#glsl) for key descriptions, and [samples/environments/glsl](../../../../samples/environments/glsl/) for templates and samples.

## Differences from glslang

Checks aim to match glslang 16.6.0, with the following intentional differences:

- Functions with a path that does not return a value are reported as warnings ([CF0501](../../rules/CF0501.md)). glslang does not report this.
- Tokens separated by whitespace inside a macro argument passed through an intermediate macro are not concatenated by `##`. For example, given `#define S e1 D` passed to `#define Q(a, b) P(a, b)` (where `P` uses `a##b`), glslang turns `Q(imag, S)` into `image1D`, whereas C rules produce `image1 D`. OpenGL driver compilers follow C rules, so Shaderlyn follows C rules as well.
- Cascading errors emitted by glslang after an earlier error are not reported. For instance, when a built-in function is redefined, glslang re-parses the function as `void` and also reports `return 1.0;` inside it as an error; Shaderlyn reports only the redefinition line.
- Some preprocessing errors are reported on a different line than glslang: an `#if` with an unclosed parenthesis is reported on the line where it is written (glslang reports the next line), a macro argument left unclosed at EOF is reported on the last line (glslang reports EOF), and an overly long `#extension` name without `:` is reported on the line where it is written.
