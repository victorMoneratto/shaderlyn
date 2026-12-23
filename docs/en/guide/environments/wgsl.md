# WGSL

[日本語](../../../guide/environments/wgsl.md) | English

WGSL files (`.wgsl`) are analyzed as WGSL even without a configuration file, and even when located under a configuration file for another environment. The VS Code extension behaves the same way.

Files are checked with common C-family rules (prefix `CF`) and WGSL-specific rules (prefix `WG`; [rule list](../../rules/README.md#wgsl)).
The `WG` rules report the same errors as naga 30 (wgpu's WGSL compiler) on the same line as naga.

- Syntax follows the WGSL specification: attributes (`@group(0)`, `@vertex`), `var<storage, read_write>`, `let`, `const`, `override`, `alias`, structs, `loop` with `continuing` and `break if`, `switch` with multiple `case` selectors, `_ =`, and nested comments. Template list `<` and comparison `<` are disambiguated using the algorithm from the specification.
- Types follow WGSL rules. Untyped numbers (`1`, `1.0`) are abstract numeric types that convert to concrete types. No other implicit conversions exist, so assigning an `i32` to an `f32` variable reports [CF0410](../../rules/CF0410.md). Untyped `let`, `var`, and `override` declarations take the concretized initializer type (abstract numbers become `i32` or `f32`), while `const` keeps the initializer type.
- Module-scope names can be referenced before their declaration (per the WGSL specification).
- Built-in functions and types match naga 30. Types and features that require an `enable` directive (`f16`, `binding_array`, ray queries, etc.) report [WG0001](../../rules/WG0001.md) if `enable` is missing.
- Shaderlyn evaluates constant expressions and reports out-of-range values, invalid shift amounts, invalid array sizes, out-of-bounds indices, and failing `const_assert` statements.
- Shaderlyn checks entry point inputs and outputs (`@location` / `@builtin`), stage-restricted operations (such as `discard` in a vertex shader), and struct memory layout (`@align`, `@size`, and uniform array stride).

Tested against naga's error tests (272 snippets from `wgsl_errors.rs`) and WGSL shaders from naga, wgpu, webgpu-samples, and Bevy, Shaderlyn reports the same errors on the same lines as naga and reports no errors or warnings on files that naga accepts.

Hover, go to definition, completion, and signature help in the VS Code extension also use WGSL types and built-in functions.

- WGSL has no preprocessor and no includes. Each file is analyzed as a single shader module.
- Bevy's `#import`, `#define_import_path`, and `#ifdef` (naga_oil) are not supported. Lines starting with `#` are reported as syntax errors.
- A single file may contain vertex, fragment, and compute entry points together. Which entry point is used is decided when creating a pipeline, so there is no entry-point selection setting.

## Configuration file example

No configuration file is needed. Create one only if you want to adjust rule severities.

```yaml
version: 1
environment: wgsl
rules:
  WG0003: none   # When using WebGPU extensions newer than naga
```

Templates and samples are in [samples/environments/wgsl](../../../../samples/environments/wgsl/).

## Differences from naga

- naga stops at the first error, whereas Shaderlyn reports all errors in the file.
- Uniformity analysis is not performed. Calls such as `textureSample` in non-uniform control flow are not reported.
- Arithmetic overflow is reported only inside `const` initializers, matching naga.
