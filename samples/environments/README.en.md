# Per-Environment Configuration Templates

[日本語](README.md) | English

Sample `.shaderlyn.yaml` files for each supported environment along with test shaders to verify behavior.
Each shader contains intentional errors; if Shaderlyn reports the diagnostics listed in the table below, everything is working properly.
Every sample can be analyzed without installing Unity, Unreal Engine, or glslang.

When using these in your own project, copy the folder's `.shaderlyn.yaml` and adjust paths and configuration axes.
For key definitions, see [Configuration](../../docs/en/guide/configuration.md); for environment details, see [Environments](../../docs/en/guide/environments.md).

| Folder | Environment | Contents |
| --- | --- | --- |
| [unity](unity/) | `unity` | One `.shader` file; does not include Unity headers |
| [hlsl](hlsl/) | `hlsl` (HLSL compiled directly with DXC) | A `.hlsl` with vertex and pixel units, an included `.hlsli`, a `.hlsl` using Shader Model 6 features, a `.hlsl` using HLSL 2021 syntax (`enum class`, bitfields, operator overloading, `template` and explicit specialization, `class` and inheritance), and a DXR library (`lib_6_6`) unit |
| [unreal](unreal/) | `unreal` | A `.usf`, a minimal mock engine folder (`Engine/`), and a plugin virtual path |
| [glsl](glsl/) | `glsl` (GLSL targeting Vulkan 1.3) | Vertex, fragment, and compute shaders, plus a `.glsl` included via `include-paths` |
| [godot](godot/) | `godot` (Godot 4, Compatibility renderer) | `project.godot` and one `.gdshader` |
| [slang](slang/) | `slang` | An imported module and a fragment shader that uses it |
| [wgsl](wgsl/) | `wgsl` (WebGPU) | One `.wgsl` containing compute, vertex, and fragment entry points |

Custom engine environments cannot be selected by configuration alone (they are registered in a custom CLI host).
See [Custom rule cookbook: Custom engine environments](../../docs/en/custom-rules/cookbook.md#custom-engine-environments).

## Verifying with the CLI

Run from the repository root:

```sh
shaderlyn samples/environments/unity
shaderlyn samples/environments/hlsl
shaderlyn samples/environments/unreal
shaderlyn samples/environments/glsl
shaderlyn samples/environments/godot
shaderlyn samples/environments/slang
shaderlyn samples/environments/wgsl

# Print environment and settings (configuration axes, compilation units, virtual paths) without analyzing
shaderlyn samples/environments/hlsl --env
```

From source, run `dotnet run --project src/Shaderlyn.Cli.App -- samples/environments/hlsl`.

| Folder | Expected diagnostics |
| --- | --- |
| unity | `SL1003` (`Color` property declared as `float`), `CF0201` (misspelled `_SHADOWS_SOFTT`), `CF0312` (when `_SHADOWS_SOFT`, `float3` has no `.w`) |
| hlsl | `Lit.hlsl`: `CF0301` (entry `MainPS` does not exist; the function is `MainPs`), `CF0312` (when `QUALITY == 2`, `float3` has no `.a`).<br>`Hlsl2021.hlsl`: `HL0345` (type argument `T` cannot be deduced from unsuffixed `1.0` and `float` in `MaxOf(1.0, adapt.Scale())`), `CF0312` (result `Rgb` of operator `*` has no `.alpha`).<br>`Blur.hlsl` and `Library/Raytracing.hlsl` report nothing (the declaration-only function `SkyColor` in `Raytracing.hlsl` is valid in a library) |
| unreal | `UE0001` (info: engine-generated file `/Engine/Generated/GeneratedUniformBuffers.ush` does not exist; can be created with `--unreal-generate`), `CF0312` (when `PERMUTATION_HIGH_QUALITY == 1`). `View.PreExposure` is not reported |
| glsl | `lit.vert`: `GL0104` (Vulkan target requires `layout(location = ...)` on output `vNormal`).<br>`lit.frag`: `CF0312` (in the `USE_FOG` branch, `vec3` has no `.w`).<br>`average.comp`: `GL0001` (`subgroupAdd` requires `GL_KHR_shader_subgroup_arithmetic`).<br>`include/lighting.glsl`: `CF0101` (info: included fragment, so checks based on missing declarations are skipped standalone) |
| godot | `GD0001` (`textureGather` is unavailable under the Compatibility renderer in `project.godot`), `CF0410` (cannot assign `int` to `float` in `ROUGHNESS = 1;`) |
| slang | `lit.slang`: `CF0310` (`fogColor` is undeclared in the `USE_FOG` branch). Imported `modules/lighting.slang` reports nothing |
| wgsl | `WG0309` (writing to a `var<storage>` particle that is not `read_write`), `CF0410` (assigning `u32` to a `f32` variable; WGSL does not perform implicit conversions) |

## Verifying with the VS Code extension

Open each folder as a workspace, or open the repository root and open files inside each folder.
Shaderlyn uses the nearest `.shaderlyn.yaml` found walking upward from the opened file.

- Opening and saving a shader reports the diagnostics listed above.
- Choosing a configuration from the **Select condition symbols** button in the top right of the editor dims inactive `#if` regions.
  In `hlsl`, select a value such as `QUALITY = 0 / 1 / 2`. In `unreal`, selecting `PERMUTATION_SAMPLES = 2` undims the inside of `#if PERMUTATION_SAMPLES > 1`.
- In `hlsl/Hlsl2021.hlsl`, changing `MaxOf(1.0, adapt.Scale())` to `MaxOf(1.0f, adapt.Scale())` or `MaxOf<float>(1.0, adapt.Scale())` clears `HL0345`.
- In `glsl/lit.vert`, changing `out vec3 vNormal;` to `layout(location = 1) out vec3 vNormal;` clears `GL0104`. Removing `glsl: target` from `.shaderlyn.yaml` also clears it (since the target API is no longer fixed).
- In `hlsl`, `unreal`, and `glsl`, `#pragma` completion and hover descriptions are not shown (as those are Unity-specific).
