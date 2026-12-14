# Rules

[日本語](../../rules/README.md) | English

This is the list of built-in rules. Open an ID to see what the rule reports, how to fix it, and when it does not report.
Severities can be changed or disabled in the configuration file ([Configuration: `rules`](../guide/configuration.md#rules)).

The ID prefix indicates the rule category and the environments where it is reported.

| Prefix | Target | Environments |
| --- | --- | --- |
| `CF` | Common to C-family languages (syntax, declarations, types, analysis status notices) | All environments (HLSL, GLSL, Godot, Slang, WGSL) |
| `HL` | HLSL-specific (semantics, registers, `cbuffer`, `template`, etc.) | Environments using HLSL (Unity, plain HLSL, Unreal) |
| `GL` | GLSL-specific (versions and extensions, stages, `layout`, etc.) | GLSL |
| `GD` | Godot shading language-specific (operator types, built-ins, stages, hints, etc.) | Godot |
| `SG` | Slang-specific (declaration placement, visibility, operators, mutation, literals, etc.) | Slang |
| `WG` | WGSL-specific (extension `enable`, constant expressions, entry points, type usage, etc.) | WGSL |
| `SL` | ShaderLab (`.shader` syntax, mapping between `Properties` and HLSL) | Unity |
| `UN` | Unity shader compiler, preprocessor, and file loading behavior (some also appear in `.hlsl`) | Unity |
| `URP` | Render pipelines (URP / HDRP) | Unity |
| `UE` | Unreal Engine | Unreal Engine |
| `TOOL` | The tool itself (configuration files, failed loads, etc.) | All environments |

`CF0201` inference and `HL0003` behave differently depending on the environment (see each rule's page and [Environments: What differs by environment](../guide/environments.md#what-differs-by-environment)).

## ShaderLab

Syntax:

| ID                        | Description       | Default   |
| ------------------------- | ---------- | ------ |
| [SL0001](SL0001.md) | Syntax error | Error |

Tags:

| ID                        | Description                         | Default |
| ------------------------- | ---------------------------- | ---- |
| [SL1010](SL1010.md) | Possible typo in tag name   | Warning |
| [SL1011](SL1011.md) | Invalid tag value               | Warning |
| [SL1012](SL1012.md) | Possible typo in tag value | Warning |

Render states:

| ID                        | Description                           | Default |
| ------------------------- | ------------------------------ | ---- |
| [SL1020](SL1020.md) | Depth writing is enabled for transparent rendering | Warning |
| [SL1021](SL1021.md) | Invalid render state value     | Warning |

Property declarations:

| ID                        | Description                                     | Default |
| ------------------------- | ---------------------------------------- | ---- |
| [SL1030](SL1030.md) | Property name does not start with an underscore | Info |
| [SL1031](SL1031.md) | Invalid property attribute arguments               | Warning |

Shader structure:

| ID                        | Description                     | Default |
| ------------------------- | ------------------------ | ---- |
| [SL1040](SL1040.md) | Invalid shader name structure | Warning |
| [SL1041](SL1041.md) | Duplicate Pass name            | Warning |


## Unity

File loading:

| ID                        | Description                     | Default |
| ------------------------- | ------------------------ | ---- |
| [UN0001](UN0001.md) | Unity cannot read UTF-16 files | Error |
| [UN0002](UN0002.md) | Duplicate BOM at the start of the file | Warning |

Preprocessor and includes:

| ID                        | Description                     | Default |
| ------------------------- | ------------------------ | ---- |
| [UN0101](UN0101.md) | `#pragma once` has no effect in Unity | Warning |
| [UN0102](UN0102.md) | Header `#include` resolved relative to the shader | Warning |
| [UN0103](UN0103.md) | Keyword configuration reaches `#error` | Error |

Compiler selection:

| ID                        | Description                     | Default |
| ------------------------- | ------------------------ | ---- |
| [UN0201](UN0201.md) | Compiler directive is ignored | Warning |
| [UN0202](UN0202.md) | Note about compiler directive | Info |
| [UN0203](UN0203.md) | Compiler directive makes the shader unusable on DX11 | Warning |
| [UN0204](UN0204.md) | Directive changes compiler depending on Unity version | Warning |
| [UN0205](UN0205.md) | `half` in a constant buffer of a pass with 16-bit types enabled | Warning |

Shader stages:

| ID                        | Description                     | Default |
| ------------------------- | ------------------------ | ---- |
| [UN0301](UN0301.md) | No shader stage specified | Error |

## ShaderLab and HLSL

Not analyzed:

| ID                        | Description                               | Default |
| ------------------------- | ---------------------------------- | ---- |
| [SL0005](SL0005.md) | Code block not supported for analysis (`GLSLPROGRAM`) | Info |

Mapping between properties and uniforms:

| ID                        | Description                                        | Default |
| ------------------------- | ------------------------------------------- | ---- |
| [SL1001](SL1001.md) | No matching HLSL declaration for property      | Warning |
| [SL1002](SL1002.md) | Constant buffer uniform is not in `Properties` | Info |
| [SL1003](SL1003.md) | Property type does not match HLSL type          | Warning |
| [SL1004](SL1004.md) | Property is declared in HLSL but unused        | Info |

## Common to C-family languages

Rules shared across C-family shader languages such as HLSL and GLSL. Type rules (such as implicit conversions) follow each language's own rules.
GLSL does not convert values with different component counts. As a result, `CF0413` (component truncation) is not reported in GLSL; incompatible conversions are reported as `CF0410`.
Before 0.3.1, these IDs started with `HL` (the previous ID is noted at the top of each rule's page).

Lexing, syntax, and preprocessor:

| ID                        | Description                                 | Default   |
| ------------------------- | ------------------------------------ | ------ |
| [CF0001](CF0001.md) | Syntax error                           | Error |
| [CF0002](CF0002.md) | Preprocessor error               | Error |
| [CF0003](CF0003.md) | Trailing tokens after `#ifdef` are ignored      | Warning   |
| [CF0004](CF0004.md) | Macro redefined with a different body | Warning   |
| [CF0020](CF0020.md) | Circular `#include`                   | Error |
| [CF0021](CF0021.md) | Cannot resolve `#include`               | Error |
| [TOOL0004](TOOL0004.md) | Cannot resolve any included header | Error |

Skipped checks and analysis status notices:

| ID                        | Description                               | Default |
| ------------------------- | ---------------------------------- | ---- |
| [CF0101](CF0101.md) | Some checks were skipped               | Info |
| [CF0102](CF0102.md) | Some symbol paths were not checked   | Info |
| [CF0103](CF0103.md) | Some conditions could not be tracked       | Info |
| [CF0104](CF0104.md) | A configuration reaches `#error`        | Info |

Shader symbols:

| ID                        | Description                             | Default |
| ------------------------- | -------------------------------- | ---- |
| [CF0201](CF0201.md) | Undeclared symbol is used | Warning |
| [CF0202](CF0202.md) | Declared symbol is unused         | Info |
| [CF0203](CF0203.md) | Condition is never true in any configuration     | Info |

Entry points and missing names:

| ID                        | Description                                 | Default   |
| ------------------------- | ------------------------------------ | ------ |
| [CF0301](CF0301.md) | Entry point not found       | Error |
| [CF0302](CF0302.md) | System-value semantic cannot be used in this stage | Error |
| [CF0303](CF0303.md) | Mesh shader entry point is missing required declarations | Error |
| [CF0310](CF0310.md) | Undeclared identifier               | Error |
| [CF0311](CF0311.md) | Called function is not defined in that configuration | Error |
| [CF0312](CF0312.md) | Member does not exist                   | Error |
| [CF0313](CF0313.md) | Struct member does not exist in that configuration   | Error |
| [CF0314](CF0314.md) | Duplicate symbol declaration                   | Error |
| [CF0315](CF0315.md) | Referenced variable is not declared in that configuration | Error |
| [CF0316](CF0316.md) | Parameter without a default value follows one with a default value | Error |

Calls and value types:

| ID                        | Description                               | Default   |
| ------------------------- | ---------------------------------- | ------ |
| [CF0401](CF0401.md) | Argument cannot be converted to parameter type   | Error |
| [CF0402](CF0402.md) | Wrong number of arguments               | Error |
| [CF0403](CF0403.md) | Cannot write back to `out` argument           | Error |
| [CF0404](CF0404.md) | Wrong constructor arguments     | Error |
| [CF0405](CF0405.md) | Array argument mismatch               | Error |
| [CF0406](CF0406.md) | Operator cannot be used on a struct             | Error |
| [CF0410](CF0410.md) | Type mismatch in assignment or initialization     | Error |
| [CF0411](CF0411.md) | `return` value does not match return type  | Error |
| [CF0412](CF0412.md) | Wrong number of elements in initializer       | Error |
| [CF0413](CF0413.md) | Components are truncated in some configurations | Warning   |

Control flow and values:

| ID                        | Description                                   | Default   |
| ------------------------- | -------------------------------------- | ------ |
| [CF0501](CF0501.md) | Not all control paths return a value           | Error |
| [CF0510](CF0510.md) | Array subscript is out of bounds           | Error |
| [CF0511](CF0511.md) | Integer literal does not fit in 32 bits | Warning   |

## HLSL

HLSL-specific rules (semantics, registers, `cbuffer`, `template`, compiler and HLSL versions).

| ID                        | Description                           | Default   |
| ------------------------- | ------------------------------ | ------ |
| [HL0003](HL0003.md) | Syntax or type not supported in this environment (by compiler, HLSL version, and API: `enum`, `template`, `operator`, bitfields, types like `int64_t`, `#line` in Unity) | Error |
| [HL0210](HL0210.md) | Duplicate semantic in a struct | Warning (Error for DXC entry point I/O) |
| [HL0211](HL0211.md) | Duplicate register         | Error |
| [HL0303](HL0303.md) | Function inside a `cbuffer` used as an entry point (FXC) | Warning   |
| [HL0304](HL0304.md) | Function inside a `cbuffer` used as an entry point (DXC) | Error |
| [HL0345](HL0345.md) | Cannot deduce `template` type argument from call arguments (HLSL 2021) | Error |
| [HL0347](HL0347.md) | `enum` value type mismatch (HLSL 2021) | Error |
| [HL0348](HL0348.md) | Increment/decrement on a struct does nothing (FXC) | Warning |
| [HL0349](HL0349.md) | Logical operators (`&&`, etc.) or conditional operator used on vectors in HLSL 2021 | Error |
| [HL0354](HL0354.md) | `for` loop variable used outside the loop (cannot migrate to HLSL 2021) | Info |
| [HL0355](HL0355.md) | Non-`nointerpolation` input passed to `GetAttributeAtVertex` (DXC) | Error |
| [HL0356](HL0356.md) | Feature not allowed in this stage (`discard`/`clip` outside pixel shaders, derivatives and implicit-LOD sampling in vertex shaders, etc.) | Error |

## GLSL

GLSL-specific rules (versions and extensions, stages, `layout`, etc.). Reports the same errors on the same lines as glslang 16.6.0.

| ID                  | Description                                                       | Default   |
| ------------------- | ---------------------------------------------------------- | ------ |
| [GL0001](GL0001.md) | Not available in this `#version`, extension, or SPIR-V version | Error |
| [GL0002](GL0002.md) | Not available in this stage | Error |
| [GL0003](GL0003.md) | Invalid preprocessor directive (undefined macro in ES `#if`, invalid `#extension` syntax) | Error |
| [GL0101](GL0101.md) | Qualifier not allowed here (`in`/`out` inside a function, `offset` on non-`uniform`, etc.) | Error |
| [GL0102](GL0102.md) | Unknown `layout` qualifier name | Error |
| [GL0103](GL0103.md) | Invalid `layout` value (negative number, value too large, non-power-of-two `align`, etc.) | Error |
| [GL0104](GL0104.md) | Missing required `layout` qualifier (such as `binding` on a SPIR-V block) | Error |
| [GL0201](GL0201.md) | Declaration of a type without precision in ES | Error |
| [GL0301](GL0301.md) | Operator used on incompatible types (`vec3 + vec4`, `float + bool`, etc.) | Error |
| [GL0302](GL0302.md) | No matching built-in function overload for argument types | Error |
| [GL0303](GL0303.md) | Non-constant expression passed to a built-in parameter that requires a constant | Error |
| [GL0304](GL0304.md) | Built-in function argument value out of range (such as texel offsets) | Error |
| [GL0305](GL0305.md) | Built-in function called in a disallowed place (such as `barrier()` inside an `if` in a tessellation control shader) | Error |
| [GL0306](GL0306.md) | Wrong kind of variable passed to a built-in function (non-input passed to `interpolateAt*`, non-`buffer`/non-`shared` passed to `atomicAdd`, etc.) | Error |
| [GL0307](GL0307.md) | Constant subscript out of range (negative, or >= array size, vector component count, or matrix column count) | Error |
| [GL0308](GL0308.md) | Unsized array indexed with a non-constant subscript or used with `length()` | Error |
| [GL0309](GL0309.md) | Write to a non-writable value (`const`, `uniform`, stage input, `readonly` buffer, expression result, etc.) | Error |
| [GL0310](GL0310.md) | Read from a `writeonly` buffer | Error |
| [GL0311](GL0311.md) | Condition of `if`, `while`, `for`, or `?:` is not a scalar `bool` | Error |
| [GL0312](GL0312.md) | Call to a function shadowed by a local variable or parameter | Error |
| [GL0313](GL0313.md) | Variable passed to a parameter has mismatched memory qualifiers (`coherent`, `writeonly`, etc.) or image format | Error |
| [GL0314](GL0314.md) | Invalid combination of memory semantics in atomic or barrier functions | Error |
| [GL0315](GL0315.md) | Integer literal does not fit in 32 bits, or octal literal contains `8` or `9` | Error |
| [GL0316](GL0316.md) | Subscript, `switch` condition, or `case` label is not an integer scalar | Error |
| [GL0317](GL0317.md) | Array size or global `const` variable initializer is not a constant expression | Error |
| [GL0318](GL0318.md) | `const` variable has no initializer | Error |
| [GL0319](GL0319.md) | Wrong number of arguments in array constructor | Error |
| [GL0320](GL0320.md) | Ambiguous call matching two or more user function overloads | Error |
| [GL0321](GL0321.md) | Invalid `switch` structure (nested `case`, duplicate `case` value, statement before first `case`, etc.) or misplaced `break`/`continue` | Error |
| [GL0322](GL0322.md) | `main` has parameters or a non-`void` return type | Error |
| [GL0323](GL0323.md) | Matching function declarations differ in parameter storage/precision or return type | Error |
| [GL0324](GL0324.md) | Invalid type arguments for cooperative matrix, cooperative vector, long vector, or tensor, or type arguments supplied to a non-parameterized type | Error |
| [GL0325](GL0325.md) | Disallowed operator, subscript, swizzle, or constructor on a cooperative matrix | Error |
| [GL0401](GL0401.md) | Declaration of a reserved name (starting with `gl_`, or containing `__` before ES 3.00) | Error |
| [GL0402](GL0402.md) | Array size omitted where required (parameters, struct members, variables in ES, etc.) | Error |
| [GL0403](GL0403.md) | Type not allowed in this declaration (non-`uniform` sampler, `void` variable, etc.) | Error |
| [GL0404](GL0404.md) | Tessellation input array size is not `gl_MaxPatchVertices` | Error |
| [GL0405](GL0405.md) | Built-in function redeclared in ES (same signature, or same name for function/variable in ES 3.00+) | Error |
| [GL0406](GL0406.md) | Invalid redeclaration of built-in variable or block (mismatched `gl_FragDepth` depth qualifier, extra member in `gl_PerVertex`, etc.) | Error |

## Godot

Godot shading language-specific rules. Reports the same errors on the same lines as Godot 4.7.2.

| ID                  | Description                                                       | Default   |
| ------------------- | ---------------------------------------------------------- | ------ |
| [GD0001](GD0001.md) | Not available in this renderer (high-end built-ins like `textureGather` or `dFdxFine` in Compatibility, `hint_normal_roughness_texture` in Mobile and Compatibility) | Error |
| [GD0002](GD0002.md) | Not available in this stage (`dFdx`, `texture_sdf`, or `discard` in `vertex` or functions called from `vertex`, `dFdx` or `discard` in `particles`, writing to a `varying` in `light`, etc.) | Error |
| [GD0101](GD0101.md) | Qualifier not allowed here (`instance uniform` on sampler/matrix/array, `global uniform` on array, `varying` in `particles`/`sky`/`fog`, etc.) | Error |
| [GD0102](GD0102.md) | Invalid `render_mode` or `stencil_mode` (unknown for this shader type, duplicated, conflicting like `blend_mix` and `blend_add`, etc.) | Error |
| [GD0103](GD0103.md) | Invalid `uniform` hint or default value (`source_color` on `float`, duplicate hint, `instance_index` out of range, mismatched default value type, etc.) | Error |
| [GD0104](GD0104.md) | Too many `varying` declarations (exceeds 32 including built-in varyings; in Forward+ and Mobile, `spatial` uses 15 and `canvas_item` uses 9) | Error |
| [GD0301](GD0301.md) | Operator used on incompatible types (`float + int`, `-mat4`, `<` on vectors, etc.) | Error |
| [GD0302](GD0302.md) | No matching built-in function or constructor overload for argument types (`sin(vec2, float)`, `vec2(int, float)`, etc.) | Error |
| [GD0306](GD0306.md) | Invalid argument passed to `out`/`inout` parameter (`uniform`, `const` variable, expression, vector subscript, read-only built-in, etc.) | Error |
| [GD0307](GD0307.md) | Invalid subscript (out-of-range literal, non-`int`/`uint` subscript, subscripting a `float` or struct) | Error |
| [GD0308](GD0308.md) | Invalid array size (0, negative, float, or variable size; omitted size on `uniform` or parameter) | Error |
| [GD0309](GD0309.md) | Write to a non-writable value (`uniform`, `const`, `TIME`, `VERTEX` in `fragment`, function call result, `v.xx`, etc.) | Error |
| [GD0311](GD0311.md) | Condition of `if`, `while`, `do`, `for`, or `?:` is not `bool` | Error |
| [GD0312](GD0312.md) | Function used as a value (`float a = f;`, etc.) | Error |
| [GD0317](GD0317.md) | Non-constant initializer for `const` (`uniform`, non-`const` variable, user function call) | Error |
| [GD0319](GD0319.md) | Array size mismatch (initializer element count, assignment or argument passing between differently sized arrays) | Error |
| [GD0321](GD0321.md) | Invalid `switch`, `break`, or `continue` usage (non-`int` `switch` expression, mismatched `case` value type, duplicate `default`, `continue` inside `switch`, etc.) | Error |
| [GD0322](GD0322.md) | Invalid stage function signature (has parameters or non-`void` return type) | Error |
| [GD0332](GD0332.md) | Function calls itself (recursion) | Error |
| [GD0333](GD0333.md) | Constant integer vector divided by a zero component | Error |
| [GD0334](GD0334.md) | Textures with mismatched settings passed to a sampler parameter (`uniform` with different filter/repeat/hint, mixing `uniform` and built-in, `RADIANCE`) | Error |
| [GD0403](GD0403.md) | Type not allowed in this declaration (struct or `void` `uniform`, sampler `varying`, sampler struct member, etc.) | Error |
| [GD0405](GD0405.md) | Redeclaration of a built-in name (local `TIME`, `const PI`, `uniform ALBEDO`, function `sin`, etc.) | Error |

## Slang

Slang-specific rules. Reports the same errors on the same lines as slangc 2026.19.

| ID                  | Description                                                       | Default   |
| ------------------- | ---------------------------------------------------------- | ------ |
| [SG0004](SG0004.md) | Invalid escape sequence in character/string literal, multi-character character literal, or integer literal not fitting in 64 bits | Error |
| [SG0005](SG0005.md) | File contains invalid UTF-8 bytes | Error |
| [SG0101](SG0101.md) | Declaration not allowed here (struct definition in type position, `namespace`/`extension` in struct, `enum`/`struct` in interface, nested function, unnamed `enum class`, parameterless `__init` in `extension`, operator inside type, default value on interface requirement, etc.) | Error |
| [SG0102](SG0102.md) | Modifier not allowed here (global `const`/`constexpr` without `static`, `uniform` with initializer, local `groupshared`, `__ref` field, duplicate attribute or visibility, `groupshared` with initializer, `coherent` pointer, `volatile` `typedef`, `static` specialization constant, `[UnscopedEnum]` on `enum class`, misplaced `[[vk::offset]]` or `dyn`, etc.) | Error |
| [SG0103](SG0103.md) | Invalid `register(...)` syntax or register type (`t`, `u`, `s`, `b`) does not match resource type | Error |
| [SG0301](SG0301.md) | Built-in operator used on mismatched shapes (vector lengths, matrix dimensions) or structs, bitwise operator on float, `->` on non-pointer, subscript on scalar, or `is`/`as` on unrelated concrete types | Error |
| [SG0304](SG0304.md) | Invalid value in `[numthreads]`, `[WaveSize]`, `[COM]`, or `[RemovedSince]` | Error |
| [SG0308](SG0308.md) | Unsized type (unsized array or struct containing one) used where not allowed | Error |
| [SG0309](SG0309.md) | Field written inside a non-`[mutating]` method, or element written in a read-only resource | Error |
| [SG0311](SG0311.md) | Non-scalar condition in `if`, `while`, etc. | Error |
| [SG0316](SG0316.md) | `uniform`, constant buffer member, or function call used in a `static const` initializer | Error |
| [SG0317](SG0317.md) | `static const` initializer depends on itself directly or through another `static const` | Error |
| [SG0318](SG0318.md) | `static const` has no initializer | Error |
| [SG0321](SG0321.md) | `case`/`default` not directly inside a `switch` body, `break`/`continue` outside a loop, duplicate `default` or `case` value, or non-integer `switch` value | Error |
| [SG0338](SG0338.md) | Return value of a `[NoDiscard]` function is discarded | Error |
| [SG0341](SG0341.md) | Use of a declaration removed with `[RemovedSince]` | Error |
| [SG0342](SG0342.md) | Field of a type conforming to an interface cycles back to the same interface | Error |
| [SG0343](SG0343.md) | Unparenthesized assignment used as condition of `if`, `while`, `for`, or `do` | Error |
| [SG0344](SG0344.md) | `this` or non-`static` member used in a `static` method, or non-`static` field accessed through a type name | Error |
| [SG0345](SG0345.md) | Uncaught `throw`/`try` in a function without `throws` or inside `defer`, or thrown type does not match `throws` | Error |
| [SG0346](SG0346.md) | `class` value constructed without `new` | Error |
| [SG0347](SG0347.md) | Inheriting from two structs, missing `override`, or `override` on a method with no matching base method | Error |
| [SG0348](SG0348.md) | `__subscript` missing a return type, or invalid parameter in a property accessor | Error |
| [SG0349](SG0349.md) | Type argument does not conform to the generic constraint interface | Error |
| [SG0350](SG0350.md) | Loop with indeterminate trip count inside a differentiable function or marked `[ForceUnroll]` | Error |
| [SG0351](SG0351.md) | Initializer list does not match `__init` parameter count, inheritance, or resource-typed fields | Error |
| [SG0352](SG0352.md) | Non-constant `offset` argument passed to texture `Sample` or similar | Error |
| [SG0353](SG0353.md) | `import` of a module containing syntax errors | Error |
| [SG0354](SG0354.md) | `__first`/`__last` used on a potentially empty variadic pack, or passed to a function requiring `nonempty` | Error |
| [SG0355](SG0355.md) | Mismatched return types in a lambda expression, or capture of a non-copyable variable | Error |
| [SG0356](SG0356.md) | `__getAddress` used on a read-only resource element, or on a local variable/parameter on GPU targets | Error |
| [SG0357](SG0357.md) | Array size expression divides by zero or evaluates to a negative number | Error |
| [SG0358](SG0358.md) | Invalid generic parameter syntax (value parameter type, invalid constraint type, forward-referencing constraint, `extension` type parameter, generic type missing type arguments) | Error |
| [SG0359](SG0359.md) | Missing interface requirement method, or `[mutating]`/`static` does not match requirement | Error |
| [SG0360](SG0360.md) | Invalid parameter form/placement on a differentiable function, or invalid use of `no_diff` or backward differentiation | Error |
| [SG0361](SG0361.md) | Invalid derivative type field mapping (`[DerivativeMember]`) | Error |
| [SG0362](SG0362.md) | Importing an experimental module without enabling experimental features | Error |
| [SG0363](SG0363.md) | Generic function type argument cannot be deduced from arguments or default values | Error |
| [SG0364](SG0364.md) | Argument to `GetAttributeAtVertex` is not a direct entry point input, or is a scalar input without `nointerpolation` | Error |
| [SG0365](SG0365.md) | Entry point reaches a feature disallowed in its stage (`discard`/`clip` outside fragment shaders, derivatives in vertex shaders, function marked `[require(...)]` for another stage) | Error |
| [SG0366](SG0366.md) | Invalid `#language` directive, or conflicts with `#version` or another `#language` version | Error |
| [SG0401](SG0401.md) | Access to a `private` struct member from outside the struct, or to a non-`public` declaration from another module | Error |
| [SG0402](SG0402.md) | `private` outside a type/function, `public` member on a non-`public` struct, or `public` declaration exposing a non-`public` type | Error |
| [SG0403](SG0403.md) | Array of `ParameterBlock`, unsized array, or struct containing one | Error |
| [SG0404](SG0404.md) | `StructuredBuffer` or `Optional` wrapping a resource type or a struct containing resources | Error |
| [SG0405](SG0405.md) | Matrix, struct, `bool`, or resource type used as texture or typed buffer element | Error |
| [SG0406](SG0406.md) | Reference type (`Ref<T>`, etc.) used as a struct field | Error |
| [SG0407](SG0407.md) | `void` variable, non-integer or oversized bitfield, non-integer underlying enum type, or non-scalar specialization constant | Error |

## WGSL

WGSL-specific rules. Reports errors that naga 30 (wgpu's WGSL compiler) rejects.

| ID                  | Description                                                       | Default   |
| ------------------- | ---------------------------------------------------------- | ------ |
| [WG0001](WG0001.md) | Use of a feature whose extension is not enabled (`f16`, `binding_array`, ray query, mesh shaders, `@blend_src`, `@builtin(clip_distances)`, etc.) | Error |
| [WG0002](WG0002.md) | Not available in this stage (`discard`, derivatives, or `textureSample` in vertex/compute; `workgroupBarrier` in vertex/fragment, etc.) | Error |
| [WG0003](WG0003.md) | Unknown extension name in `enable` or `requires` | Error |
| [WG0101](WG0101.md) | Attribute not allowed here (`@must_use` on variable, member, or void function; duplicate attribute; attribute disallowed on struct member) | Error |
| [WG0103](WG0103.md) | Invalid memory layout attribute (non-power-of-two or too-small `@align`, too-small `@size`, uniform array stride) | Error |
| [WG0301](WG0301.md) | `&&` or `||` used on non-scalar `bool` (`vec2<bool>`, etc.) | Error |
| [WG0302](WG0302.md) | Built-in function or constructor argument type mismatch (`vec4` in `cross`, mismatched shapes in `dot`, `vec2f(u32)`, `i32(vec2f)`, mismatched types in `select`, etc.) | Error |
| [WG0303](WG0303.md) | Invocation ID in `subgroupBroadcast` or `quadBroadcast` is not a constant expression | Error |
| [WG0307](WG0307.md) | Constant subscript out of bounds or negative, or non-integer subscript | Error |
| [WG0308](WG0308.md) | `N` in `array<T, N>` is <= 0 or not an integer | Error |
| [WG0309](WG0309.md) | Write to a non-writable value (`let`, `const`, parameter, `var<uniform>`, read-only `var<storage>`, multi-component swizzle, expression result) | Error |
| [WG0311](WG0311.md) | Condition of `if`, `while`, `for`, `break if`, `const_assert`, or `select` is not `bool` | Error |
| [WG0315](WG0315.md) | Numeric literal does not fit its type (`0x80000000i`), or untyped integer converted to a type that cannot hold it (`-1` to `u32`) | Error |
| [WG0317](WG0317.md) | `let`, `var`, parameter, or `override` value used in a `const` initializer or `const_assert` condition | Error |
| [WG0322](WG0322.md) | Invalid entry point I/O (missing `@location`/`@builtin`, missing `@builtin(position)` on vertex shader, invalid `@blend_src` or `clip_distances` usage) | Error |
| [WG0324](WG0324.md) | Invalid type arguments (`vec2<vec2f>`, `mat3x3<i32>`, `texture_2d<bool>`, unknown format/address space/access mode, `mat2x2()`) | Error |
| [WG0330](WG0330.md) | Taking the address of a vector component (`&v.x`, `&v[0]`) | Error |
| [WG0332](WG0332.md) | Function calls itself (directly or through other functions) | Error |
| [WG0336](WG0336.md) | Shift amount >= bit width of type, or overflow in `const` initializer arithmetic | Error |
| [WG0337](WG0337.md) | `const_assert` condition evaluates to `false` | Error |
| [WG0338](WG0338.md) | Return value of a `@must_use` function is unused | Error |
| [WG0339](WG0339.md) | Array or struct is too large (exceeds 2147483647 bytes) | Error |
| [WG0403](WG0403.md) | Type not allowed here (texture struct member, atomic in local `var`, `storage` pointer parameter, numeric `var` without address space, constructing an unsized array, etc.) | Error |

## Render pipeline-specific

| ID                          | Description                                        | Default |
| --------------------------- | ------------------------------------------- | ---- |
| [URP0001](URP0001.md) | Uniform is outside the material constant buffer  | Warning |
| [URP0002](URP0002.md) | Constant buffer contains a texture or sampler | Info (Error when compiling for Metal with DXC in Unity 2022.3) |
| [URP0003](URP0003.md) | Use of an API not recommended for this pipeline   | Warning |

## Unreal Engine-specific

| ID                    | Description                                                             | Default |
| --------------------- | ---------------------------------------------------------------- | ---- |
| [UE0001](UE0001.md) | Engine-generated files are missing, so declaration checks were skipped         | Info |
| [UE0002](UE0002.md) | Generated files included by material shaders are missing, so declaration checks were skipped | Info |
| [UE0003](UE0003.md) | Shader is not compiled on this platform, so analysis was skipped | Info |

## What is not reported

Issues inside headers belonging to Unity or external packages are not reported. That covers `Library` (where Package Manager extracts `PackageCache`) and headers bundled with the Unity Editor, because users cannot edit them.
Headers written and included by users (such as shared `.hlsl` files) are checked in the context of the including shader and reported at their location in the header.

Items listed in the HLSL compiler's [Errors and Warnings](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/hlsl-errors-and-warnings) that Shaderlyn does not report:

- Things that can only be determined by compiling:
  - Register allocation
  - Instruction count
  - Loop unrolling
  - Temporary register count
- Syntax that is unsupported by all compilers and HLSL versions compiling the code:
  Reported as an error by [HL0003](HL0003.md), and the body is skipped during analysis.
  Because the body is not analyzed, checks based on "declaration not found" are also skipped in that block ([CF0101](CF0101.md)).
  - In Unity: templates, operator overloading, bitfields, and `#line`.
    `enum` is analyzed in passes compiled with DXC (if it also reaches FXC, `HL0003` is reported with the API name).
- Things that are not interpreted and not reported:
  - Double-bracket attributes such as `[[vk::binding(0, 0)]]`.
    These specify register or descriptor assignment, which falls under "things that can only be determined by compiling" above.
    Skipping them does not cause any checks to be skipped, so they are not reported.
