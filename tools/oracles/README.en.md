# Reference Compilers (Oracles)

[日本語](README.md) | English

Validates shaders using each language's official compiler and compares the results against Shaderlyn.
Compilers and test corpora are not committed to the repository. Obtain them locally and pass compiler paths via environment variables as needed.

## Usage

```sh
node tools/corpus/fetch.mjs --only=glsl,godot,slang,wgsl   # Download corpora into .work/corpus/
SHADERLYN_GLSLANG=<path-to-glslang> node tools/oracles/check.mjs glsl .work/corpus/SaschaWillems-Vulkan/shaders/glsl --failures
```

| Environment variable | Compiler | Fallback executable searched on `PATH` |
| --- | --- | --- |
| `SHADERLYN_GLSLANG` | glslang | `glslang` |
| `SHADERLYN_SLANGC` | slangc | `slangc` |
| `SHADERLYN_NAGA` | naga | `naga` |
| `SHADERLYN_GODOT` | Godot (console executable) | `godot` |

`check.mjs` prints one line per file (`ok`, `error`, or `skip`) followed by totals per status. Pass `--failures` to print only `error` files.

| Language | Compiler | Verification method |
| --- | --- | --- |
| `glsl` | glslang | Compiles to SPIR-V for Vulkan 1.3 (`-V --target-env vulkan1.3`). Determines stage from file extension; `.glsl` files with ambiguous stages are skipped |
| `slang` | slangc | Compiles as a module so files without entry points still undergo semantic analysis |
| `wgsl` | naga | Validates WGSL |
| `godot` | Godot | Launches and prints version; shader checks are performed via `record.mjs` (see below) |

## Comparing GLSL line by line against glslang

`compare-glsl.mjs` checks GLSL shaders with both glslang and Shaderlyn and compares diagnostic line numbers.
Build Shaderlyn's CLI in the Release configuration before running:

```sh
dotnet build src/Shaderlyn.Cli.App -c Release
```

To use a CLI located elsewhere, set `SHADERLYN_CLI` to its path.

```sh
# Compare glslang's Test suite against its bundled reference outputs (baseResults; does not run glslang)
node tools/oracles/compare-glsl.mjs .work/corpus/glslang/Test --baseline=.work/corpus/glslang/Test/baseResults --gtests=.work/corpus/glslang/gtests
# Run glslang and compare (OpenGL semantics; pass --vulkan for Vulkan semantics)
SHADERLYN_GLSLANG=<path-to-glslang> node tools/oracles/compare-glsl.mjs .work/corpus/ogl-samples/data
# Shader suites whose extensions do not denote shader stages
SHADERLYN_GLSLANG=<path-to-glslang> node tools/oracles/compare-glsl.mjs .work/corpus/LearnOpenGL/src --stage-map=vs:vert,fs:frag,gs:geom
```

- **False positive:** Shaderlyn reports an error on a file that glslang compiles cleanly.
- **False negative:** Shaderlyn has no error on a line where glslang reports an error. For compiler errors without a line number, any error reported by Shaderlyn on that file counts as a match.

Pass `--details` to print each mismatch individually, or `--json=<path>` to write per-file results as JSON.
Within glslang's `Test` suite, cases that do not represent single-file compilation (`-E` preprocessor output, multi-file linked outputs, and HLSL-mode runs) are excluded.

## Comparing Godot, Slang, and WGSL line by line against compilers

Use `record.mjs` to record compiler error lines to JSON, then `compare.mjs` to compare against Shaderlyn's diagnostics.
Recorded ground truth is tied to the compiler version; re-record whenever you upgrade a compiler.

```sh
SHADERLYN_GODOT=<path-to-Godot> node tools/oracles/record.mjs godot .work/corpus/godot-shaders --out=.work/v0.3.4/oracle/godot/godot-shaders.json
node tools/oracles/compare.mjs .work/v0.3.4/oracle/godot/*.json --details
```

| Language | Recording method |
| --- | --- |
| `godot` | Launches Godot headlessly, loads shader source into a `Shader`, and collects compiler errors (`SHADER ERROR`). Because Godot stops at the first error, at most one error is recorded per file. Rather than opening the original project, only shaders and included fragments under `project.godot` are copied into a scratch project for analysis (`res://` includes continue to resolve) |

Because Godot does not ship an error test suite, minimal cases per diagnostic site are generated with `godot-errors/make.mjs`:

```sh
node tools/oracles/godot-errors/make.mjs
SHADERLYN_GODOT=<path-to-Godot> node tools/oracles/record.mjs godot .work/v0.3.4/godot-errors/cases --out=.work/v0.3.4/oracle/godot/errors.json
```

With this recording method, two cases differ from the Godot editor:

- Files with a missing or invalid `shader_type` do not produce an error (Godot does not pass them to the compiler).
- Preprocessor errors are reported as "`#` is an unknown character" rather than the preprocessor diagnostic itself (Godot discards preprocessor failures and re-parses the original source). The line number is still the directive's line, so line-by-line comparison works.

`compare.mjs` counts errors and warnings on files the compiler accepts as **false positives**, compiler error lines with no Shaderlyn error as **false negatives**, and errors reported on lines before the compiler's first error as **early errors** (suspected false positives).

Pass `--use-args` to translate recorded compiler flags that correspond to config options (Slang's `-target`, `-experimental-feature`, `-specialize`, `-entry f<T>`, `-unscoped-enum`, `-D`, `-I`) into a temporary per-file config passed to Shaderlyn. This enables comparing diagnostics that depend on CLI options under identical settings. Without `--use-args`, every file is analyzed with `--no-config`.

```sh
node tools/oracles/compare.mjs .work/v0.3.4/oracle/slang/tests.json --use-args
```

> If your local .NET SDK is still `10.0.401`, Release builds fail on a Native AOT vulnerability advisory (`NU1903`).
> Upgrade the SDK to `10.0.403` or newer, or build with `dotnet build src/Shaderlyn.Cli.App -c Release -p:PublishAot=false`.

## Recorded tool versions (2026-10-17)

Tool versions are recorded for reproducibility. Update this table whenever a compiler is upgraded.

| Tool | Version | Source |
| --- | --- | --- |
| glslang | 16.6.0 | [KhronosGroup/glslang releases](https://github.com/KhronosGroup/glslang/releases/tag/16.6.0) |
| slangc | 2026.19 | [shader-slang/slang releases](https://github.com/shader-slang/slang/releases/tag/v2026.19) |
| naga | 30.0.1 | `naga-cli` on crates.io (`cargo install naga-cli --locked`) |
| Godot | 4.7.2-stable | [godotengine/godot releases](https://github.com/godotengine/godot/releases/tag/4.7.2-stable) |

## Corpus results (2026-11-25)

Comparison results running the Release CLI against corpora fetched with `tools/corpus/fetch.mjs`.
False positives, false negatives, and early errors are counted as defined above. For GLSL, false negatives are counted by line; for the others, by file error line.

| Language | Compiler | Corpus | Files | Compiler errors | False positives | False negatives | Early errors |
| --- | --- | --- | --- | --- | --- | --- | --- |
| GLSL | glslang 16.6.0 | glslang Test (`baseResults`) | 1,056 | 301 files | 0 | 25 lines (11 files) | — |
| GLSL | glslang 16.6.0 | SaschaWillems/Vulkan, Vulkan-Samples (`--vulkan`) | 523 | 0 | 0 | 0 | — |
| GLSL | glslang 16.6.0 | ogl-samples | 749 | 101 files | 0 | 0 | — |
| GLSL | glslang 16.6.0 | opengl-es-sdk-for-android, LearnOpenGL | 393 | 0 | 0 | 0 | — |
| WGSL | naga 30.0.1 | Error tests, naga, wgpu, webgpu-samples, Bevy | 565 | 248 | 0 | 0 | 14 |
| Godot | Godot 4.7.2 | Error cases, godot-demo-projects, godot-shaders | 618 | 414 | 0 | 0 | 0 |
| Slang | slangc 2026.19 | slang `tests` (`--use-args`) | 4,453 | 965 | 4 | 699 | 59 |
| Slang | slangc 2026.19 | slang `tests/diagnostics` (`--use-args`) | 569 | 465 | 3 | 256 | 12 |
| Slang | slangc 2026.19 | slang `examples` (`--use-args`) | 48 | 7 | 2 | 6 | 0 |
| Slang | slangc 2026.19 | Falcor (`--use-args`) | 446 | 192 | 623 | 551 | 289 |

Reasons for remaining differences:

- GLSL false negatives on glslang's `Test` suite are cascading errors from preceding lines and line-number differences on preprocessor errors (see "Differences from glslang" in `docs/en/guide/environments/glsl.md`).
  The 2 warnings on passing files are missing return paths (`CF0501`).
- GLSL comparisons pass `glsl: compiler: glslang` to Shaderlyn, because `#include` without enabling `GL_GOOGLE_include_directive` / `GL_ARB_shading_language_include` is rejected only by `glslangValidator` and accepted by `glslc` (21 files in `ogl-samples`).
- WGSL early errors are genuine errors located past the first error where `naga` stopped.
- Slang Falcor discrepancies are mostly missing includes (`CF0021`) and cascading syntax errors (`CF0001`), because Falcor's build include paths (`-I`) and macro definitions are not supplied.
