# Godot

[日本語](../../../guide/environments/godot.md) | English

Godot shader language files (`.gdshader` and `.gdshaderinc`) are analyzed as Godot 4 shaders even without a configuration file, and even when located under a configuration file for another environment. The VS Code extension behaves the same way.

Files are checked with common C-family rules (prefix `CF`) and Godot-specific rules (prefix `GD`; [rule list](../../rules/README.md#godot)).
The `GD` rules report the same errors as the Godot 4.7.2 shader compiler on the same line as Godot.

- Shaderlyn parses `shader_type`, `render_mode`, `stencil_mode`, `group_uniforms`, uniform hints (`: source_color, hint_range(0.0, 1.0)`), `instance uniform`, `global uniform`, `varying`, and interpolation and precision qualifiers. Constructs disallowed by Godot grammar (non-`const` variables outside functions, arrays of arrays, and so on) report syntax errors ([CF0001](../../rules/CF0001.md)).
- Types follow Godot rules. Because Godot has no implicit conversions (`float a = 1;` is an error), only integer literals passed directly as function call arguments (`f(0)`, `vec2(1, 2)`) are converted to the parameter type, matching Godot.
- Built-in variables, constants (`ALBEDO`, `TIME`, `PI`, and so on), and built-in functions use Godot 4.7.2 tables per `shader_type`.
  Inside stage functions (`vertex`, `fragment`, `light`, and so on), that stage's built-ins are available; inside user functions, stage-independent built-ins (`TIME`, etc.) and constants are available; outside functions, only constants are available.
- Shaderlyn checks operator and built-in function type combinations, stage-restricted built-ins (such as `dFdx` inside `vertex`), writes to `varying`, sampler parameters, and more.
- The preprocessor follows Godot rules (macro redefinition is an error; `#include` supports `res://` and relative paths).

Tested against Godot engine error cases (514 files created for individual errors in Godot's source) and shaders from `godot-demo-projects` and `godot-shaders`, Shaderlyn reports the same errors on the same lines as Godot and reports no errors or warnings on files that Godot accepts.

Hover, go to definition, completion, and signature help in the VS Code extension also use Godot types and built-ins. Completion also suggests `render_mode` values and uniform hints.

## Project and renderer

- Shaderlyn walks upward from the analyzed file and uses the first folder containing `project.godot` as the root for `res://`. You can also set it explicitly with [`godot: project`](../configuration.md#godot).
- The renderer (Forward+, Mobile, or Compatibility) is read from `rendering/renderer/rendering_method` in `project.godot`, and can be overridden with [`godot: renderer`](../configuration.md#godot).
  The renderer affects the value of `CURRENT_RENDERER`, built-in functions unavailable in Compatibility ([GD0001](../../rules/GD0001.md)), and the maximum number of varyings ([GD0104](../../rules/GD0104.md)).

## Configuration file example

```yaml
version: 1
environment: godot
godot:
  renderer: gl_compatibility   # Check against Compatibility for Web targets
```

See [configuration](../configuration.md#godot) for key descriptions, and [samples/environments/godot](../../../../samples/environments/godot/) for templates and samples.

## Differences from Godot

- Godot stops at the first error, whereas Shaderlyn reports all errors in the file.
- Per-export-target renderers in `project.godot` (`rendering_method.mobile`, `rendering_method.web`) are not read.
