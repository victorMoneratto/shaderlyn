# Changelog

[日本語](CHANGELOG.md) | English

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/).
The CLI, VS Code extension, and NuGet packages are released with the same version from the same tag.
During 0.x, public APIs, CLI options, and rule IDs may change even in patch versions.
Such changes are marked with **Breaking:** at the start of the entry under "Changed" or "Removed".

Entries describe user-visible changes. Implementation changes are included only when they change behavior or public APIs.

## [Unreleased]

### Added

- English localization for diagnostic messages, CLI output, language server hover/completion/code actions, and editor extension UI (configurable via `--lang <ja|en>`, `SHADERLYN_LANG`, LSP `locale`, and editor settings; defaults to Japanese)
- English documentation under `docs/en/` and `*.en.md`, with diagnostic help links pointing to `docs/en/rules/` when English is active

## [0.3.7] - 2026-12-21

### Added

- Unity: added `unity: platforms` in the configuration file to select which platforms to analyze (`windows`, `macos`, `android`, `ios`; all by default).
  `graphics-apis` can also be specified per platform (`graphics-apis: { android: [vulkan] }`). When omitted, project settings are used, falling back to Unity's default APIs.
  Defines platform and API macros such as `SHADER_API_MOBILE` and `UNITY_PLATFORM_ANDROID` for each platform-API pair ([Unity](docs/en/guide/environments/unity.md#platform-and-settings-macros))
- Unity: when `defines` / `--define` defines an API macro such as `SHADER_API_VULKAN` or a platform macro such as `UNITY_PLATFORM_ANDROID` / `SHADER_API_MOBILE`,
  only that pair is analyzed and its corresponding environment macros (such as `UNITY_PLATFORM_OSX`) are defined. This behavior does not depend on whether `SHADER_API_D3D11` is removed
- Unity: reads project settings (lightmap and normal map encoding, tier settings, and Vulkan pretransform) from `ProjectSettings.asset` and `GraphicsSettings.asset` to define macros such as `UNITY_LIGHTMAP_FULL_HDR` and `UNITY_PBS_USE_BRDF1`.
  Matches mappings measured across Unity 2022.3, 2023.2, 6.3, 6.4, 6.5, and 6.6. Loaded settings are shown in `--env`
- Checks references in code to symbols declared in `#if _A` and similar directives.
  Because Unity declares disabled keywords as `static const int _A = 0;`, expressions like `(b * _A).z` are type-checked as `int`.
  In generic HLSL and Unreal Engine, using a symbol name in a variant where it is disabled is reported as CF0310. A variable, parameter, or function with the same name as a symbol becomes `float 1 = 2;` in enabled variants and is reported as CF0001
- Unreal Engine: defines the entry point name as a macro so code branched with `#ifdef LightGridInjectionCS` is also analyzed

### Changed

- Rebuilt conditional compilation analysis so all variants stay in a single syntax tree and are analyzed in one pass.
  Previously, `#if` directives that could not fit in one tree triggered per-variant analysis, and large symbol counts skipped some variants (CF0102).
  Per-variant analysis is now used only when a single statement or declaration splits into more than 256 variants. URP, HDRP, and Unreal Engine shaders can all be analyzed in a single tree.
  Errors that occur only when two or more keywords are enabled together are also detected ([Conditional compilation](docs/en/guide/conditional-compilation.md))
- Type-checks values whose type depends on the variant (struct fields or global variables declared with different types per condition) using their per-variant type.
  Rules that previously skipped checks when a type varied by variant now evaluate per variant. Completion and go to definition also use per-variant types
- Attaches the variant condition to diagnostic messages for errors (including macro errors) that occur only in a subset of variants
- Symbols with values (`symbols:` values and Unreal Engine permutations) used in code are also analyzed in a single tree instead of building separate trees per value
- Unity: defines the following macros per variant (checking all branches across variants)
  - `SHADER_STAGE_*`: per code block stage (`SHADER_STAGE_RAY_TRACING` for `#pragma raytracing` passes)
  - `UNITY_COLORSPACE_GAMMA` (color space) and `STEREO_INSTANCING_ON` / `STEREO_MULTIVIEW_ON` (XR on supported Windows, macOS, and Android API variants)
  - `SHADER_API_*`: per project graphics API (`graphics-apis`, project settings, or DX11 and DX12 by default).
    APIs excluded by `#pragma only_renderers` / `exclude_renderers` are treated as unavailable
  - `SHADER_API_DX12` (Unity 6.6 DX12), `UNITY_PLATFORM_*`, and `UNITY_COMPILER_DXC` (for variants compiled with DXC)
- Unity: stopped defining `UNITY_COMPILER_HLSL` by default. Unity does not define it in `HLSLPROGRAM` (in `CGPROGRAM`, `HLSLSupport.cginc` defines it)
- Unity: checks `#pragma raytracing` passes as compiled with DXC targeting DX12
- Unity: defines `SHADER_AVAILABLE_COMPUTE`, `SHADER_AVAILABLE_RANDOMWRITE`, and `SHADER_AVAILABLE_MSAATEX` in variants with `SHADER_TARGET` 45 or higher and in Vulkan and Metal variants.
  Starting in Unity 6.6, they are also defined for DX11 and DX12 variants regardless of `SHADER_TARGET`
- Unity: fallback default macros used when headers cannot be included now apply only to names not defined by the headers.
  Previously, empty defaults remained on macros that headers guard with `#if !defined(...)` (such as `UNITY_VERTEX_INPUT_INSTANCE_ID`), causing false CF0312 reports in instancing variants
- Selects HLSL overloads using argument conversion precedence (such as `PositivePow(x, 2.2)`), matching roughly 870 calls measured with FXC and DXC
- Expanded type inference for expressions (`~`, `++`, `--`, functions such as `asuint16`, and constants such as `RAY_FLAG_*`)
- HL0356: suppresses reports inside branches conditioned on a parameter when a constant argument makes that branch unreachable
- Unreal Engine: changed the output format of `--unreal-generate`. **Files generated with 0.3.6 or earlier must be regenerated with `--unreal-generate`.**
  Fixed per-vertex-factory compilation environments, default values for engine-defined macros with indeterminate values, and detection of uncompiled permutation combinations

### Fixed

- Unity: when no profile is specified, selects `hdrp` if `Packages/manifest.json` contains HDRP and not URP.
  Previously, HDRP projects defaulted to `urp` and applied URP rules to shaders that did not include HDRP headers
- Unity: skips API variants excluded by `#pragma only_renderers` / `exclude_renderers` in included files
  (`#include` on 2022.3, `#include_with_pragmas` on 2023.2 and later). Previously these were used only for compiler selection
- URP0001-URP0003: skips URP rules on shaders whose SubShader `RenderPipeline` tags contain only `HDRenderPipeline`.
  Previously, URP rules ran on HDRP shaders that only included SRP Core headers (such as `BlitCubeTextureFace.shader`)
- In FXC mode, expands macros inside function-like macro arguments before splitting arguments (matching FXC)
- Switching included files mid-statement falsely reported CF0001

### Removed

- **Breaking:** removed pre-rewrite preprocessing types and options from the public API:
  `IncludeCache`, `IncludeCacheKey`, `IncludeExpansion`, `IncludeReadSet`, `FirstInclusion`, `MergedRegion`, `MergedRegionSet`, `KeywordRegion`, `BothBranchDecline`;
  `HoistGiveUps` and related members on `PreprocessResult`; `ConfigurationSymbols`, `IncludedDeclaredSymbols`, `HoistConditionalMacros`, and `MergeSwitchedIncludes` on `PreprocessorOptions`;
  `HoistConditionalMacros`, `MergeSwitchedIncludes`, and `PackIndependentSymbols` on `SemanticsOptions`; `PackedMerge`, `IsPacked`, and `MacroConflictSymbols` on `AnalyzedProgram`;
  and `ShaderCompilation.MaxConfigurationSymbols`.
  Replaced `ShaderLanguageOptions.IsCompleteUnits` with `ExpandsMacroArgumentsBeforeSplitting`, and reduced `BothBranchDeclineReason` to 2 values

## [0.3.6] - 2026-11-25

### Added

- Slang: entry point name (`entry`) and stage (`stage`, matching slangc's `-entry` and `-stage`) can now be specified under `units:` in the configuration file.
  Entry points without `[shader("...")]` are also checked for system-value semantics (CF0302) and features disallowed in that stage (SG0365) ([configuration](docs/en/guide/configuration.md#units))
- SG0366: invalid Slang `#language` directives (unknown version or language name, missing version), and mixing `#language` with GLSL `#version` or using different `#language` versions in the same translation unit (slangc E15206, E15207, E15208, E00121, E00126; [SG0366](docs/en/rules/SG0366.md))
- HL0356 / SG0365: entry points that reach features disallowed in that stage.
  For HLSL, reports `discard` / `clip` outside pixel shaders, and derivatives (`ddx`, etc.) and implicit-LOD sampling (`Sample`, `tex2D`, etc.; also in compute shaders for FXC) in vertex, geometry, hull, and domain shaders at the use site (FXC X4532, DXC "Opcode ... not valid").
  For Slang, reports `discard` / `clip` outside fragment shaders and derivatives in vertex shaders and similar stages on the entry point name, matching slangc (slangc E36107, E36100).
  Because compiler conditions differ, HLSL and Slang use separate rules ([HL0356](docs/en/rules/HL0356.md), [SG0365](docs/en/rules/SG0365.md))
- HL0355 / SG0364: `GetAttributeAtVertex` given a value that is not a non-interpolated vertex input.
  HLSL (DXC) reports inputs without `nointerpolation` and global variables; Slang reports local variables, global variables, vector components, and scalar inputs without `nointerpolation`
  (DXC "must have nointerpolation mode", slangc E39027; [HL0355](docs/en/rules/HL0355.md), [SG0364](docs/en/rules/SG0364.md))
- GLSL: `glsl: compiler` (`glslang` / `glslc`) in the configuration file. With `glslang`, `#include` before enabling the required extension (`GL_GOOGLE_include_directive` / `GL_ARB_shading_language_include`) is reported as GL0003
  (glslangValidator "required extension not requested"). Because glslc enables this extension at the start of the file, with `glslc` or when omitted,
  only `#include` after disabling it with `#extension GL_GOOGLE_include_directive : disable` is reported ([configuration](docs/en/guide/configuration.md#glsl))
- Native Windows arm64 CLI (`shaderlyn-win-arm64.zip`) and VS Code extension (`shaderlyn-vscode-win32-arm64.vsix`).
  The Visual Studio extension and Rider plugin also launch the native arm64 language server on Windows arm64 (previously they ran the x64 language server under emulation, which did not work on Windows 10 arm64)
- Unreal Engine: when `unreal: engine` / `unreal: project` are not set in the configuration file, the engine and project are located from the analyzed file.
  If the file is inside an engine (`Engine/Shaders/...` or an engine plugin `Engine/Plugins/.../Shaders/...`), that engine is used; if a `.uproject` exists in a parent folder, that project and
  the engine indicated by `EngineAssociation` (an engine source tree containing the project, an installed engine, or a registered source-built engine) are used.
  The CLI searches upward without stopping for `.uproject`, while editors stop at the workspace root. If multiple `.uproject` files exist in the same folder, none is selected.
  `--env` shows how the paths were resolved ([Unreal Engine](docs/en/guide/environments/unreal.md#engine-and-project-locations))

### Changed

- Language server: on save, if included files have not changed, their loaded contents and preprocessor expansion results are reused instead of discarded.
  Previously all headers were re-read on every save (for URP `Lit.shader`, time to diagnostics after save dropped from 5-7 s to 1.5 s).
  When an included file is saved, modified outside the editor, or has unresolved includes, it is re-read as before
- Language server: diagnostics, inactive regions, hover, go to definition, completion, signature help, references, and rename now share the same semantic model
  (previously built separately). Model construction runs separately from message reception so edit notifications are still received during builds and as-you-type diagnostics are not delayed.
  For URP `Lit.shader`, time from open to diagnostics, inactive regions, and hover dropped from 10-12 s to 5.5 s,
  saving with no changes dropped from 5-7 s to 0.1 s, and hover during continuous typing dropped from 5.3 s to 1.8 s.
  Response order may differ from request order. Requests for document versions superseded by a newer edit before model construction starts return an empty result
- CF0401: passing a buffer with a different element struct (`StructuredBuffer<B>` or `ConstantBuffer<B>`) to a parameter such as `StructuredBuffer<A>` is now reported as an error
  (slangc E30019, DXC "no matching function"). Applies to HLSL 2021 and Slang; not checked in HLSL 2018 because FXC accepts it
- CF0302: attaching a system-value semantic to a value of an incompatible type (`uint2 id : SV_VertexID`, `float id : SV_ViewID`, etc.) is now reported as an error
  (slangc E30701, DXC/FXC type errors). Allowed types are determined from tables built by testing FXC, DXC, and slangc; types not in the table are not flagged
- CF0302: declaring two or more pixel shader depth outputs (`SV_Depth`, `SV_DepthGreaterEqual`, `SV_DepthLessEqual`) is now reported as an error
  (DXC validation error, slangc E30705; not checked for FXC because FXC accepts it)
- SG0309: calling a `[mutating]` method on an `in` parameter of a non-copyable type (`[__NonCopyableType]`) is now reported as an error (slangc E30067)
- Slang: shader parameters (non-static variables outside functions) of `class` type are reported as SG0101 (slangc E39031),
  `[[vk::location]]` on resources and constant buffers as SG0102 (E39021), non-zero `b` in `[[vk::binding(b, s)]]` on `ParameterBlock` (including entry point parameters) as SG0304 (E39015),
  and cyclic `import` as CF0020 (E38200). A `public` `property` of a `public` struct using a non-public type is also reported as SG0402 (E30604)
- CF0401: arguments to struct method calls (`w.poke(1.0, t)`) are now checked just like function calls (slangc E30019, E39999). Applies to HLSL 2021 and Slang
- CF0314 (Slang): a second function with the same signature and `__target_intrinsic` for the same compile target is now reported (slangc E30201)
- CF0303 false positive: uppercase `[OutputTopology("triangle")]` was not recognized and was reported as a missing mesh shader attribute (DXC and slangc treat attribute names case-insensitively)
- CF0314 (Slang) false positive: a module `extern` declaration (`public extern static const int n;`) was reported as conflicting with the importer's `export` definition
- CF0314 (Slang) false positive: methods preceded by an unresolved macro (`SETTER_DECL void set(...)`) were reported as duplicate fields named `void` (Falcor)
- SG0102 (Slang): `in` parameters on `miss` / `callable` ray tracing entry points (E39018) and `out` / `inout` parameters on `intersection` entry points (E39017)
- Slang: user-defined attributes (`[__AttributeUsage(...)] struct MyStructAttribute`) applied to a declaration not matching `_AttributeTargets` are reported as SG0102 (slangc E31002),
  and mismatched argument counts or string/number argument mismatches as SG0304 (E31001, E39999, E30019)
- SG0301 (Slang): `?:` with a vector or matrix condition inside a differentiable function (slangc E30055; use `select`)
- SG0360 (Slang): a function with `[PrimalSubstituteOf(f)]` whose differentiation attribute is weaker than `f` (e.g., substituting a `[Differentiable]` function `f` with a non-differentiable function; slangc E31158)
- SG0360 (Slang): `[ForwardDerivative(g)]` / `[BackwardDerivative(g)]` on a public function where `g` comes from a module imported without `__exported import` (slangc E31162)
- Slang: string-form `import "helper";` is now treated as importing `helper.slang`, matching slangc. Previously extensionless names were not linked to the import,
  causing undeclared-name checks (CF0310) to treat all declarations in that module as visible
- SG0349 (Slang): `DifferentialPair` with a non-differentiable built-in type argument (integers, `bool`, and their vectors/matrices, e.g., `DifferentialPair<int>`), and `DifferentialPtrPair` with a built-in numeric type argument (slangc E38029)
- SG0359 (Slang): interface requirements with differentiation attributes satisfied by a method with a weaker differentiation attribute
  (non-`[Differentiable]` `dzero` / `dadd` for `IDifferentiable`, or a `[ForwardDifferentiable]` requirement satisfied by a non-differentiable method; slangc E38110, E38105)
- SG0407 (Slang): non-`void` return type on a `[CudaKernel]` function (slangc E31213), and differentiable parameters on a differentiable `[CudaKernel]` function (E31214)
- SG0361 (Slang): a type conforming to both `IDifferentiable` and `IDifferentiablePtrType` (slangc E30311)
- SG0361 (Slang): a differential type whose own differential is not itself (`typealias Differential = D;` where `D`'s differential is another type; slangc E30096)
- SG0358 (Slang): passing a value to a type parameter of a user generic type (`Check<2 + 2>`; slangc E30060)
- CF0310 (Slang): undeclared function names starting with `__` in differentiation attributes (`[BackwardDerivative(__d_g)]`, etc.) are now reported as errors.
  Previously names starting with `__` were skipped as compiler intrinsics. Standard library function names are still allowed
- Slang: using an operator as a `property` name (`property int operator& { ... }`) is now reported as a syntax error (CF0001; slangc E20020)
- CF0314 (Slang): when a file declares a global variable with the same name as an imported module, uses of that name are reported as errors
  (slangc E39999 "ambiguous reference"). Uses shadowed by a local variable or parameter are not reported
- SG0352 (Slang): non-constant arguments passed to a `constexpr` parameter (`int f(constexpr int c)`), such as a caller's non-`constexpr` parameter, a uniform, or a reassigned local variable (slangc E40013)
- SG0304 (Slang): unknown stage names in ray payload field access qualifiers (`: read(...) : write(...)`; slangc E40001)
- SG0350 (Slang): `[ForceUnroll]` loops that cannot be unrolled (negative trip count, or condition comparing against a uniform, entry point parameter, or variable from a non-unrolled outer loop; slangc E40020).
  No longer limited to differentiable functions. Updated the rule title accordingly
- SG0360 (Slang): calls to non-differentiable (or forward-only differentiable) functions whose results flow into the return value of a differentiable function (slangc E41022).
  Calls with only literal arguments, marked `no_diff`, or whose result is used only in comparisons are not reported
- SG0365 (Slang): functions with a single-stage `[require(fragment)]` (or similar) reached from an entry point of a different stage (slangc E36107)
- SG0402 (Slang): checks `public` methods inside `extension` bodies when the `extension` has no explicit visibility (slangc E30601) or when the method uses a non-public type (E30604)
- GL0001: `subroutine` is now reported as an error, matching glslang (glslang 16.6.0 does not implement subroutines: "feature not yet implemented")
- GLSL: added checks found by comparing ogl-samples against glslang. Now reports `require` for extensions unsupported by glslang 16.6.0 (GL0003),
  redeclaring `gl_SampleMask` without `layout(override_coverage)` or `gl_Layer` without `viewport_relative`, NV variables such as `gl_ViewportMask` placed inside an unnamed `gl_PerVertex` (GL0406),
  struct vertex shader inputs (GL0403), and named `gl_PerVertex` redeclarations before 1.50 (GL0001)
- SG0361 (Slang): types conforming to `IDifferentiable` via an `extension` without writing `dzero` / `dadd` that have a field using a type parameter that is not differentiable at the type's definition (slangc E30125)

### Fixed

- Rider plugin: added an icon. Previously no icon appeared on JetBrains Marketplace or in Rider's plugin list
- Visual Studio extension: changed the Visual Studio Marketplace short description to English only; the Japanese text had been garbled into "?".
  Resized the icon to 128x128 (previously 90x90, which rendered smaller than on the VS Code extension page)
- Unified descriptions across the VS Code extension, Visual Studio extension, and Rider plugin. All use the same English short description, with separate English (`README.md`) and Japanese (`README.ja.md`) READMEs linking to each other at the top.
  The Visual Studio Marketplace overview now matches the extension's English README

## [0.3.5] - 2026-11-22

### Added

- Visual Studio extension (Visual Studio 2022 17.14 or later, and Visual Studio 2026). Uses the same language server as the VS Code extension for diagnostics, quick fixes, hover, completion,
  go to definition, references, and rename. On files handled by HLSL Tools (such as `.hlsl`), provides only diagnostics and quick fixes so it works alongside HLSL Tools.
  The language server executable can be configured under Tools -> Options -> Shaderlyn. Published on the Visual Studio Marketplace
  ([editors/visualstudio/README.md](editors/visualstudio/README.md))
- Rider plugin (Rider 2026.3 or later). Provides diagnostics and quick fixes while leaving hover and completion to Rider's built-in shader support.
  The language server executable can be configured under Settings -> Tools -> Shaderlyn. Published on JetBrains Marketplace (subject to review).
  Platform-specific zip archives per OS and CPU are attached to releases ([editors/rider/README.md](editors/rider/README.md))
- Added editor quick fixes (code actions) for diagnostics with a single unambiguous fix:
  SG0102 (add `static` to `const` outside functions), SG0347 (add `override`), GD0101 (add `flat` to integer varying),
  WG0001 (insert `enable f16;`, etc.), UN0002 (remove duplicate BOM),
  SG0346 (add `new` to class instantiation), HL0349 (rewrite HLSL 2021 vector `&&`, `||`, `?:` to `and()`, `or()`, `select()`),
  GL0001 (insert `#extension ... : enable` when a single required extension is determined),
  and URP0001 (move a uniform declaration outside the material constant buffer into the buffer, when there is one buffer and moving does not change semantics).
  SL1003 (property vs. HLSL type mismatch) has a fix to match the HLSL type's component count to the property
  (not marked as the preferred fix because expressions using the variable may also be affected)
- Rule CF0302: reports system-value semantics (`SV_Depth`, etc.) attached in a direction disallowed for the stage
  (e.g., `SV_Depth` on a vertex shader output, `out` `SV_DispatchThreadID` in a compute shader, `out vertices` `SV_PrimitiveID` in a mesh shader).
  Checks entry point parameters, return values, and fields of structs passed through them. Applies to HLSL (Unity, plain HLSL, Unreal) and Slang.
  Allowed combinations come from tables built by testing FXC, DXC, and slangc, using the table matching the file's compiler ([CF0302](docs/en/rules/CF0302.md))
- Rule CF0316: reports functions with a non-defaulted parameter following a parameter with a default value (rejected by FXC, DXC, and slangc; [CF0316](docs/en/rules/CF0316.md))
- Rule CF0303: reports mesh shader entry points missing the `[outputtopology]` attribute, missing array sizes on `out vertices` and similar arrays,
  or missing vertex/index outputs ([CF0303](docs/en/rules/CF0303.md))
- CLI: `--fix` writes fixes to files and re-analyzes the updated files to report remaining diagnostics. `--fix-dry-run` shows diffs without writing files.
  `--fix-rule <ID>` restricts fixes to specific rules. Applies preferred fixes by default, and also single-candidate fixes (such as SL1003) when explicitly selected.
  Only analyzed target files are modified, preserving BOM, encoding, and line endings ([CLI usage](docs/en/guide/cli-usage.md#8-applying-fixes))
- CLI: includes diagnostic fixes in JSON (`fixes`) and SARIF (`result.fixes`) outputs
- Language server: passing `languageFeatures: false` in `initializationOptions` provides only diagnostics and code actions
  (disables hover, completion, go to definition, references, rename, and signature help) to avoid overlapping with an editor's built-in shader support
- Language server: passing `hoverCodeBlocks: false` in `initializationOptions` returns code in hover tooltips as inline code instead of fenced code blocks,
  because Visual Studio adds a "Copy code" header and large box even for single-line declarations
- Custom rules: rules can now target GLSL, Godot, Slang, and WGSL files (`ShaderRuleAnalyzer.Languages`; defaults to HLSL only, preserving existing behavior).
  `ShaderCompilation.Language` exposes the analyzed language. `ShaderRuleVerifier` infers the language and environment from the file extension (`.usf` / `.ush` -> Unreal Engine),
  and supports `WithEnvironment("hlsl")` for plain HLSL and `WithEnvironment("unreal")` for Unreal Engine.
  Added GLSL, Godot, Slang, WGSL, and Unreal Engine examples to the cookbook, organized in per-language folders under `samples/Shaderlyn.Cookbook`
  ([cookbook](docs/en/custom-rules/cookbook.md#languages-and-environments-beyond-unity))
- Custom rules: fixes that can edit outside the diagnostic span (`DiagnosticFix`, `TextReplacement`, `Diagnostic.WithFix`, `Diagnostic.Fixes`).
  Fixes are not attached to locations originating from macro expansion

### Changed

- **Breaking:** Custom rules: added `Stage` to `ShaderEntryPoint` (determined from Unity `#pragma vertex`, `target` in configuration, or Unreal shader registration).
  The constructor and `Deconstruct` now take/return 4 values
- When no environment is explicitly configured (neither `environment` in the configuration file nor `--environment`), Unreal Engine `.usf` / `.ush` files are analyzed with the Unreal Engine environment.
  When passing a folder to the CLI, `.usf` files that were previously skipped are now analyzed (`.ush` files are still not analyzed standalone).
  If `unreal: engine` is not set, `/Engine/...` includes cannot be resolved and fail with TOOL0004.
  When specifying files directly or opening them in an editor, they are analyzed with the Unreal Engine environment instead of Unity.
  When an environment is explicitly set, that environment is used as before ([choosing an environment](docs/en/guide/environments.md#choosing-an-environment))
- Custom rules: `ShaderRuleVerifier` now analyzes `.mesh` with the Unity environment instead of GLSL,
  matching the CLI behavior when passing a file directly without a configuration file (`.mesh` is also a Unity mesh asset extension).
  Use `WithEnvironment("glsl")` to verify as GLSL
- Reduced memory allocated during analysis (4% to 23% across 9 corpora; diagnostics unchanged).
  Reused lexer scratch buffers, avoided substring allocations when scanning raw string terminators and comparing numeric suffixes,
  fixed quadratic allocation growth when building deeply nested scopes and lexing files with many raw strings,
  and eliminated redundant lexing of shared headers during parallel file analysis
- VS Code extension: bundled dependencies (`vscode-languageclient`, etc.) into a single JavaScript file, reducing packaged files from ~325 to ~10 for faster loading.
  Licenses for bundled packages are included in `out/THIRD-PARTY-NOTICES-npm.txt`
- GitHub Action: updated SARIF upload to `github/codeql-action/upload-sarif@v4` (because v3 runs on Node.js 20, which GitHub is deprecating).
  Self-hosted runners require version 2.327.1 or later ([CI setup](docs/en/guide/ci-setup.md#3-2-register-the-machine-as-a-runner))
- SG0407: now also reports types that cannot be passed in Slang entry point inputs or outputs (`Atomic`, `DifferentialPair`, `OutputVertices` or streams from other stages,
  `OutputIndices` with an element type other than `uint` / `uint2` / `uint3`, matrices with 5 or more rows or columns, etc.)
- Standardized Japanese phrasing in rule titles, diagnostic messages, and hover text from "…が要ります" / "…が要る" to "…が必要です" / "…が必要".
  Rules with updated titles: GD0317, GL0317, GL0318, GL0402, SG0311, SG0316, SG0318, SG0350, WG0317.
  If you match diagnostics by message text, update your patterns accordingly
- Standardized Japanese phrasing in diagnostic messages and rule descriptions from "直す" to "修正する" / "書き換える"
  (e.g., CF0101 and UN0102).
  If you match diagnostics by message text, update your patterns accordingly
- Standardized colloquial Japanese phrasing across rule titles, diagnostic messages, rule descriptions, hover text, and CLI output into formal written Japanese
  (e.g., "読めません" -> "解析できません" / "読み込めません" / "読み取れません", "見える" -> "参照できる", "効かない" -> "無効になる" / "反映されない",
  "定義し直す" -> "再定義する", "足りない" -> "不足している", "噛み合わない" / "食い違う" -> "一致しない", "〜なら" -> "〜場合は", "確かめる" -> "確認する", "使えません" / "使います" -> "使用できません" / "使用します", "無い" -> "存在しない").
  Rules with updated titles: CF0004, GD0001, GD0002, GD0301, GD0312, GD0403, GD0405, GL0001, GL0002, GL0301, GL0310, GL0323, GL0325, GL0403, GL0405, GL0406,
  HL0003, SG0005, SG0301, SG0308, SG0338, SG0341, SG0344, SG0354, SG0407, UE0001, UE0002, UN0001, UN0101, UN0203, WG0001, WG0002, WG0301, WG0338, WG0403.
  Message wording also changed in many other rules.
  If you match diagnostics by message text, update your patterns accordingly
- Editor: removed SL1010 / SL1012 (tag name/value typos) fixes from preferred code actions, because suggestions chosen by edit distance may not match the author's intent.
  Updated the quick fix title wording in Japanese from "… に直す" to "… に修正する"

### Fixed

- Language server: hover and completion documentation now respect the format declared by the editor (`contentFormat`, `documentationFormat`).
  Editors that do not advertise Markdown (such as Visual Studio 2022) receive plain text instead of raw Markdown containing `` ` `` and `**`
- Language server: stopped advertising an unimplemented `diagnosticProvider` (pull diagnostics).
  Diagnostics are sent via `textDocument/publishDiagnostics` notifications; advertising pull diagnostics caused editors that request them (such as Visual Studio) to receive `null` and show no diagnostics
- Language server: now advertises `textDocumentSync` as an explicit object declaring open, close, and save notifications instead of a numeric constant.
  With only a numeric value, Visual Studio did not send open/close notifications and showed no diagnostics
- VS Code extension: updated bundled `brace-expansion` to 2.1.8 to address CPU exhaustion vulnerabilities in 2.1.4
  (GHSA-q2hr-2g5m-vwhr, GHSA-qhr7-859c-m2p7, GHSA-6j4f-fj2g-mc7p). The extension only passed internally authored patterns to the package, so no impact is expected

## [0.3.4] - 2026-11-19

Added support for Godot shading language, Slang, and WGSL. Diagnostics rejected by Godot 4.7.2, slangc 2026.19, and naga 30 are reported on the same line as each compiler
(added GD rules for Godot, SG rules for Slang, and WG rules for WGSL). None of the languages report errors on files accepted by their compilers.

### Added

- Godot: parses `.gdshader` / `.gdshaderinc` as Godot shading language and reports syntax errors (CF0001).
  Parses `shader_type`, `render_mode`, `stencil_mode`, `group_uniforms`, uniform hints (`: source_color, hint_range(0.0, 1.0)`),
  `instance uniform` / `global uniform`, `varying`, and interpolation/precision qualifiers. Unterminated `/* ...` is not treated as an error, matching Godot.
  Also reports forms disallowed by Godot's grammar as syntax errors (non-`const` variables outside functions, arrays of arrays, sampler variables inside functions, `flat uniform`,
  missing `uniform` after `global` / `instance`, `const` return types, `const out` parameters, strings inside expressions, duplicate `shader_type`, etc.).
  The preprocessor follows Godot's rules: reports macro redefinitions, `#ifdef A B`, `#define F(a b)`, leading/trailing `##` in macro bodies, `#if` without a condition,
  unknown `#pragma` directives, and reachable `#error` directives (CF0002)
- Godot: checks declarations, types, and calls using C-family common rules (CF0310, CF0312, CF0314, CF0401, CF0402, CF0410, etc., as with GLSL).
  Built-in variables and constants (`ALBEDO`, `TIME`, `PI`, etc.) use tables per `shader_type` from Godot 4.7.2.
  Godot does not perform implicit conversions (`float a = 1;` is an error), except integer literals passed as function call arguments (`f(0)`, `vec2(1, 2)`), which convert to the parameter type; Shaderlyn matches this behavior.
  Integer literals exceeding 32 bits are not reported (CF0511) because Godot does not report them
- Added Godot-specific rules (GD), reporting errors on the same line as Godot 4.7.2:
  - GD0301: operator applied to incompatible types (`float + int`, `-mat4`, vector `<`, etc., matching Godot's `_validate_operator` type combinations)
  - GD0302: no matching overload for built-in function or constructor (`sin(vec2, float)`, `vec2(int, float)`). Built-in tables are generated from Godot's source
  - GD0311: condition in `if`, `while`, `do`, `for`, or `?:` is not `bool`
  - GD0002: disallowed in the current stage (`dFdx`, `texture_sdf`, `discard` in `vertex` or functions called from `vertex`; `dFdx` and `discard` in `particles` / `fog`).
    Also checks varying stage rules (writable only in `vertex` and `fragment`; varyings written in `vertex` cannot be modified in `fragment`; `bool` varyings must be written in `fragment` before use; `fragment` varyings used in functions called from `vertex`; passing to `out` parameters)
  - GD0322: invalid stage function signature (has parameters, or return type is not `void`)
  - GD0101: qualifier used in a disallowed context (sampler/matrix/array `instance uniform`, array `global uniform`, `varying` in `particles` / `sky` / `fog`, integer `varying` without `flat`, etc.)
  - GD0102: invalid `render_mode` or `stencil_mode` (unsupported for the shader type, duplicated, mutually exclusive modes like `blend_mix` and `blend_add`, invalid stencil reference value)
  - GD0103: invalid uniform hint or default value (`source_color` on `float`, duplicate hint or filter, `instance_index` out of range, mismatched default value type, etc.)
  - GD0403: type disallowed for the declaration (struct or `void` uniform, sampler or struct `varying`, sampler or `void` struct member)
  - GD0321: invalid `switch` and `break` / `continue` usage (non-`int`/`uint` `switch` expression, mismatched `case` value type, duplicate `case` values, second `default`,
    `case` outside `switch`, `break` outside loops, `continue` inside `switch`)
  - GD0309: writing to a non-writable value (uniform, `const` variable or parameter, `TIME`, built-ins read-only in the current function such as `VERTEX` in `fragment`, function call results, `v.xx`)
  - GD0307: invalid subscript (out-of-range literal, non-`int`/`uint` index, indexing `float` or a struct)
  - GD0306: value that cannot be passed to an `out` / `inout` parameter (uniform, `const` variable, expression, vector subscript `v[0]`, read-only built-in; also checked for built-in functions' `out` parameters)
  - GD0405: redeclaring a built-in name (local variable `TIME`, `const` `PI`, uniform `ALBEDO`, function `sin`, parameter `ALBEDO`, etc.)
  - GD0308: invalid array size (zero, negative, floating-point, or variable size; omitted size on uniform, varying, parameter, return type, or struct member)
  - GD0319: mismatched array size (element count in `{ ... }` and `float[](...)`, assigning or passing arrays of different sizes)
  - GD0317: non-constant initializer for `const` (uniform, non-`const` variable, user function call)
  - GD0312: function name used as a value (`float a = f;`)
  - GD0332: recursive function call
  - GD0333: constant integer vector divided by a zero component (`ivec2(4) / ivec2(0)`)
  - GD0334: passing textures with different settings (filter, repeat, hint) to the same sampler parameter of a user function, or passing `sky`'s `RADIANCE` to a function
  - GD0001: disallowed in the target renderer (high-end built-ins like `textureGather` and `dFdxFine` in Compatibility; `hint_normal_roughness_texture` in Mobile and Compatibility)
  - GD0104: too many varyings (matrices count by column count, arrays by element count, max 32 including built-in varyings; in Forward+ and Mobile, `spatial` uses 15 and `canvas_item` uses 9)
- Godot: determines the renderer from `godot: renderer` (`forward_plus` / `mobile` / `gl_compatibility`) in the configuration file or `rendering/renderer/rendering_method` in `project.godot`.
  Defines preprocessor macros `CURRENT_RENDERER`, `RENDERER_FORWARD_PLUS`, `RENDERER_MOBILE`, and `RENDERER_COMPATIBILITY` (previously undefined, causing `#if CURRENT_RENDERER == RENDERER_COMPATIBILITY` to always evaluate to true)
- Godot: resolves `#include "res://..."` relative to the folder containing `project.godot` (also configurable via `godot: project`). Relative paths using `../` are also resolved while staying inside the project
- VS Code extension: analyzes Godot shaders (`.gdshader` / `.gdshaderinc`). Hover, go to definition, completion, and signature help use Godot types, built-in functions,
  and built-in variables valid in the enclosing stage function (`ALBEDO`, `TIME`, etc.). Uniform hover includes hints.
  Also completes `shader_type` kinds, `render_mode` / `stencil_mode` modes valid for the shader type (`blend_mix`, etc.), and uniform hints, filters, and repeat modes
- Godot: reports struct operator errors only via GD0301 (CF0406 is disabled for Godot because Godot allows `==`, `!=`, and `?:` on structs)
- Slang: parses `.slang` as Slang and reports syntax errors (CF0001 / CF0002). Extends HLSL syntax with Slang's `import` / `module`, `func`, `let`, `var`,
  generics (`<T : IFoo>`, `where`, `f<float>(x)`), `interface`, `extension`, `typealias`, `associatedtype`, `property`, `__init`, `__subscript`,
  structs and enums without trailing `;`, pointers (`T*`, `*p`, `p->x`), `Type<T>.Member` types, `is` / `as`, lambdas, `try` / `catch` / `throw` / `defer`,
  `[vk::binding(0)]` and comma-separated attributes, GLSL syntax (`layout(...)`, `precision`), `#language`, `#if __has_feature(...)`, `__first(T)` and `functype(int) -> int` in type positions,
  `$for`, empty subscripts (`x[]`), `type_param`, and `__extension`
- Slang: checks declarations, types, and calls using C-family common rules (CF0310, CF0312, CF0314, CF0401, CF0402, CF0410, CF0411, CF0412, etc.).
  Resolves imported modules (`import a.b;` -> `a/b.slang`) from the file's directory and `include-paths`, using their declarations.
  Knows standard modules bundled in slangc (`slang.neural`, etc.) and standard library names (generated from Slang 2026.19 source).
  Missing modules are reported as CF0021 (Markdown modules `a.slang.md` are treated as found without reading declarations).
  Aligned behaviors with slangc where they differed:
  - Not reported: empty `{ }` and partial `{ }` struct initializers, 64-bit integer literals, returning a `void` expression from a `void` function, local variables shadowing parameters
  - Warnings: paths not returning a value (CF0501), constructors with vectors that have too few components (CF0404 `float4(v.xy, 1)`)
  - Errors: narrowing implicit conversions (`float3 t = float4(...)`, matrix to vector; CF0410, CF0401, CF0411), passing a value with a different element type to `out` / `inout` parameters
    (`double` to `out float`; same-width `int` and `uint` are allowed; CF0401), undeclared type names (CF0310),
    unqualified enumerators (`Apple` without `[UnscopedEnum]`; CF0310), duplicate struct fields and parameters (CF0314), `typedef int;` without an alias name (CF0001)
  - Scoping: a variable is not yet in scope inside its own initializer (`int e = e;`); `for`-init variables are not visible outside the loop
  - Untyped `let` / `var` takes the initializer's type; `ConstantBuffer<float4x4>` values are checked as `float4x4`. In files with `import glsl;`,
    vector `==` / `!=` returns a single `bool` and matrix `*` performs matrix multiplication. Dot-qualified enumerators (`Color.Green`) are checked as enum values (HL0347)
  - Struct member checks (CF0312) skip types that may gain members via `extension` (including qualified `extension Container.Nested`) or `property`.
    Duplicate function checks (CF0314) wait until generic constraints and compile targets are parsed
- Added Slang-specific rules (SG), reporting errors on the same line as slangc 2026.19:
  - SG0004: literal syntax errors (invalid escapes, short `\u` / `\U`, multi-character char literals, out-of-range `\x` in strings, integers exceeding 64 bits). SG0005: invalid UTF-8 bytes
  - SG0101: declarations disallowed in context (struct definition in type position, namespace inside struct or interface, nested functions, non-static fields in `extension` or `interface`,
    default generic parameters on `extension`, unnamed `enum class`, parameterless `__init` at file scope or inside `extension`, operators inside types or `extension`,
    bodies on interface `__init` or property requirements, `associatedtype` in `[COM]` interfaces)
  - SG0103 (renamed to "Invalid register syntax or kind"): `register(t)` without number, `register(s0, s1)` where the second argument is not `space`, `space` without number
  - SG0102: invalid qualifiers and duplicate single-use attributes (`groupshared` with initializer, `coherent` on pointer, `volatile` on `typedef`, `static` on specialization constant,
    `[UnscopedEnum]` on `enum class`, `export import`, placement of `[[vk::offset]]` and `dyn`, modifiers restricted to standard modules, placement of `[MaybeDifferentiable]` / `[TreatAsDifferentiable]`, etc.).
    SG0103: register kind mismatched with resource type
  - SG0301: built-in operators on mismatched shapes (`float3 + float4`), bitwise/shift operators on floats, operators on structs without operator overloads, mismatched `?:` branch types,
    `->` on non-pointer, indexing scalars, `sizeof` on function names, `is` / `as` between unrelated concrete types, interface on right-hand side of `as`, `is` and arithmetic operators on unconstrained generic types, invalid layout type in `sizeof(T, L)`, `bit_cast` between different-sized types or to interface types
  - SG0304: attribute values (`[numthreads]`, `[WaveSize]`, `[COM]`, `[RemovedSince]`, differential group thread counts, stage name in `[shader("...")]`). SG0308: unsized types (non-last field, local variable, `StructuredBuffer` element, etc.)
  - SG0309: writing to fields inside non-`[mutating]` methods, writing to elements of read-only resources, writing through `Access::Read` pointers, and writing to get-only properties
  - SG0311: non-scalar condition (vector/struct in `if`, `while`, etc.; struct in `?:` and `!`)
  - SG0316: non-constant `static const` initializer. SG0317: self-referential constants (including chasing different specializations of generic types). SG0318: `static const` without initializer
  - SG0321: `switch` and `break` / `continue` errors (`case` / `default` outside `switch` body, `break` / `continue` outside loops, duplicate `default`, duplicate `case` values, non-integer `switch` value, non-constant variable `case` value)
  - SG0338: discarding the return value of a `[NoDiscard]` function, and `[NoDiscard]` on a `void` function
  - SG0341: using declarations removed by `[RemovedSince]`, and syntax removed in language version 2026 (constructors and initializer lists containing vectors with missing components)
  - SG0342: cyclic interface conformances (reported on the interface side only when all conforming types form a cycle). SG0343: unparenthesized assignment in a condition
  - SG0344: `this` or non-static members inside `static` methods, and accessing non-static fields through a type name. SG0345: `throw` / `try` constraints (function without `throws`, inside `defer`, mismatched thrown type, `throws` on entry point)
  - SG0346: instantiating a `class` without `new`. SG0347: struct multiple inheritance, missing `override`, `override` matching no method, inheritance between struct and `class`,
    struct inheritance in `#lang 2026`, `override` on interface requirement, inheritance of `[COM]` interfaces.
    SG0348: `property` and `__subscript` errors (including providing a default implementation for only one accessor in an interface)
  - SG0349: type arguments failing generic constraints (base struct conformances are not inherited; tracks blanket `extension` constraints and built-in numeric/vector/matrix types plus fully tabulated conformances such as `RWBuffer`, `ParameterBlock`, `Optional`;
    includes outer function type parameters, default type arguments violating constraints, constrained generic type aliases, `where T == int`, `where int(T)`, `where __hasDiffTypeInfo(T)`, associated type constraints `where T.Element : I`, `__constraint A == This`,
    generic interfaces parameterized by associated types, equality constraints between different structs, extensions in non-visible modules, specialization by unresolved interface value in `#lang slang 2025`,
    `ByteAddressBuffer.Load<IFoo>`, standard library generic type constraints `DescriptorHandle<T : IOpaqueDescriptor>`, and generic interface constraints `IArray<T>`). SG0363: type arguments not deducible from arguments or defaults (including `N` in `where countof(T) == N` and passing a function returning a non-numeric-vector type for a function-type return size) and conflicting deductions (different types where one is a struct, or arrays of different sizes). SG0350: loops in differentiable functions whose iteration count cannot be determined
  - SG0351: invalid initializer lists (`__init` parameter count, struct inheriting from a struct with `__init`, resource types). SG0352: arguments that must be compile-time constants (texture offsets, `Load` offsets, `ByteAddressBuffer` alignment, `__floatAsInt`, including values derived from entry point parameters)
  - SG0353: importing a module with syntax errors. SG0354: potentially empty variadic packs (`__first`, `where nonempty`, arguments resulting in an empty pack) and invalid `countof(...)` constraints
  - SG0355: lambda errors (returning mismatched types, capturing non-copyable values). SG0356: `&` and `__getAddress` on non-addressable values (read-only resource elements, GPU local variables). SG0357: invalid array sizes (division by zero, negative numbers)
  - SG0358: generic parameter errors (value parameter types, invalid constraint types, constraints or defaults referencing later parameters, parameters after a variadic pack, type argument count,
    invalid left-hand side of `where` or right-hand side of `==`, invalid target of `nonempty(...)`, `extension` of an interface, generic entry points, file-level generic parameters (`type_param`, `__generic_value_param`) used in code reachable from entry points, type arguments on non-generic functions, `__trimFirst(...)` on left-hand side of `where`, type arguments that cannot be split into packs, unresolvable default values).
    SG0359: missing interface requirements (including inherited interfaces), mismatched `[mutating]` / `static` / `throws` / `nonempty` constraints or constraints stricter than the requirement, types exceeding `[anyValueSize(N)]`, capabilities disallowed by `[require(...)]`
  - SG0360: differentiable function errors (parameter count/types of functions referenced by `[ForwardDerivative]` / `[BackwardDerivative]`, `static` mismatch on static method derivatives, `no_diff` on non-call values or inside non-differentiable functions,
    reverse-mode differentiation inside differentiable functions, passing a `let` `DifferentialPair` to reverse-mode differentiation, `__constref` on differentiable parameters, interface requirements vs. derivative functions)
  - SG0362: importing experimental modules (`slang.neural`, `slang.numerics`, `slang.functional`, `experimental.workgraph`; allowed with `slang: experimental-features`)
  - SG0361: differential type errors (differentiable fields without `[DerivativeMember]` or `no_diff` on non-self-differential types; `[DerivativeMember]` referencing a field missing from the differential type, on a non-differentiable type, or on a global variable)
  - SG0401: external access to `private` members (including `private` extension methods and `private` `__subscript`) and use of non-`public` declarations from another module
    (including modules split with `__include` and `implementing`; default visibility for members and nested types of `public` structs follows the declaring module's language version; also checks non-`public` members of `public` namespaces)
  - SG0402: visibility errors (`private` at file scope, `public` members inside non-`public` structs, `public` declarations exposing non-`public` types)
  - SG0403: arrays of non-arrayable types. SG0404: types that cannot wrap resources (`StructuredBuffer` / `Optional` of resources). SG0405: invalid texture element types. SG0406: reference types disallowed in fields
  - SG0407: types disallowed in declarations (`void` variables, bit-field types and widths, non-integer enum underlying types, non-scalar specialization constants, structs containing themselves by value, thread ID parameters not having 1 to 3 integer components)
- Slang: expanded C-family common rules. Added checks for a second body on functions with the same signature, duplicate enumerators, and uses of duplicate parameters/enumerators (CF0314); `throws` types, generic constraint type names,
  function names in differentiation attributes, and `a` in `if (let a = x)` visible only in the `then` branch (CF0310); struct arguments accepted by no overload (CF0401, checking generic constraints on generic overloads and methods, plus concrete values passed to interface-typed `out` / `inout` parameters);
  generic types with different type arguments (including struct fields), textures of different dimensions, numbers assigned to nested types, pointer types/access/address spaces, converting generic type values to concrete types,
  and mixing `SamplerDescriptorHeap` and `ResourceDescriptorHeap` (CF0410); negative and constant-expression subscripts (CF0510). Numeric suffixes accept only the forms accepted by slangc (CF0001)
- Slang: added `slang: target` in the configuration file (`spirv`, `cpp`, etc.); storing resources in buffers is not reported on CPU, CUDA, and Metal.
  Added `slang: unscoped-enums` (matching slangc `-unscoped-enum`) to allow unqualified enumerators for all enums,
  `slang: experimental-features` (`-experimental-feature`) to allow importing experimental modules, and `slang: generic-entry-points` to allow generic entry points specialized via the API
- VS Code extension: analyzes Slang (`.slang`). Hover, go to definition, and completion use functions and structs from imported modules and standard library types (`CoopVec`, etc.)
- WGSL: parses `.wgsl` as WGSL and reports syntax errors (CF0001). Parses attributes (`@group(0)`, `@vertex`), `fn` and `->`, `var<storage, read_write>`, `let`, `const`, `override`,
  structs, `alias`, parameterized types (`vec3<f32>`, `array<f32, 4>`, `ptr<function, f32>`) and shorthands (`vec3f`), `enable`, `requires`, `diagnostic`, `const_assert`,
  `loop` with `continuing` and `break if`, multi-value `case` in `switch`, `_ =`, and nested block comments. Disambiguates template `<` from comparison `<` using the WGSL specification algorithm.
  Checks declarations, types, and calls using C-family common rules (CF0310, CF0402, CF0410, etc.). Untyped numbers are treated as abstract numerics with implicit conversion only to concrete types
  (no implicit conversion between `i32` and `f32`). Untyped `let` / `var` / `override` uses the concretized initializer type, while `const` retains the initializer's type.
  Module-scope names can be used before declaration. Knows naga 30 built-in function names
- Added WGSL-specific rules (WG), reporting errors on the same line as naga 30 (wgpu's WGSL compiler):
  - WG0001: features from extensions not enabled via `enable` (`f16`, `binding_array`, ray query, mesh shaders, `@blend_src`, `@builtin(clip_distances)`, etc.). WG0003: unknown extension name
  - WG0002: operations disallowed in the current stage (`discard` and derivatives in vertex/compute shaders, `workgroupBarrier` in vertex/fragment shaders, including via called functions)
  - WG0101: attribute placement (`@must_use`, duplicate attributes, attributes disallowed on struct members). WG0338: ignoring the return value of a `@must_use` function
  - WG0103: memory layout (`@align`, `@size`, array stride in `var<uniform>`). WG0339: types exceeding 2147483647 bytes
  - WG0301: `&&` and `||` on non-scalar `bool` values. WG0302: built-in function and constructor argument types (`vec4` in `cross`, `vec2f(u32)`, type mismatch in `select`, etc.)
  - WG0303: non-constant `subgroupBroadcast` lane ID. WG0317: runtime values in `const` initializers and `const_assert`
  - WG0307: out-of-range, negative, or non-integer subscripts. WG0308: non-positive or non-integer array sizes. WG0315: numbers out of range for their type. WG0336: shift amount and `const` initializer overflow
  - WG0309: writing to non-writable values (`let`, parameters, `var<uniform>`, read-only `var<storage>`, swizzles). WG0330: taking the address of a vector component
  - WG0311: non-`bool` condition. WG0337: failing `const_assert`. WG0332: recursive calls
  - WG0322: entry point inputs and outputs (`@location` / `@builtin`, vertex `@builtin(position)`, `@blend_src`, `clip_distances`)
  - WG0324: invalid type arguments (`vec2<vec2f>`, `mat3x3<i32>`, `texture_2d<bool>`, unknown format, address space, or access mode). WG0403: type disallowed in context
- WGSL: reports keywords, reserved words, and names starting with `__`, expressions disallowed as statements, `break if` outside `continuing`, `var` with neither type nor initializer,
  `let` / `const` without initializer, and nesting depth >= 128 as syntax errors (CF0001). Reports duplicate struct member names (CF0314)
- VS Code extension: analyzes WGSL (`.wgsl`). Hover, go to definition, and completion use WGSL types and built-in functions
- Added environment guides for Godot, Slang, and WGSL, plus configuration templates under `samples/environments/godot`, `slang`, and `wgsl`
- Added `PreprocessorOptions.NestedBlockComments` / `ShaderLexer.NestedBlockComments` for nested multi-line comments (WGSL; disabled by default)
- Lexer now tokenizes hexadecimal floating-point literals (`0x1p-24`), integer swizzles (`0.xx`), `1#INF`, and raw strings (`R"(...)"`)
- Added `TypeSyntax.PointerTokens` / `IsPointer` (pointer `*`), `TypeSyntax.NestedTypeTokens` (`.Member` in `Type<T>.Member`),
  `ShaderLanguageOptions.IsLanguageDirective` (language-specific preprocessor directives), `FunctionDeclarationSyntax` / `StructDeclarationSyntax`
  `GenericParameterTokens` / `GenericPackNames` (Slang generic parameters), `CallCompatibility.IsVariadic` (variadic parameters),
  `EnumDeclarationSyntax.MembersNeedQualification` / `QualifiedByDefault` (whether enumerators require type qualification),
  `ShaderLanguageOptions.HasFeature` (`#if __has_feature(...)`) / `AllowsBareLineDirective` (`#line` without line number),
  and `SourceText.InvalidUtf8Offsets` (offsets of bytes invalid as UTF-8)
- Godot: reports empty structs and non-declaration expressions in `for` initializers (CF0001)
- Godot: reports local variables shadowing top-level `const` / `uniform` / `varying` and duplicate struct member names (CF0314; Godot disallows shadowing)
- Godot: reports syntax errors on the same line as Godot (CF0001), specifically unclosed `[` and `(` on the `;` or brace line, missing `;` on `shader_type` on the name line, unclosed constructs at EOF on the EOF line, and missing `while` in `do { } (true);`
- Godot: reports function forward declarations, unsized local arrays with missing or non-`{ ... }` initializers (CF0001), and element type mismatches in array `{ ... }` initializers (CF0410)
- Godot: restricts built-in variables to valid scopes (CF0310), allowing stage-specific built-ins inside stage functions, universal built-ins (`TIME`, etc.) and constants inside user functions,
  and constants (`PI`, etc.) at file scope. Also reports calls to functions defined later in the file (Godot has no forward declarations).
  Recognizes built-in functions valid only inside specific stage functions (`texture_sdf` in `canvas_item`, `emit_subparticle` in `particles`, etc.)
- Added `PreprocessorOptions.ReportsUnterminatedComment` / `ShaderLexer.ReportsUnterminatedComment` to control whether unterminated block comments are reported as errors (default: true)

### Changed

- Files passed directly without specifying an environment (neither `environment` in the configuration file nor `--environment`), such as `.gdshader` or `.vert`, are now parsed using the language indicated by their extension instead of Unity `.shader`

### Fixed

- `return` statements inside methods of structs defined inside a function were checked against the enclosing function's return type (CF0411; also affected HLSL 2021 local structs)
- `ConstantBuffer<float4x4>` values and subscripts (`m[3]`) are now typed as the matrix and row vector (previously kept as `ConstantBuffer` or matrix type, breaking conversion checks)
- Slang: parses `operator?:`, `__prefix` / `__postfix` operator declarations, and `no_diff f(x);` statements (previously reported as syntax errors)
- Slang: reports transitive imports from non-`__exported` imported modules, unqualified uses of declarations in non-`using` namespaces, and missing namespace members (`ns.f()`) as undeclared names (CF0310; previously treated as visible)
- Slang: reports missing tokens at EOF (`;`, `}`) at the EOF position (after the final newline), matching slangc (previously immediately after the last token)
- Slang: parses method calls with explicit type arguments (`buf.LoadAligned<float>(0, 16)`) when type arguments are names or numbers (previously skipped without checking arguments). Skips argument count checks (CF0402) on methods of types that may gain overloads via `extension`
- HLSL (Unity, plain HLSL) and Slang: when syntax errors occur only inside function bodies, continues running undeclared-symbol checks (CF0310, etc.) in other functions and in statements before the syntax error within the same function (previously stopped for the entire file).
  Updated CF0101 message accordingly to indicate that fixing CF0001 restores full-file checking
- GLSL and Slang: `defines` in the configuration file and `--define` with `NAME` (no value) now define an empty macro matching glslang and slangc (previously defined as `1` as in HLSL)
- `}` or `;` where an expression is required (`return x + }`) now stops with a syntax error instead of skipping `}` and swallowing subsequent declarations into the function body
- `x.;` (member access with no member name after `.`) is now reported as a syntax error (CF0001) across Slang, HLSL, and GLSL (previously unreported)
- Slang: reports `throw` without `;`, syntax errors and invalid accessor keywords inside `property` / `__subscript`, non-identifiers in generic parameter lists (`<1>`), and `struct` in constraint position as syntax errors (CF0001)
- Slang: reports `unsigned int x;` as a syntax error (CF0001), treating `unsigned` / `signed` as identifiers instead of qualifiers, matching slangc (previously skipped)
- Slang: parses lambda body expressions such as `() => Array<int, 2>()` as expressions (previously split the body at the `,` inside type arguments, causing CF0001)
- Slang: recognizes file-scope generic value parameters (`__generic_value_param N : int;`) as declarations (previously treated as a qualifier, causing CF0001)
- Slang: parses additional constructs from the language specification and user guide (previously CF0001):
  `func f(x : in out int)` (qualifiers after `:`), statements starting with a type constructor followed by member or subscript access (`Texture2D(h).GetDimensions(...);`),
  `__ignored_block { ... }`, `__transparent_block { ... }`, `__file_decl { ... }`, and `try ++i;` (`try` on a throwing operator)
- Slang: `__prefix` and `__postfix` declarations of the same operator (`operator++`) are no longer reported as duplicate declarations (CF0314)

## [0.3.3] - 2026-11-05

Aligned GLSL analysis results with glslang 16.6.0. Added GLSL-specific rules (GL0001, etc.) reporting errors on the same line as glslang.
Across glslang's test shaders, Shaderlyn reports zero errors on files accepted by glslang.

### Added

- Added GLSL-specific rules (GL), checking and reporting errors on the same line as glslang 16.6.0:
  - GL0001: feature unavailable in the current `#version`, enabled extensions, or SPIR-V version (including built-in constants in array sizes and `std430` on uniform blocks). Checks built-in functions and variables requiring an extension (`subgroupAdd`, `gl_SubgroupSize`, etc.) used without enabling it, plus extensions and SPIR-V versions required by subgroup functions. `#extension` takes effect only after its position (matching glslang).
    Also checks built-in functions whose required extension depends on argument types (float `atomicAdd`, samplerless `textureSize`, `textureGather`, etc.), version required for `textureSamples`,
    using 16-bit / 8-bit types outside uniform/buffer blocks with only storage extensions,
    stage input/output declarations (`in` / `out`, integer I/O, vertex shader array inputs, ES struct I/O, etc.),
    dynamically indexed arrays of samplers, blocks, or fragment outputs,
    `gl_PointSize` in ES geometry/tessellation shaders, extension required for `samplerExternalOES`,
    built-in functions and variables missing in the current version/profile (`trunc` in 1.20, `gl_ClipDistance` in ES, OpenGL-only `texture2D(...)` in ES 3.00+, etc.),
    built-in block members missing in the current version/profile (`gl_in[i].gl_ClipDistance` in ES, etc.),
    dynamically indexing unsized sampler/block arrays (`GL_EXT_nonuniform_qualifier`),
    array constructors (`float[3](...)`), initialized array variables, functions returning arrays, array `.length()` (desktop 1.20 / ES 3.00+, including structs containing arrays and function-local structs),
    functions returning arrays of arrays, ES arrays of arrays of block instances, function declarations inside ES functions,
    macro token pasting (`##`) and stringification (`#`) (desktop 1.30+, disallowed in ES), float suffix `f` (desktop 1.20 / ES 3.00+),
    I/O blocks (desktop 1.50+; ES vertex outputs / fragment inputs from 3.20 or `GL_EXT_shader_io_blocks`),
    stage I/O declared together with a struct definition (`varying struct S { ... } s;`), built-in block redeclarations (desktop 4.10 / ES 3.20+ or via extension),
    uniform blocks (desktop 1.40 / ES 3.00+), brace initializers (desktop 4.20+, disallowed in ES), empty `{}` (`GL_EXT_null_initializer`),
    stray top-level `;` (desktop 4.60+, disallowed in ES),
    initializing local `const` variables with non-constant expressions (desktop 4.20+), initializing ES global variables with non-constant expressions (`GL_EXT_shader_non_constant_global_initializers`),
    and versions/extensions required for types (`double`, `int16_t`, `coopmat`, etc.), qualifiers (`flat`, `precise`, etc.), integer operators, suffixed literals, and `layout(...)` qualifiers
  - GL0002: disallowed in the current stage (`discard` / `terminateInvocation` / `demote` outside fragment shaders, `shared` in vertex shaders, `barrier()` in tessellation evaluation shaders, `gl_VertexIndex` in fragment shaders, input blocks in vertex shaders, global `in` / `out` variables in compute shaders, etc.)
  - GL0003: preprocessor directive errors. Undefined macros in ES `#if` / `#elif` expressions (excluding short-circuited branches, matching glslang);
    malformed `#extension` directives (missing `:` or behavior, invalid behavior other than `require` / `enable` / `warn` / `disable`, trailing tokens, `require` / `enable` with `all`);
    reachable `#error` directives (stops compilation in glslang; not reported as informational CF0104 as in HLSL);
    `#define` / `#undef` of reserved names (`GL_*`, `defined`, ES `__LINE__`, etc.); `#pragma optimize`, `#pragma debug`, and `#pragma STDGL` when targeting SPIR-V;
    unknown `#version` numbers (`#version 435`) and versions/profiles disallowed for SPIR-V (ES before 3.10, compatibility profile, desktop before 1.40 for Vulkan or before 3.30 for OpenGL);
    identifiers and numeric literals exceeding 1024 characters; `#version` not first in file or duplicated; `#version` preceded by comments or blank lines in ES 3.00+
  - GL0325: invalid cooperative matrix usage (operators other than assignment on `bfloat16_t` / 8-bit float cooperative matrices, operations between mismatched cooperative matrix types, `+` / `-` / `/` with non-cooperative-matrix values, `*` with mismatched scalar types, `*` between NV cooperative matrices, `[ ][ ]`, swizzles, constructor arguments).
    Assignments of mismatched cooperative matrices or non-cooperative-matrix values are reported as CF0410
  - GL0324: invalid type arguments (argument count, element type, or non-constant values for cooperative matrices, cooperative vectors, long vectors, and tensors; type arguments on types that do not take them such as `float<16>`)
  - GL0323: conflicting declarations of the same function signature (parameter storage `in` / `out` / `inout`, parameter precision, return type)
  - GL0322: invalid `main` signature (has parameters or non-`void` return type)
  - GL0321: invalid `switch` structure and `break` / `continue` placement (`case` / `default` not directly inside `switch` braces, duplicate `case` values, second `default`,
    statements before the first label, trailing label with no statement in ES <= 3.00 / >= 3.20 and desktop <= 4.30 / >= 4.60, `break` outside loops/`switch`, `continue` outside loops)
  - GL0101: qualifier disallowed in context (`in` / `out` inside functions, layout qualifiers valid only on typeless declarations such as `triangles` or `local_size_x` applied to variables,
    layouts incompatible with storage or type such as `offset` on non-`uniform` or `std140` on block members;
    auxiliary/interpolation/layout/`invariant` qualifiers on parameters, non-block `buffer` variables, non-`{}` initializers on `shared` variables, `invariant` on blocks,
    `patch in` in tessellation control shaders and `patch out` in tessellation evaluation shaders, inputs/outputs of structs containing `bool`,
    block members with storage differing from the block (`uniform U { in float a; }`), auxiliary/interpolation qualifiers on uniform/buffer block members, duplicate storage qualifiers (`in uniform`),
    `origin_upper_left` on variables other than `gl_FragCoord` and `depth_less` on variables other than `gl_FragDepth`, typeless-only layouts on struct definitions,
    loose numeric uniforms outside blocks in Vulkan (`uniform vec4 v;`), layouts on struct definitions (typeless-only, `location` without storage, `component` on variables), `nonuniformEXT` on block/struct members, `component` on block matrices/struct members, `binding` on numeric block members, adding `invariant` to I/O after use or to undeclared names;
    qualifier combinations and ordering (duplicate auxiliary/interpolation qualifiers, `patch` with interpolation qualifiers, ordering before 4.20 / ES 3.10, `flat` on vertex shader inputs, etc.);
    fragment output qualifiers and types (`flat out`, `out mat2x3`, etc.), integer inputs without `flat`;
    layout and other qualifiers on struct members, interpolation qualifiers on blocks, memory qualifiers on non-image variables, `invariant` on non-outputs, storage qualifiers such as `const` on function return types;
    `nonuniformEXT` on non-parameter variables with storage other than `in`; redeclarations adding qualifiers other than `invariant` / `precise` to existing names (`centroid gl_Position;`, `layout(std140) inst;`))
  - GL0102: unknown `layout` qualifier name (including names invalid for the current stage)
  - GL0103: invalid `layout` value (negative values including values negative as `int` such as `4294967295`, values exceeding limits, non-power-of-two `align`, non-literal values, primitives conflicting with earlier declarations, overlapping `location`, overlapping or misaligned `xfb_offset` (first component size, or multiple of 8 when containing `double`), conflicting `xfb_stride`, member `xfb_buffer` / `stream` differing from its block,
    misaligned or overlapping `offset` on `std140` / `std430` block members, overlapping `atomic_uint` `offset` on the same binding, etc.)
  - GL0104: missing required `layout` qualifier (`location` on inputs/outputs and `binding` on blocks and `atomic_uint` when targeting SPIR-V, etc.)
  - GL0201: type declared without precision in ES (e.g., `float` in a fragment shader)
  - GL0301: operator applied to incompatible types (`vec3 + vec4`, `float + bool`, `mat4 * vec3`, vector `<`, etc.), using glslang's implicit conversion rules. Also reports operators on arrays, samplers, images, `atomic_uint`, and `void`, mismatched `?:` branches, assignments to samplers/images (and structs containing them), `==` / `!=` on structs containing them, and operators on strings (`"o" + "k"`)
  - GL0302: no matching built-in function overload (passing `vec3` to `texture` with `sampler2D`, argument counts absent in a specific version such as `textureSize(s)` in ES 3.00, passing unindexed arrays to built-ins that do not accept arrays such as `sin(a)` or `interpolateAtCentroid(inArray)`, and passing string literals such as `length("abc")`)
  - GL0303 / GL0304: non-constant expression or out-of-range value passed to a built-in parameter requiring a compile-time constant (texel offsets, subgroup cluster size, etc.). Evaluates `const` variables and `const` array elements (`offsets[2]`)
  - GL0305: calling tessellation control `barrier()` or `beginInvocationInterlockARB()` / `endInvocationInterlockARB()` outside `main`, inside control flow, or after `return`; calling interlock functions more than once; placing sampler constructors (`sampler2D(t, s)`) as user function arguments, `?:` branches, or comma operator operands
  - GL0306: passing non-input values as the first argument to `interpolateAt*`, passing non-buffer/non-shared values to atomic functions and cooperative matrix load/store functions, or passing images whose format is not `r32i` / `r32ui` (or `r32f` for ES float) to image atomic functions
  - GL0307: constant subscript negative or >= array length, vector component count, or matrix column count, including built-in arrays (`gl_FragData`, `gl_BoundingBox`, `gl_SampleMask`, tessellation control `gl_out`) and arrays initialized with omitted outer length
  - GL0308: dynamically indexing or calling `length()` on unsized arrays (excluding the last member of a buffer block),
    and using geometry `gl_in` or tessellation control `gl_out` before their sizes are established by `layout(triangles) in;` / `layout(vertices = N) out;`
  - GL0309: writing (via assignment, `++` / `--`, or `out` arguments) to non-writable values (`const`, uniforms, stage inputs, `readonly` buffers, non-lvalues, input/constant built-ins, `gl_FragDepth` after `early_fragment_tests`, `gl_FragData` combined with `gl_FragColor`, etc.)
  - GL0310: reading from a `writeonly` buffer block
  - GL0311: condition of `if`, `while`, `do`, `for`, or `?:` is not scalar `bool` (`int`, `bvec2`, etc.)
  - GL0312: calling a function shadowed by a local variable or parameter (`float sin; sin(1.0);`, etc.)
  - GL0313: passing an image with memory qualifiers (`coherent`, `readonly`, `writeonly`, etc.) to a parameter lacking them (e.g., `writeonly` passed to `imageLoad`), or passing an image with a mismatched format to a user function
  - GL0314: invalid memory semantics combinations in scoped atomic and barrier functions (`GL_KHR_memory_scope_semantics`, e.g., `gl_SemanticsAcquire` on store). Non-constant scope/semantics arguments are reported as GL0303
  - GL0315: integer literals (unsuffixed or `u`) exceeding 32 bits, hex literals without digits (`0x`, `5000000000`, `0x1FFFFFFFF`), and octal literals containing `8` or `9` (`08`)
  - GL0316: subscript, `switch` condition, or `case` label is not a scalar integer (`v[1.0]`, `switch (f)`, etc.)
  - GL0317: non-constant expression in array size, top-level `const` or uniform initializer, or `case` label (uniforms, `const` initialized by non-constant expressions, comma operator, etc.),
    including initializers of `const struct S { ... } s = ...;` and specialization constants used in uniform initializers
  - GL0318: `const` variable without initializer (`const int a;`)
  - GL0319: wrong argument count in array constructors (`int[]()`, `mat3[2](m, m, m)`)
  - GL0320: ambiguous overload resolution on user function calls using implicit conversions (matching glslang's selection rules, comparing conversion rank from 4.00 onward)
  - GL0401: declaring variables, parameters, or block members with reserved names (`gl_*`, names containing `__` before ES 3.00), including redeclaring built-ins absent from the active profile (`gl_Color` in core) and names that are keywords in the current version/extensions (`precise` in 4.00)
  - GL0402: omitting array size where required (function return types and parameters, struct members, inner dimensions of arrays of arrays, uninitialized ES variables and blocks)
  - GL0403: types disallowed for declarations (non-uniform samplers, images, `atomic_uint`, and structs containing them; `void` variables and named parameters; `uint`, vectors, arrays, structs in precision statements; nested struct definitions; samplers as block members; non-array geometry/tessellation inputs; `out` / `inout` sampler/image/`atomic_uint` parameters; non-`highp` precision statements for `atomic_uint`; precision qualifiers on `bool` in ES; non-uniform variables of sampler-containing structs declared alongside the struct definition; cooperative matrices in `shared` variables or block members; `bfloat16_t`, 8-bit floats, and microscaling types (and structs containing them) in inputs/outputs;
    sub-8-bit types (`floate2m1_t`, etc.) in `shared` variables or block members; `void` combined with other parameters)
  - GL0404: tessellation shader input array size is not `gl_MaxPatchVertices`
  - GL0405: redeclaring built-in functions in ES (same signature, and in ES 3.00+ same-named functions or global variables)
  - GL0406: invalid redeclarations of built-in variables and blocks (changed type, storage, or qualifiers; redeclaration after use; mismatched `gl_FragCoord` layout or `gl_FragDepth` depth layout;
    changed array size; second redeclaration, extra members, changed member types/arrayness, or use of omitted members of `gl_PerVertex`, matching glslang)
- GL rules also report:
  - GL0104 (missing required layout): loose uniforms without `location` when targeting OpenGL SPIR-V, missing `layout(vertices = ...) out;` in tessellation control shaders, missing input primitive in tessellation evaluation shaders,
    missing input/output primitive or `max_vertices` in geometry shaders (glslang link errors reported on `main`), and using `gl_WorkGroupSize` in compute shaders before declaring `layout(local_size_x = ...) in;`
  - GL0001 also checks statement attributes (`[[unroll]]`, etc., requiring `GL_EXT_control_flow_attributes`). GL0304 reports non-positive `[[dependency_length(...)]]`
  - GL0302 also checks calls with long vectors (`vector<T, N>` from `GL_EXT_long_vector`). Because long vectors do not implicitly convert,
    reports mismatched element types/counts between long vectors, mismatched scalar argument types (`max(vector<uint, 5>, int)`), and functions lacking that type overload (`sin(vector<double, 5>)`).
    GL0307 also checks constant subscripts on long vectors
  - GL0303 reports non-constant arguments in constructors of microscaling types (`floate2m1_t`, etc.).
    GL0302 reports constructors between `bool` and `bfloat16_t` / 8-bit float types
  - Tensor built-ins (`GL_ARM_tensors`): non-constant or out-of-rank dimension in `tensorSizeARM` (GL0303 / GL0304),
    coordinate count not matching rank, mismatched data element type, or out-of-bounds values in `tensorReadARM` / `tensorWriteARM` (GL0306 / GL0303),
    unparameterized tensor parameters (GL0324), and element types requiring extensions (`bfloat16_t`, etc., GL0001)
  - Buffer references (`layout(buffer_reference)` types): `==` / `!=`, `+` between references, `+=` / `-=`, subtracting a reference from an integer,
    pointer arithmetic and `[ ]` on references to blocks containing unsized arrays, assignment to a different reference type (GL0301), missing extension for `[ ]` on references (GL0001), and `const` reference variables (GL0101)
  - GL0001 also reports constructing arrays of 16-bit / 8-bit types, constructing structs containing them,
    and assigning block member arrays when only storage extensions (`GL_EXT_shader_16bit_storage`, etc.) are enabled
  - Ray tracing: `terminateRayEXT` / `ignoreIntersectionEXT` outside any-hit shaders (GL0002), overlapping payload/callable data locations (GL0103),
    `traceRayEXT` / `executeCallableEXT` referencing undeclared locations (GL0306), and `hitObjectEXT` / `hitObjectNV` (and structs containing them) with storage qualifiers (GL0403)
  - Cooperative matrix built-ins `coopMatTransposeEXT`, `coopMatReduceEXT`, `coopMatPerElementEXT` (and NV variants): matrix shape, scope, and use,
    non-constant or out-of-range `reduceMask`, and callback parameter/return types and `const in` qualifiers (GL0325)
  - `::` in GLSL (GL0001), assigning to doubly declared uniforms (GL0309), assigning to unsized arrays (CF0410), output array sizes written with `gl_out.length()` (GL0103),
    and C-style casts to a function name `(func) x` (GL0301)
  - Folds built-in integer constants (`gl_MaxSamples`, etc.) using glslang's default resource limits in constant expressions (reporting `gl_SampleMask[(gl_MaxSamples + 31) / 32]` as GL0307)
  - Treats `tensorARM` without explicit rank as rank 1 and reports passing mismatched tensors to element-typed tensor parameters (GL0304 / CF0401)
  - Reports passing a struct to a numeric constructor (`mat4(s)`) as GL0302
  - Reports `post_depth_coverage` without `early_fragment_tests` (`GL_EXT_post_depth_coverage`, GL0104), mixing `shared` variables inside and outside blocks (GL0101),
    and uninvoked function-like macro names remaining without parentheses in GLSL (CF0310)
  - Reports non-constant tensor operator specifiers in `tensorReadARM` / `tensorWriteARM` (GL0303). Argument errors on multi-line built-in calls are reported on the closing parenthesis line, matching glslang
  - Reports writes through the first argument of atomic functions (such as mesh shader `taskPayloadSharedEXT`, GL0309), buffer reference types as inputs/outputs (GL0101),
    and out-of-bounds constant subscripts on arrays sized by named constants (using default values for specialization constants, GL0307)
  - Reports `length()` on unsized arrays inside buffer-referenced blocks (GL0308), initializing from a different reference type and casting to structs `(S) x` (GL0301),
    and missing `GL_EXT_buffer_reference_uvec2` when converting `uvec2` to a reference type (GL0001)
  - Reports overlapping locations and mismatched types sharing a location between `tileImageEXT` variables and outputs (GL0103), and payload locations in `traceRayMotionNV` (GL0306)
  - Reports unsized `atomic_uint` arrays (GL0402), initialized `rayQueryEXT` variables (GL0403), conflicting `[[inline]]` and `[[noinline]]` function attributes (GL0323),
    `sampler2DArrayShadow` in `textureOffset` in ES and <= 4.20 (GL0001), and combined samplers or non-array variables with `descriptor_heap` (GL0101)
  - Reports `xfb_offset` on unsized arrays (GL0103) and `location` on array block members that require per-element locations (GL0101)
  - Reports initializers, assignments, and comparisons on arrays sized by specialization constants (GL0403 / GL0301), and initializing unsized arrays with unsized arrays or empty initializers (GL0403)
  - Reports size limits when redeclaring `gl_TexCoord`, `gl_ClipDistance`, and `gl_CullDistance`, and redeclaring `gl_Color` etc. as arrays (GL0406)
  - Reports non-uniform `accelerationStructureEXT` and `tensorARM` variables (GL0403)
  - Reports `tensorWriteARM` on `readonly` tensors and `tensorReadARM` on `writeonly` tensors (GL0306)
  - Reports enabling `GL_KHR_compute_shader_derivatives` without `derivative_group_quadsKHR` / `derivative_group_linearKHR`, derivative calls before `derivative_group`,
    `local_size_x` / `local_size_y` not divisible by 2 for `derivative_group_quads`, and workgroup sizes not divisible by 4 for `derivative_group_linear` (GL0104).
    Also reports derivative functions in task and mesh shaders without `GL_KHR_compute_shader_derivatives` (GL0001)
  - Reports `set`, `binding`, and `input_attachment_index` on `tileImageEXT` variables (GL0101) and missing `location` (GL0104)
  - Reports mesh shader `perviewNV` outputs missing a view dimension or with size other than `gl_MaxMeshViewCountNV` (GL0403), and omitted inner dimension sizes (GL0402)
  - Reports geometry input arrays and tessellation control output arrays whose size mismatches the input primitive vertex count or `vertices` (GL0103)
  - Reports `coopMatLoadTensorNV` decode callback parameters (`const in`, buffer reference, `uint32_t` array) and return type, `coopMatPerElementNV` argument count,
    and cooperative matrix shapes/uses in `coopMatMulAdd` (GL0325). Callback parameters with `const` alone are accepted
  - Reports cooperative vector (`coopvecNV`) non-constant required arguments, function-local variables in `coopVecLoadNV` / `coopVecStoreNV` (GL0306),
    element type mismatches in `coopVecOuterProductAccumulateNV` (GL0302), out-of-bounds constant subscripts (GL0307), and swizzles (CF0312)
  - Because the first argument of atomic functions is `inout`, only types convertible in both directions match (`atomicAdd(intVar, 1.0)` is reported as GL0302)
  - Reports wrong argument count, types, or shapes in `saturatedConvertEXT` (GL0302)
  - Reports missing `GL_EXT_shader_64bit_indexing` for 64-bit integer subscripts, `length64()`, and 64-bit integer arguments to cooperative matrix/vector load/store functions (GL0001)
  - Reports non-string-literal first argument to `debugPrintfEXT` / `abortEXT`, opaque types / unsized arrays / aggregates containing `bool` / strings passed to `abortEXT` (GL0306),
    invalid string literal escapes (`\x` without digits, `\8`, etc., GL0315), and strings passed to numeric constructors (GL0302)
  - GL0306 also validates sampler constructor (`sampler2D(t, s)`) arguments: the first must be a non-array texture matching the dimension and value type, the second `sampler` or `samplerShadow`.
    The single-argument form requires `GL_ARB_bindless_texture` (GL0001)
- Added `glsl: auto-map-locations` / `glsl: auto-map-bindings` in the configuration file. Setting them to `true` (matching glslang `--auto-map-locations` / `--auto-map-bindings`) suppresses GL0104
- Added the `glsl:` configuration section: `target` specifies the compilation target (glslang `--target-env`: `vulkan`, `vulkan1.0` to `vulkan1.4`, `opengl`),
  and `spirv` specifies the SPIR-V version (`1.0` to `1.6`). When targeting Vulkan, defines `VULKAN=100` (matching glslang `-V`) and uses Vulkan built-in functions and variables
- GLSL: now parses all syntax accepted by glslang 16.6.0 including extensions (previously reported as CF0001):
  - `^^`, 16-bit integer suffixes `s` / `us` (known issue in 0.3.1), 8-bit float suffixes (`1.0fe2m1`, etc.)
  - Parameterized types (`coopmat<...>`, `vector<float, 5>`, `coopvecNV<...>`, tensors), `GL_EXT_spirv_intrinsics` (`spirv_instruction(...)`, `spirv_type(...)`, etc.),
    trailing function attributes (`void main() [[maximally_reconverges]]`), and descriptor heap blocks
  - Expression statements starting with a type name (`vec4(x);`), struct variables with array dimensions on the type (`S[10] s;`), declarations inside `while` conditions, and comma operators (`a = 1, b = 2;`)
  - Types and qualifiers present in glslang's grammar that were missing from tables (`f16sampler2D`, `hitObjectEXT`, `nontemporal`, `shadercallcoherent`, etc.)
- GLSL: determines whether a word is a keyword based on `#version` and enabled extensions, matching glslang (allowing words that became keywords in later versions, such as `sample` before 4.00, to be used as identifiers).
  Using reserved words (such as `class`) as names is reported as CF0001
- GLSL: defines the same predefined macros as glslang, including supported extension macros (`GL_EXT_ray_tracing`, etc.) and desktop stage macros (`GL_FRAGMENT_SHADER`, etc.)
- Added `PreprocessorOptions.GlslRules` to preprocess with GLSL (glslang) rules (32-bit `#if` evaluation, leading `##` as error, etc.). Enabled automatically for GLSL syntax trees
- Custom rules: added `AnalyzerOptions.GetConfiguredSeverity` (diagnostics without an explicit configured severity fall back to the severity set via `Diagnostic.WithSeverity`, while configuration overrides win),
  `ShaderSyntaxKind.CaretCaretToken` (`^^`), `ConditionDeclarationExpressionSyntax`, `StructDeclarationSyntax.NameOverride`,
  `ShaderLiteral.GetSuffix`, and `PreprocessResult.RecordedDirectives`

### Changed

- HL0210 (duplicate semantics) is now an error on structs (including nested member structs) reachable from entry point inputs/outputs compiled with DXC, because DXC fails compilation (FXC emits a warning). Can still be overridden via `rules:` in the configuration file
- Lowered default severity of SL1030 (property name does not start with `_`) from warning to info, as it is a naming convention and does not affect Unity behavior
- Raised default severity of UN0301 (missing shader stage `#pragma`) from warning to error, because Unity warns, drops the Pass from compilation, and makes the entire SubShader unusable.
  Now also reports passes having only one of `#pragma vertex` or `#pragma fragment` (excluding surface shaders and ray tracing)
- Aligned GLSL implicit conversions with glslang: allows conversions added by enabled extensions (`GL_ARB_gpu_shader5`, `GL_NV_gpu_shader5`, etc.),
  and reports conversions involving explicit-width arithmetic types (`int16_t`, etc.) as errors (CF0410) when the required extension is missing (previously allowed between differing types)
- In ES, reports implicit conversions after `#extension GL_EXT_shader_implicit_conversions : disable` (CF0410, tracking extension state per source position)
- CF0004 (macro redefined with different body) is now an error in GLSL files to match glslang.
  In GLSL, differences in whitespace between tokens (`#define m (a)` vs. `#define m ( a)`) also count as different bodies, matching glslang.
  Can be overridden via `rules:` in the configuration file
- CF0501 (not all control paths return a value) is now a warning in GLSL files because glslang allows compilation (returning an undefined value).
  Can be overridden via `rules:` in the configuration file
- CF0406 (invalid operator on struct) now uses GLSL rules for GLSL: `==`, `!=`, and `?:` are allowed, and `layout(buffer_reference)` types support address addition/subtraction
- CF0314 (duplicate declaration) in GLSL now reports functions (including prototypes) sharing a name with a global variable. Matches glslang by not reporting in GLSL 1.10
- CF0314 (duplicate declaration) in GLSL now also checks block names: blocks with the same storage qualifier, block names colliding with variables, block instance names, and members of unnamed blocks colliding with global variables
- CF0410 (cannot convert value to target type) in GLSL now reports assignments and initializations between mismatched array sizes (`float a5[5] = a4;`, `int b[3] = int[](3, 2);`, brace initializers with wrong element counts), assignments to unsized arrays, and global variable initializers (`int a = true;`, etc.)
- CF0310 (undeclared name) in GLSL now also reports unknown type names in declarations (`vec5 c;`, including types not yet keywords in the active version/extensions such as `sampler2DMS` in 1.40),
  variables declared in unbraced `if` / `else` / `while` / `for` bodies used outside the body (`if (c) int j = 1; int k = j;`, matching glslang's body-scoped rules),
  unnamed block names referenced in expressions (`uniform Block { ... }; Block;`),
  extension-defined words used before their `#extension` (`terminateInvocation`, etc.),
  and global variables used before their declaration (excluding built-in variable redeclarations)
- CF0404 (constructor component count mismatch) in GLSL is now reported on the closing parenthesis to match glslang's line number
- CF0401 (argument cannot convert to parameter type) in GLSL now also reports passing non-structs to struct parameters (`f(1.0)`) and passing structs to numeric parameters
- CF0405 (array argument mismatch) in GLSL now also reports passing an array to a non-array parameter (`f(a)` where parameter is `float`) and passing an unsized array (`float a[];`) to an array parameter
- GLSL: in versions without line continuation (ES < 3.00 and desktop < 4.20), `//` comments ending in `\` terminate at end of line (matching glslang),
  and line continuations inside string literals are reported as GL0001
- When inferring built-in return types from an overload chosen via implicit conversion, no longer matches long `vector` shapes to numeric arguments
  (so `abs(uintVar)` resolves to `float` and `uint u = abs(uintVar);` is reported as CF0410)
- GLSL `#if`: reports `defined` produced by macro expansion, uninvoked function-like macros, and `#if` nesting exceeding 65 levels (CF0002).
  Unterminated `#if` is reported once at EOF, matching glslang
- Reports mid-line `#` in GLSL (CF0002), `1.#INF` (GL0315), initializer element count and struct element types for variables declared together with a struct definition,
  and non-implicitly-convertible elements in array constructors (`vec4[2](vec4(0.0), mat2(1.0))`, CF0410)
- Reports invalid redeclarations of `gl_EnableOpacityMicromapEXT` (GL0406) and duplicate names on variables declared together with a struct definition (CF0314)
- In GLSL macro `##`, reports pasting tokens that are not identifiers/operators, pasting operators that do not form a single operator, and pasted tokens exceeding 1024 characters (CF0002)
- Reports array constructor arguments whose inner dimensions do not match (CF0410), `==` / `!=` between arrays of different shapes (GL0301), and inconsistent element sizes in initializers of arrays with unsized inner dimensions (CF0410)
- Reports swizzles and member access on GLSL arrays (`a.y`, CF0312), unary operators on arrays (`a--`, `!a`, `~a`, GL0301), and non-positive array sizes (GL0403)
- In GLSL, reports function-like macro invocations produced by expanding a macro argument whose parentheses do not close within the argument (CF0002, glslang "End of input in macro")
- Reports redeclaring an unsized array with a different element type or inner dimension (CF0314)
- CF0412 (initializer element count mismatch) in GLSL counts elements without flattening braces: matrices must be grouped by column (`mat2 m = { {1.0, 0.0}, {0.0, 1.0} };`) and structs by member
- CF0411 (return type mismatch) in GLSL now also reports non-`void` functions with no value-returning `return` statement (glslang error; CF0501 for missing paths is a warning in GLSL),
  and returning opaque types such as samplers, images, or `atomic_uint` as another type (`uint f() { return counter; }`)
- CF0312 (missing member) in GLSL now also reports method calls other than `length()` (`a.method()`), members/swizzles on samplers and images (`s.rr`), array `length` without parentheses (`f.length`), and `length(...)` with arguments
- CF0312 (missing member) in GLSL now also reports `.length()` called on values that are not arrays, vectors, or matrices (`bool b; b.length()`, `m43[3][1].length()`)
- CF0402 (argument count mismatch) in GLSL no longer counts parameter defaults, since GLSL has no default parameters and glslang rejects calls that omit arguments
- CF0001 (syntax error) now also reports GLSL parameter default values (`void f(int x = 2)`) without halting undeclared-name checks
- GLSL: when a file contains syntax errors, still runs undeclared-name checks (CF0310, CF0401, CF0402, etc.) on positions before the first syntax error,
  since GLSL requires declarations before use. Updated CF0101 wording accordingly
- GLSL: extension-dependent keywords and reserved words take effect only after their `#extension` directive (matching glslang; e.g., `sample` before `#extension` is reserved in ES 3.10)
- GLSL: reserved-word syntax errors (CF0001) no longer halt undeclared-name checks (CF0310, etc.), matching glslang continuing to parse after reporting them
- GLSL: preserves qualifiers preceding struct declarations (`const` in `const struct S { ... } s = ...;`) in the syntax tree instead of discarding them
- CF0002 (invalid preprocessor directive) now validates `#line`: accepts at most one file name string or GLSL source-string number expression after the line number,
  expanding macros first (`#line L1 + L2`), and reports trailing tokens (`#line 10 5 extra`) or unevaluable expressions (such as division by zero). Line remapping remains unchanged
- GLSL: typeless declarations (`layout(binding = 0, offset = 4) uniform atomic_uint;`, `flat out int;`) are now parsed as typeless declarations instead of syntax errors (CF0001), matching glslang.
  GLSL statement attributes (`[[unroll]]`) are now retained in the syntax tree instead of being skipped
- GLSL: `__FILE__` now expands to source-string number `0` instead of the file name string, matching glslang
- GLSL: `#if` / `#elif` expressions are evaluated as 32-bit `int` matching glslang (`-2147483648 / -1` is `0`); unevaluable expressions (such as unclosed parentheses) report an error and take the true branch.
  Leading `##` on a line is reported as CF0002 (matching glslang, whereas in C it is a `##` operator)
- In `#if`, `defined` produced from macro expansion (`#define DEF defined` followed by `#if DEF MAC`) is now parsed as the `defined` operator, matching clang and glslang (previously expanded the following macro and evaluated to false)
- GLSL: when `glsl: target` is `opengl` and `spirv` is specified (matching glslang `-G`), built-in functions and variables use the OpenGL-for-SPIR-V set (e.g., omitting `gl_DepthRange`)

### Fixed

- Unity: specifying `unity: generated` without specifying a project (`--unity-project` / `unity: project`) failed to load exported packages (`Packages/com.unity.render-pipelines.universal/...`, etc.),
  causing include errors (CF0021) and CF0101 even though Editor headers loaded
- GLSL: fixed false positives on constructs accepted by glslang. Across glslang's `Test` suite (755 valid files), files reporting false errors dropped from 148 to 0:
  - `for`-init variables were leaked outside the loop; in GLSL they do not leak
  - Variables were treated as visible in their own initializer (`vec4 p = vec4(p, 1.0);` where the right-hand `p` refers to an outer `p`)
  - Variables declared together with a function-local struct definition (`struct S { ... } s;`) were reported as undeclared (CF0310)
  - Built-in redeclarations (`layout(origin_upper_left) in vec4 gl_FragCoord;`) and unsized array redeclarations were reported as duplicate declarations (CF0314)
  - Same-named input and output interface blocks in geometry shaders (`in block { ... } In[]; out block { ... } Out;`) were reported as duplicate declarations (CF0314) and missing members (CF0312)
  - Variadic built-ins (`abortEXT`, `coopMatPerElementNV`, etc.) were reported with wrong argument count (CF0402)
  - Function declarations marked `spirv_instruction` were reported as missing definitions (CF0311)
  - 64-bit integer literals (`1ul`) were reported as overflowing 32 bits (CF0511)
- CF0101 wording still said "Could not parse HLSL" even for GLSL files
- `__LINE__` and `__FILE__` in `#if` / `#elif` expressions were not expanded and evaluated as `0`
- GLSL: `gl_HitTEXT` / `gl_HitTNV` were allowed in intersection and miss shaders; glslang declares them only in any-hit and closest-hit shaders

## [0.3.2] - 2026-11-02

Added `--unity-generate` so Unity projects can be analyzed on machines without `Library` or the Unity Editor (such as GitHub-hosted runners).
Fixed false errors on standard URP shaders in Unity 6.3.26f1+ and bugs in macro `##` token pasting.
Full glslang-parity GLSL checks were moved to 0.3.3.

### Added

- `--unity-generate <folder>`: exports files and license notices needed for analysis:
  - Exports files and license notices from the Unity project's `Library/PackageCache` and Unity Editor.
  - Pointing `unity: generated` in the configuration file to the exported folder allows analyzing shaders that include package headers even on machines without `Library` or the Unity Editor (such as GitHub-hosted runners).
  - Lists packages and licenses for confirmation (`[y/n]`) before exporting; `--yes` is required in non-interactive environments (such as CI)
  - Copies files from the Unity Editor matching the project version; aborts if not found (can be specified with `--unity-editor`)
  - Notifies at analysis start if the Unity version, `packages-lock.json`, or `Library/PackageCache` packages changed since export (stderr in CLI, notification in VS Code extension)
  - `--env` displays whether exported files are being used

### Fixed

- Object-like macros (`#define NAME value ## 1`) did not paste tokens with `##`; now pastes according to C rules
- When the right-hand argument of `##` started with digits (`1D`, etc.), only the digits were pasted (`image ## 1D` became `image1 D`).
  Now pastes the entire contiguous sequence of letters and digits as a single token according to C rules
- Unity: keyword-qualified `#pragma target` (such as `#pragma target 4.5 DOTS_INSTANCING_ON` in URP's `DOTS.hlsl`) could analyze that shader variant under the default `#pragma target` shader model,
  causing 23 false UN0103 errors across Unity 6.6 URP shaders (Lit, SimpleLit, ComplexLit, BakedLit, Unlit, Particles, etc.) by falsely reaching `#error` (requiring Shader Model 4.5+) in `UnityInstancing.hlsl`.
  When both branches of such a keyword were merged into one tree, `#if SHADER_TARGET < 45` inside the branch was evaluated with the default value.
  Such keywords are no longer merged; the enabled variant is expanded with its target shader model
- `--help` still used the heading "Unity ShaderLab / HLSL static analysis tool" and listed only Unity file extensions for directory traversal;
  updated to match all supported targets (Unity, plain HLSL, Unreal Engine, GLSL, etc.)

## [0.3.1] - 2026-10-29

Added declaration, type, and call checks for GLSL files, and enabled hover, go to definition, completion, and signature help for GLSL in the VS Code extension (as previewed in 0.3.0).
To support this, C-family common rule IDs were renumbered under the `CF` prefix.
Fixed remaining false positives when analyzing the Unreal Engine 5.5 engine shaders (known issues from 0.3.0).

**Includes breaking changes** (see "Changed" below). Update rule IDs in suppression comments, configuration files, and baselines.
A mapping table and migration script are provided in [Migrating from 0.3.0 to 0.3.1](docs/en/guide/migration-0.3.1.md).

### Added

- Checks declarations, types, and calls in GLSL files using C-family common rules (CF) (undeclared names, type conversions, argument counts, constructors, missing members, paths not returning a value, etc.).
  HLSL-specific rules (HL) are not applied:
  - Types follow GLSL rules: implicit conversions depend on `#version` (none in ES or 1.10), values with different component counts do not convert, and `*` with matrices performs matrix multiplication
  - Built-in functions and variables use tables built from glslang 16.6.0 filtered by stage and `#version` (e.g., `gl_FragCoord` in a vertex shader is reported as undeclared)
  - Parses interface blocks (`uniform UBO { ... } ubo;` and unnamed instances), `layout(buffer_reference)` blocks, and type-side array dimensions (`float[3] a`)
  - Reads `#version` and defines glslang's predefined macros (`__VERSION__`, `GL_ES`, `GL_core_profile`, etc.).
    Previously undefined, preventing one side of `#if __VERSION__ >= 300` branches from being analyzed
  - Uses `symbols:` in the configuration file as variant axes (same syntax as HLSL) and parses both branches of `#ifdef`
  - When analyzing include files (`.glsl`) standalone, declarations from the including file are unknown, so undeclared-symbol checks are skipped and reported with CF0101 (info)
  - Verified zero errors and warnings across ~790 shaders from Vulkan (SaschaWillems, Vulkan-Samples) and GLSL ES (ARM OpenGL ES SDK)
- VS Code extension hover, go to definition, completion, and signature help now work in GLSL files (as previewed in 0.3.0).
  Uses GLSL types and built-ins; built-in hover and signature help sort glslang overloads starting with those matching the written argument types.
  Completion lists built-in functions and variables valid for the file's stage and version (`gl_FragCoord`, etc.) without HLSL types/functions, and suggests `#version` / `#extension` after `#`
- `--inspect` now supports GLSL files (shows per-variant expansion and syntax trees)
- Added variables declared together with struct definitions (`struct Light { ... } light;`, GLSL `uniform UBO { ... } ubo;`) to completion candidates
- Writing an unknown rule ID under `rules:` in the configuration file now reports TOOL0003 (warning) on that line
- Custom rules: added `StructDeclarationSyntax.Modifiers` (modifiers preceding the keyword, used to represent named-instance GLSL interface blocks as struct declarations)

### Changed

- **Breaking:** Renumbered 33 C-family common rules under the new `CF` prefix (`HL0310` -> `CF0310`, `HL0340` -> `CF0401`, etc.)
  so the same checks apply to GLSL and other languages. The 10 HLSL-specific rules (HL0003, HL0210, etc.) remain unchanged.
  0.3.0 IDs are no longer accepted; update suppression comments, configuration files, and baselines.
  See [Migrating from 0.3.0 to 0.3.1](docs/en/guide/migration-0.3.1.md) for the mapping table and migration script
- Custom rules: `IsArray`, `ArrayDimensions`, and `TryGetArrayLength` on `VariableDeclaratorSyntax` and `ParameterSyntax` now include type-side arrays (GLSL `float[3] a`).
  `ArrayRankTokens` continues to hold only trailing dimensions after the name; HLSL trees are unchanged

### Fixed

- CF0311 (missing function definition) was reported for calls inside functions unreachable from entry points.
  Compilers drop unused functions, so neither DXC nor FXC rejects them (both report only calls reachable from entry points).
  This resolved the 2 false positives in UE 5.5 `Substrate/SubstrateSubsurface.ush` (known issue in 0.3.0). Handled the same way across multi-value permutation variants.
  Still reported in units with unknown entry points
- Call checks (CF0401, CF0402, CF0403, CF0405) reported only the condition from the first matching tree (Pass or value variant).
  When argument types varied by value, only one failing value was listed. Now unions conditions across trees into a single diagnostic,
  while still reporting separately when the mismatch kind differs
- `--inspect` crashed on declarations written in macro arguments inside an included file using a macro defined in the including file
  (Unreal Engine's `#define FBoolType bool` in `LargeWorldCoordinates.ush` with `LWC_COMPARE_OP(..., FBoolType)` in `LWCOperations.ush`,
  included by many engine material shaders). Diagnostics on such tokens now point to the macro call site
- Unreal Engine: `--unreal-generate` missed several global macros defined in `GlobalBeginCompileShader`
  (`SHADING_PATH_DEFERRED`, `FORWARD_SHADING_FORCES_SKYLIGHT_CUBEMAPS_BLENDING`, `USES_BASE_PASS_VELOCITY`, etc.),
  and set `COMPILER_DXC` to `0` (it is `1` on PC Direct3D 12), causing 5 files including `BasePassPixelShader.usf` to discard variants reaching `#error` (CF0104). Fixed by:
  - Reading engine C++ `enum EShadingPath` and `namespace ERHIFeatureLevel { enum Type ... }` to compare against `GetShadingPath` and `GetMaxSupportedFeatureLevel`
  - Reading platform query functions in files without shader registrations (`RenderUtils.cpp`), and reading per-platform ini values (`FShaderPlatformCachedIniValue`) as console variables
- Unreal Engine: `--unreal-generate` ignored `return` statements inside branches with indeterminate conditions in `ShouldCompilePermutation`,
  treating `if (MaterialDomain == MD_PostProcess) { return ...; } return false;` as always false and skipping post-process material shaders (`FPostProcessMaterialPS` / `VS`).
  Conversely, classes where every path returns false (`FTrivialMaterialCHS`) are now treated as never compiled
- Unreal Engine: `--unreal-generate` did not follow namespace-qualified `ModifyCompilationEnvironment`
  (`DecalRendering::ModifyCompilationEnvironment`), leaving `IS_DECAL` undefined for decal classes and
  reporting `MainPS` missing in `DeferredDecal.usf` for `FDeferredDecalAmbientOcclusionPS` / `FDeferredDecalMobilePS` (known issue in 0.3.0)
- Unreal Engine: material shaders had no `MATERIALBLENDING_*` defined, whereas the engine always defines one based on the material blend mode.
  Now defaults to opaque (`MATERIALBLENDING_SOLID=1`), matching default materials; fixed false missing-return-path diagnostics on `FrameBufferBlendOp` in `MobileBasePassPixelShader.usf` (known issue in 0.3.0) and reaching `#error Unknown material blending mode` in `PathTracingMaterialHitShader.usf`

### Known Issues

- GLSL-specific checks (missing `#version`, functions/types unavailable in the `#version` or extensions, duplicate `layout(location / binding)`, built-ins invalid for the stage) are not implemented yet. Planned for 0.3.3
- GLSL 16-bit integer literal suffixes (`3s` / `3us` from `GL_EXT_shader_explicit_arithmetic_types`) fail to parse and are reported as syntax errors (CF0001). Planned fix in 0.3.3

## [0.3.0] - 2026-10-25

Added Unreal Engine shader analysis using shader registrations, permutations, and project settings extracted from engine and project C++.
`--unreal-generate` now also generates stubs for `Material.ush` and `VertexFactory.ush`, enabling declaration checks on material shaders.
Added HL0009 / UN0103 to report variants reaching `#error`, plus variant-aware APIs for custom rules.
Added GLSL syntax error checking (declaration and type checks follow in 0.3.1).

**Includes breaking changes** (see "Changed" below). Custom rules and custom environments must update syntax tree and environment type names and namespaces.
Users running Shaderlyn solely as a tool need no changes. See [Migrating from 0.2.1 to 0.3.0](docs/en/guide/migration-0.3.0.md).

### Added

- Added HL0009 (info) reporting variants reaching `#error`, and UN0103 (error) when a Unity shader variant reaches `#error`.
  Because Unity compiles every declared shader variant, a variant reaching `#error` breaks the shader (in Unity 6.6, `multi_compile` makes the entire shader render pink).
  Added `ShaderCompilation.ErrorConfigurations` / `GetErrorConfigurationCondition`, `ErrorConfiguration`,
  `PreprocessResult.ConditionalErrorDirectives`, and `IShaderEnvironment.PrepareVariant` to the public API
- Under `rules:` in the configuration file, wrapping a key in `/` specifies a regular expression matching full rule IDs (`/SL.*/: error`).
  Exact rule ID entries take precedence. Added `RuleSeverityPattern`, `severityPatterns` parameter on `AnalyzerOptions`, and `ShaderlynConfiguration.RuleSeverityPatterns` to the public API
- The CLI now uses the nearest configuration file per analyzed file (matching the VS Code extension), so folder-level config files apply only to files beneath them.
  Non-HLSL language files are analyzed with the environment matching their extension regardless of `environment` (e.g., `.wgsl` inside a Unity project is parsed as WGSL).
  Passing `--config` still forces that config file for all files
- Added the `glsl` environment: analyzes `.vert`, `.frag`, `.comp`, etc. and `.glsl` as GLSL even without a configuration file,
  reporting syntax errors (HL0001), preprocessor directive errors, and unresolved `#include` (HL0321), including in the VS Code extension.
  Declaration, type, and call checks plus VS Code hover, go to definition, and completion are planned for 0.3.1
  ([GLSL](docs/en/guide/environments/glsl.md))
- Added `godot`, `slang`, and `wgsl` environments (work in progress): collects files by extension without reporting diagnostics yet
- Added variant-aware APIs for custom rules ([API Reference](docs/en/custom-rules/api-reference.md)):
  - `ShaderNodeAnalysisContext.ReportWhen`: reports diagnostics conditioned on variants, intersecting the node condition with the tree variant, excluding impossible variants and `#error` variants,
    and merging diagnostics at the same location across Passes and variants by unioning conditions. `{0}` in the message receives the variant condition prefix.
    Also added `ConditionalReports` for analyzers not subclassing `ShaderRuleAnalyzer`
  - `NodeActionOptions` on `RegisterNodeAction`: invoke only inside functions reachable from entry points (`ReachableFromEntryPoints`),
    or only on nodes possible under a given variant (`When`, accepting a `SymbolCondition` or `#if`-style string such as `"defined(_A) && QUALITY >= 2"`)
  - `ShaderCompilation.EnumerateCallees`: traverses called functions with call depth and reaching variant condition
  - `ShaderCompilation.TryGetIdentifierUndeclaredCondition`: determines variants where a referenced global variable is undeclared (matching HL0315)
  - `ExpressionTypeBinder.GetTypesByConfiguration`: computes expression types per variant
  - `ShaderCompilation.IsRepeatedDeclaration` and `EnumerateRuleDeclarations(bool)` / `EnumerateRuleNodes(bool)` that optionally include repeated declarations (see "Changed" below)
  - Rewrote the cookbook recipe "Restricting functions based on conditional compilation symbols" using these APIs so calls outside `#ifdef` are also reported when executed under that variant
- Added an AI coding agent skill (`skills/shaderlyn-custom-rule/SKILL.md`) for authoring custom rules,
  guiding agents to check built-in rules first and use the syntax tree and semantic model instead of searching source text as strings
- Unreal Engine: `--unreal-generate` extracts the following from engine and project C++ and writes them to files.
  `.usf` files not listed under `units:` are analyzed per registered entry point and stage
  ([Unreal Engine environment](docs/en/guide/environments/unreal.md#generating-files-from-c)):
  - Shader registrations (`IMPLEMENT_GLOBAL_SHADER`, etc.): expands custom wrapper macros (`IMPLEMENT_SHADOW_PROJECTION_PIXEL_SHADER(...)`, etc.) and
    resolves `typedef` / `using` class aliases to the underlying template specialization
    (reducing unreadable registrations in UE 5.5 engine from 253 to 96). Reports names and counts of unreadable registration macros
  - Macros defined by shader classes (`SetDefine` / `SetDefineIfUnset` in `ModifyCompilationEnvironment`): defines stage macros (`PIXELSHADER=1`, etc.),
    single-valued class macros (such as Lumen's `LUMEN_HARDWARE_INLINE_RAYTRACING`),
    and shader platform macros (PC Direct3D 12 `SM6_PROFILE`, etc., including those derived from `DataDrivenPlatformInfo.ini`) on each compilation unit.
    Also reads integer `#define`s from headers shared between C++ and shaders (`Engine/Shaders/Shared`, such as `NANITE_RASTER_BIN_INIT`)
  - Permutations: enabled as variant axes via `unreal: permutations: true` (default: `false`). Evaluates
    `ShouldCompilePermutation`, `RemapPermutation`, and `ModifyCompilationEnvironment` per value combination, filtering out uncompiled combinations and
    exporting varying defines, flags (`CFLAG_AllowRealTypes`, etc.), and mutual exclusions.
    Enables 16-bit types in variants with `CFLAG_AllowRealTypes`
  - Project settings (console variables): C++ defaults (`TAutoConsoleVariable`) overridden by engine and project ini files (`DefaultEngine.ini`, etc.).
    Evaluates `GlobalBeginCompileShader` to compute global engine defines (`SUBSTRATE_ENABLED`, `USE_HAIR_TRIANGLE_STRIP`, etc.) and adds them to compilation units.
    Previously missing these macros caused `#ifndef SUBSTRATE_ENABLED` in `Substrate.ush` to define `SUBSTRATE_ENABLED=1` and analyze variants reaching `#error`
  - Material stubs `Material.ush` and `VertexFactory.ush`: enables declaration checks on material shaders (previously skipped with UE0002).
    `Material.ush` fills slots in `MaterialTemplate.ush` without per-material data.
    `VertexFactory.ush` is generated from C++ vertex factory registrations (`IMPLEMENT_VERTEX_FACTORY_TYPE`, etc.) and selects factories via `SHADERLYN_VERTEX_FACTORY`.
    Evaluates each shader class's `ShouldCompilePermutation` per vertex factory to include only compiled factories.
    Vertex factory `ModifyCompilationEnvironment` defines (`PARTICLE_SPRITE_FACTORY`, etc.) are applied before any file, matching the engine command line (included via `ShaderlynVertexFactoryDefines.ush` at the start of the unit).
    With `unreal: permutations: true`, vertex factories become a variant axis; otherwise one factory is chosen per class, splitting classes with different chosen factories into separate units
  - C++ evaluation details: platform query functions (`IsMobilePlatform`, `FDataDrivenShaderPlatformInfo::GetSupportsPrimitiveShaders`,
    `FSceneInterface::GetShadingPath`, etc.) evaluate for PC Direct3D 12 (SM6); simple RHI header getters
    (`RHISupportsRenderTargetWriteMask`, etc.) evaluate their body expression; `Substrate::IsSubstrateEnabled()` and `bool`-returning class methods (`IsSupported`) are evaluated;
    handles enum-to-macro loops (`SetDefine(XToString(static_cast<EX>(i)), i)`) and
    vertex factory comparisons (`Parameters.VertexFactoryType->GetFName() == FName(TEXT("..."))`);
    unevaluable member calls (such as function-static `CVar.Get(...)`) become unknown only for that subexpression while evaluating the rest
  - Public API additions: `Varying`, `Exclusions`, and `NeverCompiled` on `UnrealShaderClass`, `UnrealConsoleVariables`, `UnrealShaderClasses.ReadGlobalDefines`,
    `UnrealMaterialGenerator`, `UnrealVertexFactories`, `ShaderCompilationUnit.Enable16BitTypes`, `ShaderCompilation.IsPossibleIn`,
    `ShaderlynConfiguration.UnrealPermutations`, and `HlslEnvironmentOptions.SelectUnitPrelude`
- Unreal Engine: files where none of the registered classes compile for PC Direct3D 12 (SM6) under any permutation
  (mobile-only or console-only shaders) are skipped and reported with UE0003, even when permutations are not enabled as axes.
  Added `ShaderCompilationUnit.NotCompiledReason` and `ShaderCompilation.NotCompiledUnits` to the public API
- Unreal Engine: `--unreal-generate` records hashes of read ini files and the list, timestamps, and sizes of C++ files
  (`ShaderlynGenerationStamp.tsv`). Compares at analysis start and warns to regenerate if ini or C++ files changed
  (stderr in CLI, notification in VS Code extension; takes ~2 seconds on UE 5.5 engine).
  Added `UnrealGenerationStamp` and `UnrealGenerationStaleness` to the public API

### Changed

- **Breaking:** Moved the lexer, preprocessor, and most syntax tree nodes (expressions, statements, functions, structs, variables) into a new C-family package `Shaderlyn.CFamily`.
  Removed `Hlsl` from non-HLSL-specific type names (`HlslSyntaxToken` -> `ShaderSyntaxToken`, `HlslSyntaxNode` -> `ShaderSyntaxNode`, `HlslExpressionSyntax` -> `ExpressionSyntax`, etc.),
  moved nodes to `Shaderlyn.CFamily.Syntax`, and moved `Shaderlyn.Hlsl.Preprocessing` types to `Shaderlyn.CFamily.Preprocessing`.
  HLSL-only nodes (`ConstantBufferDeclarationSyntax`, `NamespaceDeclarationSyntax`) remain in `Shaderlyn.Hlsl.Syntax`.
  Parsed trees are now `ShaderSyntaxTree`, leaving only `HlslSyntaxTree.Parse` on `HlslSyntaxTree`.
  HLSL-specific tree properties (`CompileTargets`, etc.) are accessed via `tree.Hlsl()`.
  HLSL compiler/version settings on `PreprocessorOptions` (`Dialects`, `LanguageVersion`, etc.) moved to `HlslLanguageOptions`, passed via `PreprocessorOptions.Language`.
  See [Migrating from 0.2.1 to 0.3.0](docs/en/guide/migration-0.3.0.md)
- **Breaking:** Removed `Hlsl` from custom rule base class and context names: `HlslRuleAnalyzer` -> `ShaderRuleAnalyzer`,
  `InitializeHlsl` -> `InitializeShader`, `HlslAnalysisContext` -> `ShaderAnalysisContext`,
  `HlslNodeAnalysisContext<TNode>` -> `ShaderNodeAnalysisContext<TNode>`. Namespaces and usage are unchanged
- **Breaking:** Split the environment interface into language-agnostic `IShaderEnvironment` and HLSL-specific `IHlslEnvironment`.
  Renamed `HlslCompilationUnit` -> `ShaderCompilationUnit` and `HlslEntryPoint` -> `ShaderEntryPoint`.
  `compilation.Environment` and `HostEnvironment` now accept `IShaderEnvironment`. Existing `IHlslEnvironment` implementations only need type name updates
- **Breaking:** Removed `Hlsl` from type classification and shape names (`HlslTypeClass` -> `ShaderTypeClass`, `HlslNumericShape` -> `ShaderNumericShape`,
  `HlslNumericKind` -> `ShaderNumericKind`). Added `compilation.TypeSystem` (`ShaderTypeSystem`) for querying language types and built-ins.
  HLSL tables (`HlslTypeClassifier`, etc.) remain usable
- **Breaking:** Split macro redefinition with a different body out of HL0002 (preprocessor directive error, severity Error) into
  new rule HL0008 (Warning), since both DXC and FXC only warn and continue compiling with the later definition.
  If you configured HL0002 severity for macro redefinitions, configure HL0008 instead
- Preprocessing and parsing warnings (HL0004, HL0008) no longer halt undeclared-symbol checks for the block (no longer triggers HL0005);
  only errors that compromise analysis reliability halt those checks
- Built-in rules that emit conditional diagnostics (HL0311, HL0313, HL0350, HL0353, HL0360, etc.) now merge across trees (Passes and variants) by unioning conditions into one diagnostic,
  instead of reporting only the first tree's variant
- When analyzing a file across multiple compilation units (Passes, kernels, configured `units:`, Unreal registrations),
  declarations expanded from the same location with the same token sequence in an identical context (target, compiler/HLSL version, compile target, active symbols) are checked only in the first unit; variant tree declarations identical to the default tree are checked only in the default tree.
  Declarations whose referenced symbols or macros differ are still checked separately; diagnostics are unchanged.
  On UE 5.5 engine (526 files), per-registration analysis dropped from 386 s to 266 s, and with permutations enabled from 553 s to 334 s
- Lowered default severity of URP0002 (textures and samplers inside constant buffers) from warning to info,
  because compilers hoist them out of the constant buffer without affecting behavior or SRP Batcher compatibility (verified across APIs in Unity 2022.3 to 6.6 URP).
  Still reported as an error when targeting Metal with DXC in Unity 2022.3, where it fails compilation
- In DXC HLSL 2021, `ResolveCall` now resolves `select`, `and`, and `or` as built-in functions instead of undeclared functions.
  Availability is determined from the compiler and HLSL version (`IsKnownFunction` now takes the syntax tree); pre-2021 HLSL and FXC still treat them as undeclared

### Fixed

- Fixed false positives with multi-value symbols (configured `values:`, Unreal permutations):
  - Recognizes comparisons against named value macros (`#if QUALITY == QUALITY_LOW`) and reversed operand order (`#if SIZE_UINT1 == ELEMENT_SIZE`) as value conditions,
    fixing false redefinition diagnostics (HL0002) across `#elif` chains
  - Per-value trees now record default values assumed for other value symbols in the tree variant (`ShaderCompilation.GetTreeConfiguration`) and use it in duplicate declaration (HL0314), missing declaration (HL0315), and argument type (HL0340, etc.) checks
  - Per-value trees now apply `#define`s from the active value branch instead of reporting them as undeclared (HL0310)
  - Fixed units with differing value domains (e.g., 1 to 4 vs. 1 to 3) falsely treating out-of-range values as possible and reporting missing `#else` declarations (HL0310),
    or treating mutually exclusive values (`QUALITY == 1` and `QUALITY == 2`) declared in different units as simultaneously true and reporting `#error` (HL0009)
  - When any value condition in an `#if` / `#elif` chain cannot be enumerated, still builds trees for the symbol's remaining values so other branches are not missed
  - When a function body was split by value-based `#if` (`void MainCS(...)` followed by `#if X == 0 { ... } #endif #if X == 1 { ... } #endif`),
    both bodies were merged, causing HL0001. Branches starting with `{` are now merged only when preceding code ends with `;`, `{`, or `}` inside a function
  - Declarations split by another value axis inside an `#if` inactive under default values were reported as duplicates (HL0314),
    and assigning to such uniforms checked truncation (HL0353) against the first declaration's type; uniforms with multiple types in one tree now resolve types per variant
  - Functions duplicated per macro condition (`void F(inout float2 L[2][RADIX])` with conditional `RADIX`) kept only one overload candidate,
    causing false array length mismatch diagnostics (HL0344) in other variants (Unreal `GPUFastFourierTransform.usf`)
- Variants reaching `#error` are excluded from missing-declaration checks (HL0315, etc.) since they cannot compile
  (unless every variant reaches `#error`, which typically indicates mismatched analysis macros).
  Fixed false missing-declaration errors in `#if defined(_A) #error #else ... #endif` and false missing-return-path diagnostics (HL0360) in functions ending with `#else #error`
- HL0311 / HL0313 now intersect tree variants and exclude `#error` variants;
  HL0360 now attaches the variant condition when reporting missing return paths found in per-variant trees instead of reporting them unconditionally
- HL0313: an unconditional struct member from one tree was overwritten by a conditional member from a later tree
  (falsely reporting `FVertexFactoryInput.Position` in UE 5.5 `LocalVertexFactory.ush` as missing in one vertex factory)
- Including a header without `#if` inside a conditional block caused code after the include to lose the condition,
  falsely reporting struct members from the header as missing outside the condition (HL0313)
- Reused header expansion declarations were sometimes treated as distinct declarations between default and variant trees, causing false conditional missing-member errors (HL0313)
- In single-variant analysis (VS Code variant selector), shaders using required-one groups (`multi_compile MODE_A MODE_B`) failed to report undeclared names (HL0310, etc.) because the fixed symbol was treated as inactive in the tree variant
- Declarations starting with a macro whose initializer varied by variant (e.g., Unity CGPROGRAM `fixed4 col = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);`) emitted HL0007 and falsely reported missing variable declaration under `INSTANCING_ON` (HL0315)
- Duplication of statements containing conditional macros was always checked under FXC dialect, causing statements using DXC HLSL 2021 syntax (such as bit-fields) to fall back to per-variant expansion (HL0007)
- Identifiers that are global variables in one variant and parameters in another were reported as undeclared (HL0310) where used as parameters
- Default-value `#ifndef X` / `#define X` patterns in headers were reported as redefinitions (HL0002) when the file defined `X` conditionally
- Definitions across branches of unevaluable `#if` chains (`#if CONFIG_DOF_ALPHA` / `#elif DIM_RGB`) were reported as redefinitions (HL0002)
- Fixed parser issues:
  - Casts to `globallycoherent`-qualified types (`(globallycoherent RWByteAddressBuffer)x`) and `struct`-prefixed parameter types (`F(struct P p)`) caused HL0001
  - HLSL 2021 template calls with non-type expression arguments (`Setup< SAMPLES, !TWO_SIDED >(x)`) caused HL0001
  - Static member access on types with non-type expression arguments (`TLayout<T, X * Y>::RowSize`) caused syntax errors
  - Built-in type constructors `vector<T, N>(x)` / `matrix<T, R, C>(...)` were parsed as chained comparisons, causing syntax errors or HL0341
  - `_Pragma("...")` was left in token output, causing HL0001 (e.g., Unreal `SHADER_PUSH_WARNINGS_STATE`); now stripped like `#pragma`
  - Apostrophes inside `#error` / `#warning` messages (`doesn't`) were reported as unterminated character literals (HL0001)
  - Pasting an identifier with a digit-prefixed identifier via `##` (`Name##1x`) split into `Name1` and `x` (in C, `1x` is a single pp-token)
  - `__LINE__` and `__FILE__` were not expanded and were reported as undeclared (HL0310)
- DXR 1.1 `RayQuery` status constants (`COMMITTED_TRIANGLE_HIT`, etc.) were reported as undeclared (HL0310)
- Unity: in 2023.2+, `#pragma` directives (`multi_compile`, `vertex`, etc.) from `#include`d files were honored, whereas
  Unity only uses `#pragma` from files included via `#include_with_pragmas` chains (`#include` pragmas produce "unknown pragma ignored", verified in 2022.3 and 2023.2 to 6.6).
  Unity 2022.3 and unknown Unity versions continue to accept `#pragma` from any included file.
  Added `PragmaIncludeDirectives` to preprocessor options and stored ignored pragmas in `PreprocessResult.IgnoredPragmas`
- Unity: keyword-qualified `#pragma target 4.5 DOTS_INSTANCING_ON` now sets `SHADER_TARGET` for that keyword's variant,
  fixing URP `DOTS_INSTANCING_ON` being read with `SHADER_TARGET` 3.5 and reaching `#error` in `UnityInstancing.hlsl`
- Unreal Engine: including every uniform buffer caused collisions with shader-declared names (flattened uniform buffer resources),
  triggering duplicate declaration errors (HL0314, e.g., `HairStrandsVF_CullingIndexBuffer` in `HairStrandsTangent.usf`).
  Now follows all includes from each unit and includes only uniform buffers referenced as `Name.` or `Name .` in the source, matching the engine.
  Because include expansions cannot be shared across units with different uniform buffers, UE 5.5 engine analysis is ~10% slower
- Unreal Engine: omitted entries in `DataDrivenPlatformInfo.ini` defaulted to `0` instead of the engine defaults,
  causing `PLATFORM_SUPPORTS_VERTEX_SHADER_SRVS` / `PLATFORM_SUPPORTS_CLIP_DISTANCE` (defaulting to enabled) to be `0` on PC and pushing `InstanceCullingOcclusionQuery.usf` etc. into `#error`
- Unreal Engine: `--unreal-generate` did not recognize pointer-typed local variable declarations (`static IConsoleVariable* CVar = ...;`),
  reusing a same-named console variable from an earlier block and computing `PROJECT_SUPPORTS_LUMEN` etc. in `GlobalBeginCompileShader` as `0`
- Unreal Engine: units sharing the same first entry function and stage but different registration strings (`closesthit=A` vs. `closesthit=A intersection=B`)
  were not distinguished by class name, causing false duplicate declarations across vertex factories (HL0314)

### Known Issues

- GLSL checks only syntax errors; declaration, type, and call checks are planned for 0.3.1

The following false positives are planned to be fixed in 0.3.1. They remain when analyzing the UE 5.5 engine with generated files,
because material settings (blend mode, domain, decal settings) and Substrate configuration cannot be determined from C++ alone:

- `DeferredDecal.usf`: `MainPS` reported missing in `FDeferredDecalAmbientOcclusionPS` / `FDeferredDecalMobilePS` (HL0301)
- `MobileBasePassPixelShader.usf`: `FrameBufferBlendOp` reported as having a path not returning a value (HL0360) because no `MATERIALBLENDING_*` is defined
- `Substrate/SubstrateSubsurface.ush`: missing definitions reported for `PackColorLinearToGamma2AlphaLinear` / `UnpackColorGamma2ToLinearAlphaLinear` (HL0311)
- `VolumetricFogVoxelization.usf` (only when `unreal: permutations: true`): `FVertexFactoryInput.VertexId` reported missing for some vertex factories (HL0313).
  In practice, volumetric materials are not compiled with those vertex factories
  (re-investigated in 0.3.1: this was not a false positive; when usage flags such as Geometry Cache are enabled on a volumetric material, the engine does compile this combination and fails)

## [0.2.1] - 2026-10-16

Added `--unreal-generate` so Unreal Engine shaders can be checked with declarations generated from engine and project C++.
For Unity, aligned handling of shared code blocks (`HLSLINCLUDE`), `#include` inside headers, invisible leading characters, and entry points inside `cbuffer` with behavior verified in Unity 6.6.
Diagnostics in shared headers now show which shader and Pass included them.

**Patch version, but includes breaking changes** (rule ID renumbering; see "Changed" below). Previous IDs are no longer accepted; update suppression comments, configuration files, and baselines.
See [Migrating from 0.2.0 to 0.2.1](docs/en/guide/migration-0.2.1.md).

### Added

- Diagnostics in shared headers now include the `#include` trace showing which shader and Pass included them
  (e.g., `included from: A.shader(11:22) Pass "Forward" -> Common.hlsl(1:10)`). Identical diagnostics reported across multiple shaders are merged into one entry listing the traces.
  Control trace output with `--include-trace first|all|none` (config: `report: include-trace`); defaults to the first trace plus a count of remaining traces.
  Recorded as `includedFrom` in `json`, `relatedLocations` in `sarif`, and navigable related locations in VS Code.
  Because the cache format changed, 0.2.0 caches are ignored and files are re-analyzed
- Unreal Engine: `--unreal-generate <folder>` extracts build-generated includes from engine and project C++
  (uniform buffer declarations `/Engine/Generated/UniformBuffers/...`, `GeneratedUniformBuffers.ush`, `GeneratedInstancedStereo.ush`).
  Pointing `unreal: generated` in the configuration file to that folder maps it to `/Engine/Generated`.
  Also exports macro names defined from C++ (`SetDefine`, `SET_SHADER_DEFINE`, permutation dimensions) so they are not flagged as HL0310.
  Across UE 5.5 engine shaders, shaders eligible for declaration checks increased from 8 to 460 out of 522
  ([Generating files from C++](docs/en/guide/environments/unreal.md#generating-files-from-c))
- Unreal Engine: reads `/Engine/Generated/ShaderAutogen/AutogenShaderHeaders.ush` written by the editor under `Intermediate/ShaderAutogen/<Platform>`
- Treats `sizeof` as a built-in operator (no longer flagged as HL0310)
- Added Unreal Engine-specific rules [UE0001](docs/en/rules/UE0001.md) (declaration checks skipped because engine-generated files are missing; points to `--unreal-generate`) and
  [UE0002](docs/en/rules/UE0002.md) (skipped because per-material `Material.ush` / `VertexFactory.ush` contents are unknown;
  can be silenced via `UE0002: none` under `rules:` if not needed)
- [HL0303](docs/en/rules/HL0303.md) (warning) / [HL0304](docs/en/rules/HL0304.md) (error): entry point function declared inside a `cbuffer`
  (happens when `#include` inside a `cbuffer` pulls in a function). FXC compiles it, whereas DXC cannot find the entry point
  (Unity's DXC crashes with "Lost connection with shader compiler process"). Reports HL0303 if only FXC compiles it, or HL0304 if DXC compiles it
- [UN0002](docs/en/rules/UN0002.md) (warning): duplicate BOM at the start of a `.shader` file. Unity accepts it, so this is reported as a warning instead of a syntax error (SL0001)

### Changed

- **Breaking:** Renumbered rule IDs to match prefix semantics (`HL` for C-family common rules, `SL` for ShaderLab, `UN` for Unity-specific rules)
  ([Rule list](docs/en/rules/README.md)). See [Migrating from 0.2.0 to 0.2.1](docs/en/guide/migration-0.2.1.md):
  - Analysis status notices across all environments: SL0002 / SL0003 / SL0004 -> HL0005 / HL0006 / HL0007
  - Unity-specific behavior (prefix `UN`, grouped by first two digits): file loading UN00xx (SL1056 -> UN0001),
    preprocessing and includes UN01xx (SL1055 -> UN0101), compiler selection UN02xx (SL1050 -> UN0201, SL1051 -> UN0202,
    SL1053 -> UN0203, SL1054 -> UN0204, SL1052 -> UN0205), stages UN03xx (HL0302 -> UN0301). New rules UN0002 / UN0102 follow the same grouping
  - Previous IDs are no longer accepted; update suppression comments, `rules:` in configuration files, baselines (regenerate with `--write-baseline`),
    and any CI scripts filtering by rule ID
- Unreal Engine: chooses HLSL language version per shader according to `EnablesHLSL2021ByDefault` in `DataDrivenPlatformInfo.ini`.
  On UE 5.5 PC, global shaders parse as HLSL 2021 and material shaders (including `Material.ush`) parse as 2018.
  Even in 2018 shaders, 2021 declarations such as `template` are not flagged (since C++ can enable 2021 per shader).
  Setting `hlsl: version` still forces that version for all shaders. Eliminated 110 HL0003 (`template`) diagnostics on engine shaders
- Unreal Engine: defines `IS_MATERIAL_SHADER=1` on material shaders, matching the engine
- Unreal Engine: when only engine-generated files are missing, reports UE0001 / UE0002 instead of SL0002 (HL0005 in 0.2.1).
  Update suppression comments and baselines referencing SL0002 accordingly

### Fixed

- Unity: aligned shared code blocks (`HLSLINCLUDE` / `CGINCLUDE`) with Unity 6.6. Unity concatenates all shared blocks of the same kind in file order
  and prepends them to every matching program block (including blocks written after a Pass, or inside another SubShader or Pass).
  Previously only enclosing blocks were prepended in place, causing false HL0310 for macros in later `HLSLINCLUDE` blocks and missing functions from other SubShaders,
  while falsely including `CGINCLUDE` in `HLSLPROGRAM` (which Unity does not)
- Unity: when other headers resolved but Unity built-in headers (`UnityCG.cginc`, etc.) did not, HL0321 gave no fix guidance;
  now suggests `--unity-editor` when the Editor cannot be found
- Unity 6.3.26f1+ (including 6.4, 6.5, 6.6) stores built-in headers (`UnityCG.cginc`, etc.) in `Data/Resources/CGIncludes` instead of `Data/CGIncludes`,
  which caused CGPROGRAM shaders to fail with TOOL0004 and prevented Editor detection
- Leading non-breaking space (U+00A0) in `.shader` files was treated as whitespace; Unity rejects it as a syntax error, so it is now reported as SL0001
- Entry point functions inside `cbuffer` were falsely reported as missing (HL0301)
- Passing an unwritable path to `--cache` previously failed only after analysis with raw exception names (`UnauthorizedAccess_IODenied_Path`, etc.).
  Now reports actionable reasons upfront (permission denied, path is a folder, missing drive, device names like `NUL`) and cleans up failed `.tmp` files;
  unreadable input files, configuration files, and baselines report similarly clear errors
- When multiple Passes included the same header and only some declared a keyword,
  Passes without the keyword still attached that keyword condition to `#if` branches inside the header,
  causing false conditional HL0310 and HL0360 diagnostics
- Unity: when `#include "..."` inside a header does not resolve relative to that header, Unity 6.6 falls back to resolving relative to the including `.shader`.
  Shaderlyn previously reported HL0321; it now resolves via the fallback, continues analysis, and warns with [UN0102](docs/en/rules/UN0102.md) that shaders in other folders will fail to find it,
  attaching a quick fix with the header-relative path
- When reusing cached include expansions, nested includes' unresolved-include records were dropped from the outer include record,
  causing parallel runs to nondeterministically treat declarations as complete and run declaration checks (previously producing 43 false HL0310 diagnostics on Unreal Engine shaders)

## [0.2.0] - 2026-10-14

Added support for environments beyond Unity (plain HLSL compiled with DXC, Unreal Engine, and custom engines).
Unity-specific code was split into the `Shaderlyn.Unity` package, requiring updates to some custom rules (see **Breaking:** below).
See [Migrating from 0.1 to 0.2](docs/en/guide/migration-0.2.md).
Unity shader analysis results are unchanged from 0.1.1 (verified by diffing all diagnostics across Unity built-in shaders and fixtures).

### Added

- Select the analysis environment via `environment` in the configuration file or `--environment` on the CLI:
  `unity` (default), `hlsl`, or `unreal` ([Using Shaderlyn outside Unity](docs/en/guide/environments.md))
- Plain HLSL environment (`environment: hlsl`): define compilation units under `units:` (`files`, `entry`, `target`, `defines`, `symbols`) and
  variant axes under `symbols:` (`name`, `values`, `one-of`, `at-most-one`).
  Derives DXC target macros (`__SHADER_TARGET_STAGE`, etc.) from `target`. Language version is configured with `hlsl: version` (default: 2021)
- Unreal Engine environment (`environment: unreal`, `Shaderlyn.Unreal` package) for `.usf` / `.ush` files.
  Resolves virtual paths (`/Engine/...`, `/Project/...`, `/Plugin/...`) via `unreal:` (`engine`, `project`, `virtual-paths`).
  Build-generated includes (`/Engine/Generated/...`) are not treated as errors; instead, undeclared-symbol checks pause with SL0002.
  Because uniform buffer headers (`GeneratedUniformBuffers.ush`, `UniformBuffers/...`) declare no functions and
  `GeneratedInstancedStereo.ush` declares only 3 known functions, call argument checks (HL0340 / HL0341) still run when only those are missing
  (`IHlslEnvironment.GetFunctionsDeclaredIn`, `ShaderCompilation.MayLackOverloadsOf`)
- Multi-value symbols (`QUALITY ∈ {0, 1, 2}`): evaluates `#if QUALITY == 2`, `#if QUALITY >= 1`, `#if QUALITY` per value,
  attaching conditions such as `QUALITY == 2` to diagnostics (shortened to `QUALITY != 0` when all values except one match)
- HLSL 2021 syntax (`template`, `enum class`, operator overloading, member functions, bit-fields) is accepted in the plain HLSL environment
- Shader Model 6.1 to 6.9 built-in functions (mesh shaders, `WaveMatch`, `WaveMultiPrefix*`, `QuadAny`, `QuadAll`, `Barrier`, etc.),
  descriptor heaps (`ResourceDescriptorHeap`, `SamplerDescriptorHeap`), `RayQuery`, `FeedbackTexture2D`, `RasterizerOrdered*` types,
  and mesh shader parameter modifiers (`vertices`, `indices`, `primitives`, `payload`). `select` / `and` / `or` treated as built-ins under HLSL 2021
- Extension points for custom engine environments (`IHlslEnvironment`, `HostEnvironment`, overloads on `Program.RunAsync` and `ShaderLanguageServer`).
  Example provided in the cookbook ([Custom engine environment](docs/en/custom-rules/cookbook.md#custom-engine-environments))
- VS Code extension: signature help now includes HLSL 2021 `template` functions (`template<T, U> T Mix(T a, U b, float t)`)
- VS Code extension: opens `.hlsli`, `.usf`, and `.ush` files; variant selector supports choosing values for multi-value symbols (`QUALITY = 2`)
- `--env` displays the active environment and its settings (axes and compilation units for plain HLSL, virtual path mappings for Unreal)
- Configuration option `hlsl: compiler` (`dxc` / `fxc`), and `hlsl: version` now accepts `2016` and `2017`
- SL1056: reports UTF-16 files in Unity (Unity cannot read UTF-16 even with BOM, verified in 2022.3 / 6.3 / 6.6),
  at the start of `.shader` files or on the `#include` line for included headers.
  Detects UTF-16 with or without BOM (`SourceText.Load`, `FromBytes`, `IsUtf16`) and analyzes UTF-16 normally in non-Unity environments
- `--min-severity` CLI flag and `report: min-severity` config option (configurable per output format `text`, `json`, `sarif`, `github`). Exit code still follows `--error-on` across all diagnostics before filtering
- Unity environment determines per Pass and per graphics API whether FXC or DXC (HLSL 2018) compiles the shader
  (`#pragma use_dxc`, `never_use_dxc`, DXC-requiring `require`, `UNITY_DEVICE_SUPPORTS_*` keywords, and Unity 6.6 Shader Compiler Backend),
  following version-specific rules measured on Unity 2022.3 to 6.6. Passes compiled with DXC no longer report HL0003 for `enum`, etc.
- HL0003 reports syntax and types unsupported by any API targeted by a Pass, naming the API and compiler
  (e.g., `enum is not supported on dx11 (FXC)`): `int64_t` / `float32_t` / `float16_t` on FXC,
  16-bit types on DXC without `-enable-16bit-types` (accounting for keywords such as `UNITY_DEVICE_SUPPORTS_NATIVE_16BIT`),
  `interface` global variables (error on DXC and FXC < SM 5.0), DX9 syntax (`sampler2D`, `tex2D`, etc.) on standalone DXC,
  and `uniform` parameters on entry points in DXC
- HL0354 (info): `for`-init variable used outside the loop (accepted by FXC and pre-2021 HLSL, error in HLSL 2021)
- HL0349: `&&`, `||`, or `?:` on vectors or matrices in HLSL 2021 (suggests `and()`, `or()`, `select()`)
- Reports TOOL0003 when `hlsl: enable-16bit-types` is combined with `compiler: fxc`, HLSL < 2018, or `target` < Shader Model 6.2
- HL0348: `++` / `--` on struct values under FXC (silently a no-op without error); reported as HL0346 with API details if reachable by DXC
- SL1055: `#pragma once` is ignored in Unity (verified in Unity 2022.3 / 6.3 / 6.6 that a second include causes redefinition errors).
  Unity's preprocessor now ignores `#pragma once` to match actual Unity behavior
- SL1050 / SL1051 / SL1053 / SL1054: `#pragma use_dxc`, `never_use_dxc`, and `require` directives that do not work as intended for the target APIs or Unity version.
  Split by fix kind: ignored directives (SL1050), directives breaking DX11 (SL1053), combinations whose result flips by Unity version (SL1054), and advisories (SL1051).
  Messages follow a three-sentence structure (what happens, which compiler is used, how to fix), covering ignored API names, DX11-breaking pragmas, version-flipping combinations, pragmas in included files ignored from 2023.2+, and deprecated `d3d11` in 6.6
- SL1052: `half` or similar types inside constant buffers in passes with native 16-bit types enabled (`require native16bit`, `UNITY_DEVICE_SUPPORTS_NATIVE_16BIT`),
  where Unity writes 32-bit values and the shader reads them incorrectly (white becomes `(0, 1.875, 0, 1.875)` on DX12)
- Configuration keys `unity: version`, `unity: graphics-apis`, and `unity: shader-compiler-backend`.
  When omitted, automatically read from `ProjectVersion.txt`, `ProjectSettings.asset`, and build profiles and displayed by `--env`.
  Allowed syntax is determined from compiler and version tables verified against FXC and DXC 1.8 (`HlslDialect`, `HlslLanguageFeatures`)
- Configuration key `hlsl: enable-16bit-types` (DXC `-enable-16bit-types`); defines `__HLSL_ENABLE_16_BIT=1` when `true`
- Parses DirectX 12 shader syntax: `export` modifier, parameter attributes and Work Graphs types (`[MaxRecords(2)] NodeOutput<T>`),
  line continuations inside strings (root signature macros), `using namespace dx;`, `1.#INF`, parenthesized comma expressions, and `struct [raypayload]`
- Parses HLSL 2021 `enum` / `enum class` and treats enumerators as declared names (`Mode m = Opaque;`, `Filter::Linear`),
  as well as namespace-qualified casts (`(AnalyticPrimitive::Enum) x`). Represented by `EnumDeclarationSyntax`
- Parses HLSL 2021 operator overloads (`Complex operator+(Complex other)`, `operator[]`, `operator()`) as functions (`FunctionDeclarationSyntax.IsOperator` / `OperatorTokens`), checks their bodies,
  and resolves result types of expressions such as `(a + b).re`
- Checks HLSL 2021 struct method calls (`s.Get()`): reports missing methods (HL0312), argument count mismatches (HL0341),
  and tracks return types (`s.Get().q`, `s[0]` via `operator[]`, `s(0.5)` via `operator()`), including inherited methods
- Parses and checks bodies of HLSL 2021 `template` functions and structs. Types containing type parameters (`T`) are treated as unknown so they do not trigger false positives.
  Supports explicit type arguments (`Twice<float4>(x)`, `buffer.Load<float4>(i)`) and DXC-style type deduction from call arguments,
  substituting return types (`Twice(p).q` -> HL0312)
- Checks members of HLSL 2021 template structs (`Box<float4> b`): reports missing fields/methods (HL0312),
  substitutes type parameters (`T v;` -> `float4`), and supports parameterized bases (`struct Derived : Box<T>`)
- New rule HL0346 (invalid operator on struct): operators on structs without overloads (`a + b`, `-a`, `a == b`),
  operations where only the right operand is a struct (`2 * a`), ternary expressions selecting structs (`k > 0 ? a : b`), compound assignments and increment/decrement (`a += b`, `a++`),
  non-overloadable operator definitions (`operator++`, `operator+=`, `operator<<`), and out-of-struct operator definitions (error in DXC 1.8)
- New rule HL0347 (enum type mismatch): assigning numbers or other enums to an enum (`Mode m = 1`),
  using `enum class` values as numbers (`int x = Mode::A`), operators on `enum class` (`Mode::A + 1`, `m == 1`), and incrementing/decrementing enums.
  Missing enumerators (`Mode::C`) are reported as HL0312
- Checks implicit conversions involving structs in HLSL 2021: between unrelated structs (`P p = q`) and between numbers and structs (`P p = 0`, `float f = p`),
  reported as HL0350 (init/assignment), HL0340 (arguments), and HL0351 (return). Derived-to-base struct conversions are allowed
- Parses HLSL 2021 `class` / `interface` like structs (checking members, methods, inheritance) and
  explicit `template` specializations (`template<> float Twice<float>(float x)`, `template<> struct Box<float>`)
- Recognizes `this` inside HLSL 2021 struct methods (`this.x`)
- New rule HL0345 (cannot deduce template type arguments from arguments): reports `MaxOf(k, h)` (`float` vs `half`), `MaxOf(1.0, k)` (unsuffixed literal vs `float`),
  mismatched `vector<T, N>` shapes (`float4` passed to `vector<T, 3>`), and substitutes `vector<T, N>` return types. Argument count mismatches on template functions report HL0341.
  Added `TemplateDeclarationSyntax` and `InvocationExpressionSyntax.TypeArgumentTokens`
- In the plain HLSL environment, skips missing function definition diagnostics (HL0311) for libraries (`lib_6_x`) and units with unknown targets,
  where definitions may live in linked libraries (`HlslCompilationUnit.AllowsExternalDefinitions`)
- Added `environment` input to the GitHub Action
- Added per-environment configuration templates and sample shaders ([samples/environments](samples/environments/)),
  including HLSL 2021 and DXR library (`lib_6_6`) examples for plain HLSL

### Changed

- Unreal Engine environment now defines `COMPILER_SUPPORTS_HLSL2021=1` when `hlsl: version: 2021` and always defines `HAS_INVERTED_Z_BUFFER=1` (matching the engine).
  `--env` now labels predefined macros as "Defined macros" and shows the actual active values
- SL1011 message now clarifies Queue offset syntax (`'Geometry+1'`, `[queue name] [offset]`)
- Revised diagnostic messages and rule titles for consistency in Japanese wording and formatting (standardized variant condition prefix, HL0003 environment label, and EOF missing-token wording). Rule IDs and locations are unchanged, so existing baselines remain valid
- **Breaking:** Moved Unity-specific types to the `Shaderlyn.Unity` package (`Shaderlyn.Unity` namespace):
  `PropertySymbol`, `ShaderPropertyKind`, `PropertyTypeCompatibility`, `ShaderSymbols`, `ComputeKernels`, `ProgramBlockExtractor`,
  `UnityPackageIncludeResolver`, `UnityShaderStubs`, and render pipeline profiles (`Shaderlyn.Unity.Profiles`).
  Replaced `SymbolGroup` with `VariantSpace` / `VariantGroup` (`Shaderlyn.Core.Syntax`)
- **Breaking:** Moved `ShaderCompilation.Create(text, tree, options)` and `CreateForHlsl(text, options)` to
  `UnityCompilation.Create` / `UnityCompilation.CreateForHlsl`. `ShaderCompilation.Create` now takes compilation units and an environment
- **Breaking:** Moved `ShaderCompilation` properties/methods (`Properties`, `ShaderLabTree`, `ShaderName`, `Profile`, `IsStandaloneHlsl`, `IsReferencedFromShaderLab`,
  `IsDeclaredButNeverUsed`, `CountIdentifierOccurrences`, `GetMaterialConstantBuffers`) to `compilation.GetUnity()` (`UnityShaderModel`),
  and `AnalyzedProgram` properties (`Block`, `IncludeBlocks`, `Pass`, `PassName`) to `program.GetUnityBlock()` (`UnityProgramBlock`)
- **Breaking:** Moved `Profile`, `UseFallbackMacros`, and `DefaultPredefinedMacros` from `SemanticsOptions` to `UnityOptions`.
  `SemanticsOptions.PredefinedMacros` now uses `null` to mean "environment defaults"
- **Breaking:** `PreprocessorOptions.Dialects` now stores a sequence of `HlslDialect` (defaulting to FXC instead of HLSL 2018),
  with `LanguageVersion` kept as shorthand for single-DXC mode. `HlslIntrinsics.IsKnownFunction` now takes `HlslLanguageFeatures` instead of `HlslLanguageVersion`.
  `HlslLanguageVersion` enum values now match the year numbers (`Hlsl2018 = 2018`), with `Hlsl2016` and `Hlsl2017` added
- **Breaking:** Moved `profile` under the `unity:` section in configuration files. Top-level `profile` is still read with a TOOL0003 warning
  (note that default `--error-on warning` exits with code 1, so move it before upgrading)
- **Breaking:** Passing `--profile`, `--unity-project`, or `--unity-editor` with a non-Unity environment is now an error
- Language server: searches upward from the opened file for the nearest configuration file (matching the CLI; previously only checked the workspace root).
  Edits to configuration files take effect on the next analysis without reloading the window
- Unity environment now parses `.hlsli`, `.usf`, and `.ush` as HLSL when passed by filename (previously parsed as ShaderLab, causing SL0001)
- Language server: added `declared` and (for multi-value symbols) `variable` / `value` to each entry in `shaderlyn/conditionSymbols` while preserving `declaredByPragma`
- HL0301 message replaced hardcoded `#pragma {0}` with `{0}`, keeping Unity wording unchanged while displaying `entry specified in configuration` for plain HLSL
- HL0003 title updated to "Syntax not supported in this environment"; message adapts to the environment (Unity shaders vs. HLSL 2018 in plain HLSL / Unreal)
- SL0002 message subject now adapts to environments without a whole-file tree
- Language server: added `groups` (all group indices a symbol belongs to) and per-group `requiresOne` to `shaderlyn/conditionSymbols`

### Fixed

- On Linux and macOS, `#include` paths using `\` (`..\Lib\Lib.hlsl`) failed to resolve (HL0321); now normalized like `/` matching Unity
- User header functions whose body varied by `#if` (introducing local variables conditionally) caused false HL0310 diagnostics when those variables were absent in the default tree (e.g., `leftRight` in HDRP `SubpixelMorphologicalAntialiasing.hlsl`)
- Diagnostic deduplication did not distinguish files, dropping diagnostics at identical character offsets in included headers vs. the main file (HL0310, HL0340, HL0341, HL0312, etc.)
- VS Code extension: saving edits to an included header left diagnostics at stale line numbers because cached header contents were reused; saving a header now reloads it and re-analyzes all open shaders
- Undefined function-like macros (`DECLARE_TEX(_Main);`, `FACE_PARAM(face)` in parameter lists) emitted multiple HL0001 syntax errors at the same position; now collapsed into a single message reporting the undefined macro, and syntax errors emit at most one diagnostic per position
- SL0001 now explains invisible leading characters (zero-width space, etc.) and BOM-less UTF-16 files
- Functions inside `#if` / `#elif` whose bodies also contained `#if` lost their enclosing branch condition ("always"), causing false duplicate declarations (HL0314); conditional macro branches containing code and nested `#if` are now merged properly
- Implicit `this.` calls to sibling struct methods and calls to functor parameters (`template<typename F> void R(F WritePixel) { WritePixel(...); }`) were resolved against same-named global functions, causing false HL0340 / HL0341
- Shaders with unresolved includes checked HL0340 / HL0341 against visible overloads only, even though additional overloads could exist in missing headers
- Overloads differing only in array dimensions (`float a[4]` vs. `float a[2][4]`) or template arguments (`V<float, 3>` vs. `V<float, 1>`) were reported as duplicate declarations (HL0314)
- `a < b, c > (d)` was parsed as a template call even when `a` was not a template, causing false argument count errors (HLSL 2021)
- Conditionally redefined macros emitted duplicate HL0002 diagnostics (one conditional, one unconditional) at the same location; now merged into the conditional diagnostic
- Added `#pragma once` support (for non-Unity environments); previously Unreal Engine headers were expanded repeatedly, causing false HL0314, HL0002, HL0320, and 5-minute analysis times per shader (`BasePassPixelShader.usf` dropped from 299 s to 2 s; 522 engine shaders finish in 2.5 minutes)
- Local variables in functions in different files whose opening braces happened to sit at the same byte offset were reported as duplicates (HL0314); cross-file duplicate messages now include the file name
- Multiple overloads generated by a single macro expansion (`DEFINE_FOR_ALL(DEFINE_MIN)` producing `min2(float2x2, ...)` and `min2(float3x2, ...)`) were collapsed into one, causing false HL0340 on valid calls
- Re-including the same header with different macros to generate differently named functions (e.g., Unreal `DoubleFloat.ush`) reported functions from the second include onward as HL0310
- `_Static_assert(expr, "msg")` / `static_assert(...)`, binary literals (`0b1010`), global-scope qualifiers (`::Func(...)`), and static members on generic types (`TVec<float, 2>::Const(1.0)`) were reported as HL0001 despite being valid in DXC (added `GenericNameExpressionSyntax`)
- Operations between an unknown-type left operand and a struct were falsely reported as HL0346 (the left struct could define an operator)
- Statements using two or more conditional macros previously duplicated only one and fell back to per-variant expansion for the other (causing SL0004 when token kinds differed); now duplicates combinations up to 8 variants
- Conditional macro regions that also contained code were expanded per variant instead of merged; now merged when there is no `#undef` or nested `#if`, duplicating statements at use sites
- Errors inside `#ifdef _A` branches of user-authored included headers were missed because skipped-branch names were recorded by name only; user headers now track positions and report conditional diagnostics accurately
- Unhandled conditional regions inside user-authored headers did not emit SL0004 (Unity and package headers remain silenced)
- Conditional macros defined in user headers, redefined after `#undef`, or split by nested `#if` were not duplicated at use sites (causing SL0004); `#undef` now narrows prior definition conditions
- Macros defined in 3+ branches (`#if ... #elif ... #else` or separate `#ifdef` blocks) were not duplicated at use sites (`if (v > 0) BODY` where `BODY` varies between block and statement caused SL0004); `#define`-only regions now duplicate up to 4 variants into a single tree ([Macros whose bodies vary by condition](docs/en/guide/conditional-compilation.md#33-macros-whose-definitions-depend-on-conditions))
- Statements ending in a conditional macro immediately followed by `#ifdef` or an enclosing `}` failed to duplicate and reported SL0004
- Nameless `#define` / `#undef` / `#ifdef` HL0002 diagnostics pointed to `<unknown>` instead of the file
- `.compute` files without `#pragma kernel` asked for `#pragma vertex / #pragma fragment` in HL0302 instead of `#pragma kernel`
- `sampler_state` in `sampler2D s = sampler_state { ... };` was reported as undeclared (HL0310)
- Always-enabled device keywords without `_` (such as `multi_compile UNITY_DEVICE_SUPPORTS_WAVE_32`) were treated as having a disabled FXC variant, causing false HL0003
- Compiler-switching keywords like `UNITY_DEVICE_SUPPORTS_NATIVE_16BIT` were flagged as unused (HL0331) when not referenced in `#if` conditions
- Running without `--unity-project` reported HL0321 on `../Lib/Lib.hlsl`, `Assets/...`, and `Packages/...` without explanation; now suggests `--unity-project` with the detected project path when applicable, notes out-of-scope paths, and includes the config file's folder in the readable root
- Passing a bare filename without a directory (`shaderlyn Main.shader`) failed to resolve sibling headers
- Out-of-root include paths now explain in HL0321 why they were not read and how to fix it
- SL1050 treated `#pragma use_dxc` in user headers as written directly inside a program block
- Explicit bit-width vector constructors (`uint64_t2(...)`, `float16_t4(...)`) were reported as undeclared functions (HL0310)
- `select`, `and`, and `or` were restricted to HLSL 2021 only, causing false HL0310 in DXC 2018 (DXC 1.8 accepts them in all versions)
- When compiling strictly as HLSL 2021, using a `for`-init variable outside the loop is now reported as HL0310 (previously allowed as in FXC)
- `GatherRed` and related methods on `Texture2D<float3>` returned the element type (`float3`) instead of a 4-component vector (`float4`), causing false HL0350
- Variables sharing the same name as a struct (`ConstantBuffer<Constants> Constants`) were reported as duplicate declarations (HL0314) despite being accepted by DXC
- VS Code extension variant selector: a symbol belonging to two groups (`#pragma` lines, `at-most-one` in config) merged the two groups into one, preventing selecting non-conflicting symbols (`A` and `C` across `[A, B]` and `[B, C]`) or allowing conflicting symbols depending on group order
- Providing a list or mapping for a scalar configuration key (`environment`, `profile`, `version`, rule `severity`, etc.) was silently ignored; now reported as TOOL0003
- HLSL 2021 struct inheritance (`struct D : B`) reported base members (`d.x`) as missing (HL0312) and ignored base fields in brace initializers (`D d = { ... }`, HL0352). Added `StructDeclarationSyntax.BaseType` / `BaseTypeName`
- `class` / `interface` were reported as HL0003 in HLSL 2018 (including Unity); both FXC and all versions of DXC accept them
- `enum` was reported as HL0003 in DXC HLSL 2018 (`hlsl: version: 2018`, Unreal default); DXC supports `enum` since 2017
- Forward declarations of structs (`struct Light;`, HLSL 2021 `class ObjModelLoader;`) were reported as syntax errors (HL0001)
- Variables declared directly after a struct definition (`struct Light { ... } g_light;`) were reported as undeclared (HL0310)
- `--env` printed `Packages/<name>/... cannot be resolved` even in non-Unity environments
- Casts to types containing commas inside angle brackets (`(vector<float, 3>) x`) failed to parse and were reported as HL0001

## [0.1.1] - 2026-10-04

Now reports additional errors missed in 0.1.0, so diagnostic counts may increase on existing code.
If your CI uses `--error-on`, check locally before upgrading.

### Added

- [HL0332](docs/en/rules/CF0203.md): reports conditions that are unsatisfiable in every variant (such as `#if _DETAIL == 2`)
- Added a "Symbol Handling" tab to `--inspect`, showing per symbol whether branches were merged or expanded per variant and which `#if` caused it

### Changed

- Statements split by mid-statement `#if` and statements using conditional macros are now duplicated per branch/definition,
  reducing per-variant expansion and catching errors that occur only when separate `#if`s are active together (such as [HL0312](docs/en/rules/CF0312.md) under `_A && _B`)
- Simplified conditions displayed in diagnostics and hover using declaration constraints
  (under `#pragma multi_compile _A _B`, `!_B` is shown as `_A` and `!_A && _B` as `_B`)
- [HL0352](docs/en/rules/CF0412.md): counts elements and members per variant,
  reporting mismatches caused by conditional elements/members on only one side and attaching the failing variant to the message
- VS Code extension: filters completion candidates by cursor context, showing
  directives after `#`, pragmas after `#pragma`, and symbols and macros in `#if` / `#ifdef`,
  while suppressing HLSL candidates inside comments, strings, and ShaderLab sections

### Fixed

- Declarations using conditional macros (`#ifdef _A` / `#define CTYPE float3` / `#else` / `#define CTYPE float4`) showed only one variant's type on hover

## [0.1.0] - 2026-10-02

Initial public release.

### Added

- Static analysis for Unity ShaderLab, embedded HLSL, and standalone HLSL files (`.compute`, `.hlsl`, `.cginc`, `.hlslinc`)
- 52 rules covering ShaderLab, Properties-to-HLSL consistency, HLSL, and URP-specific checks ([Rule list](docs/en/rules/README.md))
- Analyzes both branches of `#ifdef` conditional code ([Conditional compilation](docs/en/guide/conditional-compilation.md))
- Analyzes user-authored included headers (shared `.hlsl`, etc.) in the context of the including shader;
  skips Unity and external package headers
- Output formats: `text`, `json`, `sarif`, and `github`
- GitHub Action with inline PR annotations and Code Scanning uploads ([CI setup](docs/en/guide/ci-setup.md))
- `.shaderlyn.yaml` configuration file for severity overrides, disabling rules, and rule options ([Configuration](docs/en/guide/configuration.md))
- Suppression comments, baselines (`--baseline` / `--write-baseline`), and cross-run caching (`--cache`)
- Inspection and diagnostic tools: `--inspect` (HTML analysis viewer), `--env` (environment summary), and `--timings` (per-phase timing breakdown)
- VS Code extension bundling the language server, published on VS Code Marketplace (with `.vsix` attached to releases),
  providing diagnostics, hover, completion, go to definition, and shader variant selection ([VS Code extension](editors/vscode/README.md))
- NuGet packages for writing custom rules in C# (`Shaderlyn.Semantics`, `Shaderlyn.Testing`, `Shaderlyn.Cli`, `Shaderlyn.LanguageServer`) and
  copy-pasteable rule examples ([Custom rules tutorial](docs/en/custom-rules/tutorial.md))
- Single-file Native AOT binaries for 5 platforms

[Unreleased]: https://github.com/OmojiP/shaderlyn/compare/v0.3.7...HEAD
[0.3.7]: https://github.com/OmojiP/shaderlyn/compare/v0.3.6...v0.3.7
[0.3.6]: https://github.com/OmojiP/shaderlyn/compare/v0.3.5...v0.3.6
[0.3.5]: https://github.com/OmojiP/shaderlyn/compare/v0.3.4...v0.3.5
[0.3.4]: https://github.com/OmojiP/shaderlyn/compare/v0.3.3...v0.3.4
[0.3.3]: https://github.com/OmojiP/shaderlyn/compare/v0.3.2...v0.3.3
[0.3.2]: https://github.com/OmojiP/shaderlyn/compare/v0.3.1...v0.3.2
[0.3.1]: https://github.com/OmojiP/shaderlyn/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/OmojiP/shaderlyn/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/OmojiP/shaderlyn/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/OmojiP/shaderlyn/compare/v0.1.1...v0.2.0
[0.1.1]: https://github.com/OmojiP/shaderlyn/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/OmojiP/shaderlyn/releases/tag/v0.1.0
