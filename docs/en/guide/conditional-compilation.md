# Conditional Compilation Analysis

[日本語](../../guide/conditional-compilation.md) | English

Shaderlyn analyzes `#ifdef` and `#if` branches stage by stage from raw source to diagnostics. For an overview, start with [How branches are analyzed](#how-branches-are-analyzed) and [Analysis pipeline](#analysis-pipeline); for implementation details, see the [Appendix](#appendix-implementation-details).

For branches controlled by symbols declared with `#pragma`, Shaderlyn checks both sides. All variants are kept in a single syntax tree and analyzed in one pass. Only when a single statement splits into too many variants does Shaderlyn switch variants and analyze the remaining ones separately.

`CF0102` is reported when some variants were left unexplored (for example, due to the variant limit), and `CF0103` is reported when nodes cannot be matched across variants. See [5.3](#53-limit-and-cf0102) and [6.3](#63-when-matching-fails-cf0103) for details.

The [Appendix](#appendix-implementation-details) at the end describes the same pipeline from the implementation side. All examples below were verified against Shaderlyn's analysis output.

## Contents

- [Why analyze both branches?](#why-analyze-both-branches)
- [How branches are analyzed](#how-branches-are-analyzed)
- [Analysis pipeline](#analysis-pipeline)
- [1. Lexical analysis](#1-lexical-analysis)
- [2. Parsing symbol declarations](#2-parsing-symbol-declarations)
- [3. Preprocessing](#3-preprocessing)
- [4. Parsing](#4-parsing)
- [5. Per-variant expansion (Approach B)](#5-per-variant-expansion-approach-b)
- [6. Condition index](#6-condition-index)
- [7. Names and types](#7-names-and-types)
- [8. Rules and editor](#8-rules-and-editor)
- [Examples by analysis approach](#examples-by-analysis-approach)
- [Known limitations](#known-limitations)
- [Appendix: Implementation details](#appendix-implementation-details)

---

## Why analyze both branches?

Unity compiles a shader separately for each combination of shader keywords.
Code inside an `#ifdef` that is inactive in one combination becomes active in another.
If an analyzer only checks the single default variant, it misses errors in code that is only active in other variants.

Shaderlyn checks both sides of branches controlled by symbols declared with `#pragma`.

## How branches are analyzed

Conditional code is analyzed using Approach A. Approach B fills in only when a single statement or declaration splits into more variants than the limit allows ([3.6](#36-shapes-that-cannot-fit-in-a-single-tree)).

| Approach | What it does | Stages |
| --- | --- | --- |
| Approach A (emit both branches side by side) | Emits tokens from every branch sequentially and parses them into a single syntax tree in one pass. When a branch splits the middle of a statement, that statement is duplicated per variant and emitted side by side. Each node is tagged with the condition under which it exists | [3](#3-preprocessing), [4](#4-parsing), [6](#6-condition-index) |
| Approach B (analyze per variant) | Separately preprocesses and parses a variant with the symbol enabled, then matches the resulting tree against the default variant's tree | [5](#5-per-variant-expansion-approach-b), [6](#6-condition-index) |

Each configuration expanded separately by Approach B is called a *variant* on this page.
Each variant increases analysis time, and once the limit (default `8`) is reached, remaining variants are not analyzed and are reported as [CF0102](../rules/CF0102.md).
Which approach applies is decided during preprocessing.

## Analysis pipeline

Each code block (such as an `HLSLPROGRAM` or a `.compute` kernel) is processed in the following order:

| Stage | Input -> Output | How conditions are handled |
| --- | --- | --- |
| [1. Lexical analysis](#1-lexical-analysis) | Source text -> Token stream | Directives are not yet interpreted as conditions |
| [2. Parsing symbol declarations](#2-parsing-symbol-declarations) | `#pragma` tokens -> Declared symbols and constraints between them | Determines which names are symbols |
| [3. Preprocessing](#3-preprocessing) | Token stream -> Directive-free token stream + table of condition ranges | Emits branches from every variant side by side (Approach A). Conditions are stored in the range table |
| [4. Parsing](#4-parsing) | Token stream -> Single syntax tree | The parser is unaware of conditions |
| [5. Per-variant expansion](#5-per-variant-expansion-approach-b) | Symbols that did not fit in a single tree -> Repeats stages 3-4 for each variant | Decides which variants to create and whether the limit is reached. Normally none are created |
| [6. Condition index](#6-condition-index) | Range table and variants -> Per-node presence conditions | Maps ranges to syntax nodes and matches variant trees against the default tree |
| [7. Names and types](#7-names-and-types) | Tree and conditions -> Per-variant types | Assumes specific variants to determine types |
| [8. Rules and editor](#8-rules-and-editor) | Results above -> Diagnostics, hover, `--inspect` | Reports diagnostics with their conditions; skips reporting when a condition is unknown |

If an included header declares symbols, those symbols are added and stages 2-3 are re-run ([`#pragma` in included headers](#pragma-in-included-headers)).

By the time parsing runs, neither macros nor `#if` directives remain in the token stream. Conditions are kept on the side as a table mapping token ranges to conditions, and attached to syntax nodes once the tree is built.
For example, each stage processes the following shader as shown below:

```hlsl
#pragma multi_compile _ _A

#ifdef _A
#define CTYPE float3
#else
#define CTYPE float4
#endif

float Shade()
{
    CTYPE d = 1;
#ifdef _A
    d.x = 2;
#endif
    return d.x;
}
```

| Stage | Output |
| --- | --- |
| 1 | Token stream `#` `pragma` `multi_compile` ... `#` `ifdef` `_A` ... Directives appear as ordinary tokens |
| 2 | Symbol `_A` |
| 3 | Token stream `float Shade ( ) { float3 d = 1 ; float4 d = 1 ; d . x = 2 ; return d . x ; }`<br>Range table: tokens 5-9 are `_A` (duplicated copy), tokens 10-14 are `!_A` (duplicated copy), tokens 15-20 are `_A`<br>Macro table contains only the default variant's `CTYPE` (`float4`) |
| 4 | A tree with 4 statements inside the function body. Having both `float3 d` and `float4 d` side by side does not bother the parser |
| 5 | No variants created (all variants fit in the single tree) |
| 6 | `float3 d = 1;` has `_A`, `float4 d = 1;` has `!_A`, `d.x = 2;` has `_A`, `return d.x;` is unconditional |
| 7 | `d` in `return d.x;` has type `float3` when `_A`, and `float4` when `!_A` |
| 8 | Rules check per variant. Hover lists types per variant, and `--inspect` annotates each duplicated copy with `#if _A` / `#if !_A` |

## 1. Lexical analysis

Source text is split into a stream of tokens. `#ifdef _A` becomes three tokens (`#`, `ifdef`, `_A`) and is not yet interpreted as a condition.

In `.shader` files, ShaderLab portions are masked out before extracting code blocks and lexing them (see [Architecture](../internals/architecture.md)).

## 2. Parsing symbol declarations

Any `#pragma` whose name starts with `shader_feature`, `multi_compile`, or `dynamic_branch` is treated as declaring symbols (shader keywords in Unity terminology).
This includes `shader_feature_local`, `multi_compile_local_fragment`, and `multi_compile_instancing`.

```hlsl
#pragma multi_compile _ _A _B        // Declares _A and _B
#pragma shader_feature_local _DETAIL // Declares _DETAIL
```

- Every identifier on that line is treated as a declared symbol. Names consisting solely of underscores (`_`, `__`, ...) represent the "no symbol" variant and are excluded
- Symbols on the same line are mutually exclusive. On a `multi_compile` line without `_`, exactly one symbol is always enabled. These constraints are used when generating variants (stage 5) and when rules intersect conditions (stage 8)
- Symbols declared with `#pragma dynamic_branch` are used in runtime branches such as `if (_A)`. Even if they do not appear in preprocessor conditions, appearing in code counts as being used

If a declared symbol is never used anywhere, [CF0202](../rules/CF0202.md) is reported. If an undeclared name is tested in a condition, [CF0201](../rules/CF0201.md) is reported.
Branches guarded by undeclared names can never become active, so no variants are created for them.

### `#pragma` in included headers

Sometimes shared functions are placed in a file like `Common.hlsl` along with their `#pragma multi_compile` directives.
In that case, the shader file itself contains no symbol declarations.

```hlsl
// Common.hlsl
#pragma multi_compile _ _HEADER_QUALITY

#ifdef _HEADER_QUALITY
float3 Shade(float3 n) { return n * 2; }
#endif
```

Because a header's `#pragma` directives cannot be known until the header is included, Shaderlyn preprocesses once, collects declarations from the result, and preprocesses again if any included header declared symbols.
Symbols declared in headers are treated identically to `#pragma` directives written in the shader itself:

- `#ifdef _HEADER_QUALITY` emits both branches into a single tree (Approach A).
  Calling `Shade` reports [CF0311](../rules/CF0311.md) (not defined when `!_HEADER_QUALITY`)
- If a header contains `#pragma multi_compile MODE_A MODE_B` without `_`, `MODE_A` is defined in the default variant as well. Without picking this up, analysis would run on a nonexistent variant where neither symbol is defined

## 3. Preprocessing

Preprocessing resolves `#include` directives, expands macros, evaluates `#if` directives, and produces the token stream passed to the parser.
Tokens for every variant of the declared symbols are placed into a single token stream.
If an included header declared symbols ([`#pragma` in included headers](#pragma-in-included-headers)), preprocessing re-runs with those symbols included.

Processing runs in two stages:

1. **Process directives and macros conditionally.** Shaderlyn reads the file once from top to bottom and accurately determines what is emitted in every variant.
   Macro definitions are recorded conditionally as well, and each use expands using the definitions active in that variant (3.1 to 3.3, 3.5).
2. **Duplicate mid-statement splits per variant.** The output of step 1 may split in the middle of a statement or declaration.
   Shaderlyn duplicates just that statement once per variant so the parser can build a single syntax tree (3.4).

This stage produces three outputs:

| Output | Contents |
| --- | --- |
| Token stream | Directives removed, with branches from every variant included |
| Condition range table | Maps token index ranges to conditions. Matched to syntax nodes in stage 6 |
| Macro table | Only the last active definition in the default variant (used for completion and hover). The default variant has all declared symbols disabled, except the first symbol on any line without `_` |

### 3.1 Parsing condition expressions

Condition expressions are analyzed to determine which variants make the condition true:

| Syntax | Treatment |
| --- | --- |
| `#ifdef X` / `#ifndef X`, `#if defined(X)` / `#if defined X` | Finds the variants where `X` is defined from the recorded macro definitions. `X` may be a declared symbol or a macro defined inside `#ifdef` |
| `#if X`, `#if X == 1`, `#if X > 0`, `#if defined(_A) + defined(_B) == 1` | Evaluates the expression per variant. A declared symbol evaluates to `1` when enabled and `0` when disabled |
| `!`, `&&`, `\|\|`, parentheses | Combines conditions |
| `#if X == 2`, `#if defined(_X) && defined(_Y)` (same line) | Cannot be true in any variant. Reports [CF0203](../rules/CF0203.md) and skips analyzing the body |
| `#if UNITY_VERSION >= 600000` | Not a declared symbol; evaluated with a single value |

`#ifdef _A`, `#if _A`, and `#if _A == 1` produce the same condition because Unity defines enabled symbols as macros with value `1`.

```hlsl
#ifdef _A
#define QUALITY 2
#else
#define QUALITY 0
#endif

#if QUALITY > 1      // True when _A
```

Conditions that can never be true in any variant are reported as [CF0203](../rules/CF0203.md) (Info).
For any condition built solely from declared symbols and constants, Shaderlyn tests all valid combinations of symbol states; if every combination evaluates to false, the condition is reported as never true.
Impossible combinations (such as enabling two symbols from the same `#pragma` line, or disabling every symbol on a `multi_compile` line without `_`) are not tested.
Conditions referencing environment macros like `SHADER_API_*` are not flagged, because they may be true on another platform.

Environment macros such as `SHADER_API_*` and `UNITY_VERSION` are evaluated using a single assumed set of values (customizable with `--define`).

Unity's `SHADER_STAGE_VERTEX` and `SHADER_STAGE_FRAGMENT` are checked across both branches just like declared symbols, because Unity compiles each code block per stage and defines only that stage's macro:

- Stages are determined from `#pragma vertex` / `fragment` / `geometry` / `hull` / `domain` / `raytracing` (`#pragma surface` enables vertex and fragment; `#pragma raytracing` defines `SHADER_STAGE_RAY_TRACING`). Exactly one stage is always active.
- In a code block with only one stage, that stage's macro is always defined.
- Symbols from stage-scoped declarations such as `multi_compile_fragment` or `shader_feature_local_raytracing` are disabled in other stages.
- Entry point checks ([HL0356](../rules/HL0356.md), [CF0302](../rules/CF0302.md)) inspect only code present in that stage's variants.
- Compute shader kernels continue to define `SHADER_STAGE_COMPUTE`.

Unity's color space, XR, and graphics API macros are also checked across both branches, because they depend on project settings and the same shader may be used in projects with different settings:

- `UNITY_COLORSPACE_GAMMA` is defined when the color space is Gamma. In code with entry points (including compute shaders and ray tracing), Shaderlyn analyzes both defined and undefined variants.
- `STEREO_INSTANCING_ON` (Single Pass Instanced) and `STEREO_MULTIVIEW_ON` (Multiview) are XR keywords. In vertex and fragment code, Shaderlyn analyzes variants with either one enabled and with both disabled; both are never enabled together.
- Instancing is enabled only for DX11, DX12, Vulkan, and Metal on Windows, macOS, and Android; Multiview is enabled only for OpenGL-family APIs and Vulkan on Windows and Android. If no matching target is active, neither is defined.
- `SHADER_API_*` is analyzed per API in code with entry points whenever the project configures two or more graphics APIs (`graphics-apis` in [Configuration](configuration.md#unity)). Exactly one API is always active. Both DX11 and DX12 define `SHADER_API_D3D11`. When only one API is configured, that API's macro is defined directly.
- `SHADER_API_DX12` is defined for DX12 variants on Unity 6.6. When both DX11 and DX12 are active (or when the Unity version is unknown), both defined and undefined variants are analyzed to distinguish DX11 from DX12.
- When two or more analyzed platforms (`platforms` in [Configuration](configuration.md#unity)) share the same API (such as Vulkan on Windows and Android), `UNITY_PLATFORM_*` is also analyzed per platform.
  Other platform, API, and settings macros (such as `SHADER_API_MOBILE` and lightmap encoding) are defined for each matching platform and API variant ([Platform and settings macros](environments/unity.md#platform-and-settings-macros)).
  Macros that vary across tiers (such as mobile `UNITY_PBS_USE_BRDF2` and `UNITY_PBS_USE_BRDF3`) are analyzed across both defined and undefined variants.
- APIs excluded by `#pragma only_renderers` or `exclude_renderers` are not analyzed, including directives inside included files (via `#include` in 2022.3, and `#include_with_pragmas` in 2023.2 and later). Code in each API variant is checked with that API's compiler ([Shader compilers](environments/unity.md#shader-compilers)).
- `UNITY_COMPILER_DXC` is defined in variants compiled with DXC ([Shader compilers](environments/unity.md#shader-compilers)).
  When the same variant is compiled with both DXC and FXC (for example, when the Unity version is unknown and compiler selection varies by version), both defined and undefined variants are analyzed.
  `UNITY_COMPILER_HLSL` is not defined (Unity does not define it in `HLSLPROGRAM`; in `CGPROGRAM`, `HLSLSupport.cginc` defines it).
- `SHADER_AVAILABLE_COMPUTE`, `SHADER_AVAILABLE_RANDOMWRITE`, and `SHADER_AVAILABLE_MSAATEX` are defined when `SHADER_TARGET >= 45` and on Vulkan and Metal. Starting in Unity 6.6, they are also defined on DX11 and DX12 regardless of `SHADER_TARGET` (verified on Unity 2022.3, 6.3, and 6.6).
- If the same name is explicitly declared with `multi_compile` or similar, that declaration takes precedence.

### 3.2 Emitting both branches side by side (Approach A)

If an `#ifdef` region is closed at statement or declaration boundaries, every branch is emitted sequentially and tagged with its condition:

```hlsl
#ifdef _A
    return Helper();     // <- Rules check this code directly
#else
    return 0;
#endif
```

Compound conditions work the same way. Because the condition is kept as `_A && _B`, there is no need to enumerate combinations:

```hlsl
#if defined(_A) && defined(_B)
    return Helper();     // <- Code inside is checked
#endif
```

Branches that cannot be active in any variant are omitted (for example, nesting two mutually exclusive symbols from the same `#pragma` line).

Regions handled by Approach A do not create variants. Even with `--max-symbol-variants 0`, their behavior does not change and `CF0102` is not reported.

### 3.3 Macros whose definitions depend on conditions

Macro definitions are recorded per condition, and `#undef` removes a definition only in the variants where `#undef` is active.
When only a single definition is active at a macro's call site, Shaderlyn expands it directly with that definition:

```hlsl
#ifdef _A
#define SCALE 2
#else
#define SCALE 1
#endif

#ifdef _A
    v *= SCALE;      // Inside _A, so expands directly to 2
#endif
```

When the active definition varies by variant, Shaderlyn expands the macro once per definition and emits the statement using it once per variant:

```hlsl
#ifdef _A
#define CTYPE float3
#else
#define CTYPE float4
#endif

CTYPE color = Load(uv);
```

This expands to two statements, each tagged with its condition:

```hlsl
float3 color = Load(uv);   // _A
float4 color = Load(uv);   // !_A
```

Duplication is necessary because conditions can only attach to syntax node presence.
Conditions attached in stage 6 express "which variants this node exists in"; a single declaration node cannot have different types in different variants.
Macros are also expanded and removed during preprocessing, so expanding only one definition here would keep the other definition out of the syntax tree.

There are no restrictions on how the macro is defined or used. The following shapes are all handled the same way:

- Function-like macros, including uses inside macro arguments or indirectly through another macro's body
- Switching across `#elif`, nested `#if`, separate `#ifdef` blocks, or redefining after `#undef`
- Branches that contain function declarations, variable declarations, or `#include` alongside `#define`
- Macros defined in included headers (including Unity and external package headers)
- Statements using multiple condition-dependent macros at once, emitting one copy per valid combination

Macros whose definitions only vary in integer value are not duplicated. They stay as a single literal, and value-based checks (such as [CF0405](../rules/CF0405.md)) evaluate each variant's value.
Uses in positions where the value changes a type (such as type arguments or array lengths) are duplicated. This optimization applies only to HLSL.

Although the duplicated statements occupy the same source line, Shaderlyn tracks which variant each copy belongs to.
Editor hover displays the type and macro expansion per variant (hovering `CTYPE` shows `float3` when `_A` and `float4` when `!_A`), and the HLSL tab in `--inspect` labels each copy with `#if _A` / `#if !_A`.

### 3.4 Mid-statement `#if` directives

When an `#if` splits the middle of a statement, that statement or declaration is also duplicated per variant and emitted side by side:

```hlsl
float m
#ifdef _A
    = 1
#else
    = 2
#endif
    ;
```

This becomes two statements, each tagged with its condition:

```hlsl
float m = 1;   // _A
float m = 2;   // !_A
```

Duplication covers the smallest range that ends on a statement or declaration boundary in every variant.
Splitting only an `if` header duplicates the entire `if` statement; splitting parameters or a return type duplicates the entire function:

```hlsl
#ifdef _A
    if (x > 1)
#else
    if (x > 0)
#endif
    {
        v = 2;       // Included in both copies
    }
```

Errors in shared code that appears in every copy (such as the body above) are reported once without a condition.

When every branch supplies comma-separated initializer elements (`float4 c = { 1, 2, 3` / `#ifdef _A` / `, 4` / `#endif` / `};`), the statement is not duplicated; elements are emitted side by side and counted per variant.
In this example, the variant without `_A` has only 3 elements, so [CF0412](../rules/CF0412.md) is reported for `!_A`.

Variants that reach `#error` do not compile. If a statement is left incomplete only in such a variant, no copy is produced for it.

### 3.5 Switching `#include` directives

Regions that switch `#include` directives include both headers under their respective conditions and emit them side by side.
Macros defined inside those headers are recorded conditionally and handled by 3.3 whenever used in code:

```hlsl
#ifdef _A
#include "a.hlsl"       // #define VALUE_TYPE float3
#else
#include "b.hlsl"       // #define VALUE_TYPE float4
#endif

VALUE_TYPE v = Shade(); // Emits float3 v (_A) and float4 v (!_A)
```

If a header with an include guard or `#pragma once` is included inside `#ifdef _A` and then included again later, the second include is active only in `!_A`. Shaderlyn re-expands the header for the remaining variants and attaches condition `!_A`.
It does not reuse the first expansion's output, because active macros at the second include site may differ.

### 3.6 Shapes that cannot fit in a single tree

The only case where all variants cannot stay in a single tree is when a single statement or declaration splits into too many variants:

| Reason shown in `--inspect` | Limit |
| --- | --- |
| Variant combinations in a single statement or declaration exceed the limit | 256 copies or 400,000 total duplicated tokens per statement/declaration |
| Variant combinations in a single macro expansion exceed the limit | 256 copies per macro expansion |

For example, 9 or more independent `#ifdef` directives inside a single statement yield at least 512 combinations and exceed the limit.
`#ifdef` directives in separate statements never multiply together, regardless of how many there are.

When the limit is exceeded, Shaderlyn fixes symbols involved in that statement one by one until the combinations fit within the limit. Those fixed symbols become targets for Approach B.
The reason is shown in the "Symbol handling" tab of `--inspect`.

## 4. Parsing

The parser receives only the token stream from stage 3 and builds a single syntax tree. It knows nothing about conditions.
Merged branches are parsed straight through as consecutive tokens without directives.

This is why stage 3 duplicates mid-statement splits into whole statements per variant.
If `float m` / `#ifdef _A` / `= 1` / `#else` / `= 2` / `#endif` / `;` were emitted as-is, the parser would see `float m = 1 = 2 ;`, which is not a valid statement.
When split into whole statements, the parser sees `float m = 1 ; float m = 2 ;`, which is simply two declarations with the same name and keeps the syntax tree intact.
Stage 6 records the conditions showing that the two declarations never coexist.

## 5. Per-variant expansion (Approach B)

When the limit in [3.6](#36-shapes-that-cannot-fit-in-a-single-tree) is exceeded, Shaderlyn re-runs stages 3-4 in separate variants with the fixed symbols enabled.
Unfixed symbols still keep all of their branches in every tree.

### 5.1 Eligible symbols

Only the symbols that had to be fixed to bring an over-limit statement or declaration back under the limit are expanded.
If a single statement contains 10 independent `#ifdef` directives, fixing 2 symbols brings the remaining 8 down to 256 combinations, so only those 2 symbols are targeted.

Shaderlyn picks the symbol that reduces variant count the most. On a tie, it picks the symbol that appears in the most conditions inside the statement.

### 5.2 Variants created

The default tree represents the variant with all fixed symbols disabled.
In addition, Shaderlyn creates variants with each fixed symbol enabled individually and with two or more fixed symbols enabled simultaneously.
For fixed symbols `_A` and `_B`, it creates `_A`, `_B`, and `_A+_B` (as shown in `--inspect`).
Because all other symbols remain in every tree, those 4 trees together cover every variant.

- Multi-value symbols (such as Unreal permutation dimensions) create one variant per value
- Mutually exclusive combinations (such as symbols from the same `#pragma` line) are not created
- For `#pragma multi_compile MODE_A MODE_B` (without `_`), one symbol is always active, so the default variant defines the first symbol `MODE_A`.
  The `#else` branch of `#ifdef MODE_A ... #else` is checked in the variant with `MODE_B` enabled

### 5.3 Limit and CF0102

The number of variants is capped (default `8`, configurable with `--max-symbol-variants`):

```bash
shaderlyn Assets/Shaders --unity-project . --max-symbol-variants 16
```

- The limit applies only to Approach B. Symbols kept in the single tree never consume the variant budget, regardless of how many there are
- Variants skipped because the limit was reached are reported as [CF0102](../rules/CF0102.md). This is an informational notice that unexplored paths remain, not an error in the shader
- Up to 11 independent `#ifdef` directives inside a single statement are covered in full under the default limit
- Passing `0` disables Approach B completely. All fixed symbols are reported as `CF0102`
- Analysis time grows linearly with the number of expanded variants
- The variant limit is part of the analysis cache key; changing it invalidates the cache and re-runs analysis

When the limit is reached, single-symbol variants are kept first, followed by combinations with fewer simultaneously enabled symbols.

When `CF0102` is reported, you can inspect the dropped symbols and their conditions in the "Symbol handling" tab of `--inspect`. To adjust the limit, see [CLI Usage: Symbol variant expansion limit](cli-usage.md#symbol-variant-expansion-limit).

### 5.4 Combinations not written in conditions

Errors that occur only when separate `#ifdef` blocks are active simultaneously are checked too, because all variants live in one tree and type checking assumes specific variants (stage 7):

```hlsl
#pragma multi_compile _ _A
#pragma multi_compile _ _B

#ifdef _A
float2 Get(float x)
#else
float4 Get(float x)
#endif
{
    return x;
}

float F(float x)
{
#ifdef _B
    if (Get(x).z > 0)    // Fails only when both _A and _B are enabled (float2 has no .z)
#else
    if (x > 0)
#endif
    {
        return 1;
    }
    return 0;
}
```

Even though `_A && _B` never appears in any condition, [CF0312](../rules/CF0312.md) reports that the expression has type `float2` when `_A && _B`.

## 6. Condition index

Using the range table from stage 3 and the variants from stage 5, Shaderlyn computes the presence condition for each node in the syntax tree.
Rules query this via [`GetConditionMap()`](../custom-rules/api-reference.md#conditionmap-shaderlynsemanticsconditional).

### 6.1 From ranges to nodes

Ranges emitted by Approach A are converted to source spans, and nodes contained within a span receive its condition.
Nested conditions are combined with logical AND.

Statements duplicated in 3.3 and 3.4 all share the same source span, so source positions cannot distinguish them.
Instead, each duplicated copy has distinct token instances, and conditions are attached based on which copy a node's first and last tokens belong to.

### 6.2 Checking code that exists only in variants

When variants are created, the default tree and each variant tree are diffed, tagging nodes that appear only on one side with their corresponding conditions.
Nodes that exist only in a variant tree are recorded together with their insertion parent in the default tree, and rules traverse those inserted nodes as well. Names declared there can also be referenced from the default variant.

Errors in code produced by macro expansion are also reported if the macro is defined in the user's file.
The diagnostic points to the macro's body, not the call site, because the body is where the fix belongs and multiple calls to the same macro collapse into a single diagnostic:

```hlsl
#ifdef _A
#define HELPER_DECL float Helper() { return Undefined(); }   // <- Reported here
#else
#define HELPER_DECL
#endif
HELPER_DECL
```

Diagnostics inside macros from Unity or external package headers are not reported, because users cannot edit them.
Macros defined in user-authored included headers (such as shared `.hlsl` files) are reported at the macro body just like macros in the current file.
Tokens passed as macro arguments come from the call site and are reported at the call site.

### 6.3 When matching fails (CF0103)

Even after expanding a variant with Approach B, tree matching can sometimes fail.
This happens when the same location becomes a different kind of statement across variants:

```hlsl
// _LIMIT1 through _LIMIT9 switch macros LIMIT1 through LIMIT9 that expand to a statement header like "if (v < 1)" when enabled
#ifdef _BLOCK
#define BODY { v = 1; }
#else
#define BODY v = 2;
#endif

if (v > 0)
    LIMIT1 LIMIT2 LIMIT3 LIMIT4 LIMIT5 LIMIT6 LIMIT7 LIMIT8 LIMIT9 BODY
```

Because a single statement uses macros driven by 10 symbols, there are 1,024 combinations, exceeding the duplication limit (256).
The fixed symbols are analyzed in separate trees, where the body of `if` is a block statement in one tree and an expression statement in another.
This location is reported as [CF0103](../rules/CF0103.md).

To avoid false positives, rules that rely on presence conditions ([CF0311](../rules/CF0311.md), [CF0313](../rules/CF0313.md), [CF0401](../rules/CF0401.md)) do not report anything at an unmerged location.

When a statement or declaration simply takes a different form at the same position, `CF0103` is not reported. Both forms are kept as existing only in their respective variants.
Splitting is supported for statements and declarations whose own tokens differ across variants.
In the `if` example above, only the statement kind of the body changes while the `if` statement's own tokens stay the same.

## 7. Names and types

When a name's declaration varies by variant, Shaderlyn assumes specific variants and determines the type using only declarations visible in each assumed variant.
The assumptions cover combinations of symbols appearing in the conditions of the declarations involved in the expression.

In the [Analysis pipeline](#analysis-pipeline) example, `d` in `return d.x;` sees only `float3 d` under `_A` and only `float4 d` under `!_A`, giving `float3` and `float4` respectively. `d.x` is `float` in both variants.

Cross-branch combinations of separate `#ifdef` blocks are also checked through these assumptions ([5.4](#54-combinations-not-written-in-conditions)).

## 8. Rules and editor

- Diagnostics include their conditions. An error that occurs in only one variant is still a real bug, so it is reported with its variant condition attached (for example, `'Helper' is not declared when _A.`)
- Nothing is reported where the condition is unknown, including `CF0103` locations
- Editor hover lists types and macro expansions per variant when they vary.
  Hovering on a `#define` line shows that line's definition and the condition under which it is active
- `--inspect` exports the full analysis details into a single HTML file

What `--inspect` shows for conditional compilation:

| Tab | Contents |
| --- | --- |
| HLSL | Syntax tree of declarations in the file. Conditional nodes are annotated with `#if <condition>`, including each duplicated copy |
| Symbol handling | For each declared symbol: whether it was kept in the single tree (Approach A), expanded by Approach B (and which variants were created), dropped by the limit, or unused in conditions, along with the reason Approach B was used |

See [3.6](#36-shapes-that-cannot-fit-in-a-single-tree) for the reasons and matching code shapes.

## Examples by analysis approach

| Code shape | Section | Approach | Consumes variant limit | Code inside checked by rules |
| --- | --- | --- | --- | --- |
| Closed at statement/declaration boundaries | [3.2](#32-emitting-both-branches-side-by-side-approach-a) | A | No | Yes |
| Compound conditions (`&&` / `\|\|`) and value comparisons (`#if _A == 1`) | [3.1](#31-parsing-condition-expressions) | A | No | Yes |
| Using a macro whose definition varies by condition | [3.3](#33-macros-whose-definitions-depend-on-conditions) | A (duplicates statement) | No | Yes (including macro body if user-authored) |
| Mid-statement split, type-name-only split, parameter list, return type, or `if` header split | [3.4](#34-mid-statement-if-directives) | A (duplicates statement or function) | No | Yes |
| Switching `#include` directives | [3.5](#35-switching-include-directives) | A | No | Yes |
| More than 256 variants in a single statement or declaration | [3.6](#36-shapes-that-cannot-fit-in-a-single-tree) | B | Yes | Yes |
| Tree matching failed | [6.3](#63-when-matching-fails-cf0103) | B | Yes | Condition-based rules do not report ([CF0103](../rules/CF0103.md)) |
| Variant limit reached | [5.3](#53-limit-and-cf0102) | - | - | Only code in the default variant ([CF0102](../rules/CF0102.md)) |

## Known limitations

The current implementation has the following limitations, each verified against Shaderlyn's analysis output:

| # | Stage | Details |
| --- | --- | --- |
| 1 | 5 | In a statement exceeding the duplication limit, some variants may remain unanalyzed. Under the default limit, this occurs when a single statement contains 12 or more independent `#ifdef` directives. `CF0102` is reported, though only one diagnostic is emitted for skipped multi-symbol combinations regardless of how many were dropped ([5.3](#53-limit-and-cf0102)) |
| 2 | 6 | Macro bodies from Unity or external package headers are not reported. Macro bodies written in the current file or user-authored headers are reported at their definition sites |
| 3 | 8 | Rules based on "does not exist" (`SL1001`, `SL1004`, `URP0001`, `CF0301`, `CF0310`) treat identifiers seen in inactive branches of Unity or external package headers as unanalyzed. Skipped branches in the current file and user-authored headers are tracked by position and only counted if no variant analyzed that position; Unity and external package headers are tracked by name only, so errors involving the same identifier name in an inactive branch are missed |
| 4 | 3 | Conditions comparing against values other than 1 (such as `#if X == 2`) are never true. Unity defines enabled symbols as `1`, so they cannot be true at runtime either. Conditions built solely from declared symbols and constants are reported as [CF0203](../rules/CF0203.md); conditions referencing environment macros or other macros are not reported |
| 5 | 3 | `dynamic_branch` symbols do not create variant differences unless tested in preprocessor conditions. When used in runtime branches (`if (_A)`), both sides are already analyzed |
| 6 | 5 | When the variant limit is reached, dropped variants are chosen by symbol count and alphabetical order without prioritizing by importance |
| 7 | 8 | `CF0102` is reported only at the first condition testing a given symbol. Subsequent `#ifdef` blocks for the same symbol are also unanalyzed, but do not receive separate diagnostics |
| 8 | 5 | A `shader_feature` line without `_` is treated as also allowing a "none enabled" variant. Unity 2019.4 documentation describes this behavior, whereas Unity 6 documentation is ambiguous; if Unity does not generate that variant, Shaderlyn may report errors from a nonexistent variant |

Remaining limitations for user-authored headers (such as analyzing a standalone header file) are documented in [Design Decisions: Open issues](../internals/design-decisions.md#open-issues).

---

## Appendix: Implementation details

This section is intended for contributors. It walks through the same numbered stages from the implementation side so gaps are easy to spot.

Code links refer to file and member names rather than line numbers (which drift on edits). Search for the member name in the linked file.

Entry points per stage:

| Stage | Entry point |
| --- | --- |
| 1-4 | [HlslSyntaxTree.Parse](../../../src/Shaderlyn.Hlsl/HlslSyntaxTree.cs) ([ShaderPreprocessor.Preprocess](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessor.cs) -> [HlslParser](../../../src/Shaderlyn.Hlsl/Parsing/HlslParser.cs)). Lexing runs when the preprocessor reads files ([ShaderLexer](../../../src/Shaderlyn.CFamily/Syntax/ShaderLexer.cs)) |
| Repeating 2-5 | [ShaderCompilationBuilder.Build](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) |
| 6 | [ConditionMapBuilder.Build](../../../src/Shaderlyn.Semantics/Conditional/ConditionMapBuilder.cs), built lazily on the first call to `GetConditionMap()` |
| 7 | [ExpressionTypeBinder](../../../src/Shaderlyn.Semantics/Programs/ExpressionTypeBinder.cs) |

### Appendix 2: Per-environment symbol declarations

Which names are treated as declared symbols varies by environment ([IShaderEnvironment](../../../src/Shaderlyn.Semantics/Environments/IShaderEnvironment.cs)).
Analysis and rules consult only the variant space defined by the environment ([VariantSpace](../../../src/Shaderlyn.Core/Syntax/VariantSpace.cs)).
In the Unity environment, [ShaderSymbols.cs](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) is the single source of truth; other environments (plain HLSL, Unreal) build it from `symbols:` in the configuration file.

| Rule | Code |
| --- | --- |
| Matching `#pragma` prefixes | [ShaderSymbols.DeclaringPragmaPrefixes](../../../src/Shaderlyn.Unity/ShaderSymbols.cs), [IsDeclaringPragmaName](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |
| Arguments (all identifier tokens on the line) | [ShaderSymbols.EnumerateDeclared](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |
| Excluded arguments (underscore-only names) | [ShaderSymbols.IsNoSymbol](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |

Declarations are collected along two paths:

| Path | Input | Used for | Code |
| --- | --- | --- | --- |
| `ReadVariants(unit, result)` | Post-preprocess result (`PragmaDirective` in Unity) | CF0201 / CF0202, variant selection | Unity: [ShaderSymbols.ReadVariantSpace](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |
| `ReadDeclaredVariants(unit, tokens)` | Raw lexed token stream | Determining which names are symbols *before* preprocessing runs | Unity: [ShaderSymbols.ReadVariantSpaceFromTokens](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |

Unity's `ReadDeclaredVariants` inspects only `#pragma` directives in the file being analyzed; declarations in included headers have not been read yet.
After the first preprocessing pass, `ReadVariants` re-collects declarations and, if any header declared symbols, adds them to the merge set and constraints and re-runs preprocessing ([ShaderCompilationBuilder.TryAddIncludedSymbols](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)).
Re-running occurs only when an `#ifdef` actually references an added symbol.

"Used" checks also follow two paths:

| Path | Contents | Code |
| --- | --- | --- |
| `ConditionalIdentifiers` | Identifier tokens tested in conditions | [PreprocessResult.ConditionalIdentifiers](../../../src/Shaderlyn.CFamily/Preprocessing/PreprocessorTypes.cs) |
| `CollectRuntimeReferences(codeTokens)` | Identifiers appearing in code (for `dynamic_branch`), skipping `#` directive lines | [ShaderSymbolAnalyzer.CollectRuntimeReferences](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |

### Appendix 3: Preprocessing

Preprocessing runs in two stages. Stage 1 processes directives and macros conditionally with full accuracy and produces a conditional output tree.
Stage 2 rewrites that tree so statements and declarations appear side by side as complete units.
Stage 1 knows nothing about syntax; stage 2 knows nothing about directives or macros.

| Role | Type |
| --- | --- |
| Expression representing a set of variants | [Presence](../../../src/Shaderlyn.CFamily/Preprocessing/Presence.cs) |
| Set operations on variants (overlap, subset, emptiness) and conversion to display conditions | [ConfigurationSpace](../../../src/Shaderlyn.CFamily/Preprocessing/ConfigurationSpace.cs) |
| Macro definitions across all variants | [MacroTable](../../../src/Shaderlyn.CFamily/Preprocessing/MacroTable.cs) |
| Macro expansion, splitting results per variant when expansion differs | [MacroExpander](../../../src/Shaderlyn.CFamily/Preprocessing/MacroExpander.cs) |
| Evaluating condition expressions to the variants where they hold | [ConditionReader](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionReader.cs) |
| Stage 1 coordinator (directives, `#if` nesting, includes) | [ShaderPreprocessor](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessor.cs) |
| Stage 1 output tree (tokens, branches, copies, directives) | [OutputNodes.cs](../../../src/Shaderlyn.CFamily/Preprocessing/OutputNodes.cs) |
| Stage 2: duplicating mid-statement splits per variant | [UnitNormalizer](../../../src/Shaderlyn.CFamily/Preprocessing/UnitNormalizer.cs) |
| Flattening to token stream and condition range table | [ConditionalOutput](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionalOutput.cs) |

The symbols kept in a single tree (`PreprocessorOptions.BothBranchSymbols`) are collected automatically from each block's `#pragma` directives ([ShaderCompilationBuilder.Build](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs), [CollectBlockSymbols](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)).
There is no CLI flag to override this (`--keep-both-branches` was removed).
`SemanticsOptions.BothBranchSymbols` remains for two internal consumers:

| Consumer | Purpose |
| --- | --- |
| Language server ([AnalysisSession.cs](../../../src/Shaderlyn.LanguageServer/AnalysisSession.cs)) | Cleared when displaying a user-selected variant in the editor |
| Tests | Runs fixed-variant analysis or forces execution through the Approach B path |

#### Evaluating variant sets

Branch conditions, macro definition conditions, and output conditions are all represented as `Presence`.
`Presence` stays as an expression tree; when a set query is needed, `ConfigurationSpace` evaluates it accurately using a binary decision diagram (BDD).
Declaration constraints (mutually exclusive groups and "exactly one" groups) are baked into the BDD, so branches and definitions from nonexistent variants never appear anywhere.

- Symbols unrelated by constraints (mutual exclusion or "requires one") are evaluated independently so unrelated constraints do not slow down queries
- Display conditions for diagnostics and hover are shortened by `ToCondition`, which computes an irredundant sum-of-products and prefers the original written form when it denotes the same set
- Multi-value symbols (`QUALITY` taking 0, 1, or 2) are represented by per-value names (`QUALITY==2`) with an "exactly one" constraint

#### Macro definitions and expansion

- The macro table records `#define` and `#undef` entries in chronological order per name. The active definition in a given variant is the last entry whose condition holds in that variant. Declared symbols are placed in the same table as macros defined to `1` in variants where they are enabled
- Expansion runs over a chosen variant domain ([MacroExpander](../../../src/Shaderlyn.CFamily/Preprocessing/MacroExpander.cs)). If a macro encountered during expansion does not have a single definition across that domain, the domain is partitioned by definition and expansion restarts for each partition. Up to 256 partitions are allowed per expansion; exceeding this selects symbols to fix and records them in `DeclinedBothBranchSymbols`
- Macros whose definitions are all integer constants are not split; they remain a single literal (`ShaderSyntaxToken.ConstantChoices`), except when used in token pasting or stringification. Names used in positions where the value alters types (such as type arguments) are detected after parsing, excluded from this optimization, and re-preprocessed (`ConstantMacrosNotInOneTree`)
- A symbol whose defined state varies by variant is kept as its identifier name when written directly in code, and expanded to `1` inside branches where it is known to be enabled.
  In Unity, the kept identifier is typed as `int` (matching Unity's `static const int _A = 0;` for disabled keywords). In other environments, it is reported as undeclared in variants where it is disabled ([CF0310](../rules/CF0310.md))

#### Includes

- Files using `#pragma once` record the variants in which they have been included and are included again only for the remaining variants ([ShaderPreprocessor.Includes.cs](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessor.Includes.cs)). Include guards need no special handling because their guard macros are recorded conditionally
- Unconditional header expansions are reused via [IncludeCache](../../../src/Shaderlyn.CFamily/Preprocessing/IncludeCache.cs) whenever every macro referenced during expansion has the same definitions. User-authored headers are not cached so edits take effect immediately

#### Statement and declaration duplication

[UnitNormalizer](../../../src/Shaderlyn.CFamily/Preprocessing/UnitNormalizer.cs) splits the output tree into statements and declarations from top to bottom:

1. An `#if` where every branch starts and ends on a unit boundary is emitted as-is, and each branch body is normalized recursively.
2. Otherwise, the normalizer advances through all variants in parallel until the first point that is a unit boundary in every variant, tracked by delimiter depth plus `;`, `}`, and `else` ([UnitScanState](../../../src/Shaderlyn.CFamily/Preprocessing/UnitScanState.cs)).
3. If every conditional split inside a unit is confined to a `{ }` block body, the outer unit is not duplicated and the block body is normalized recursively.
4. Otherwise, the unit is split at its first conditional branch, duplicated per variant, and normalized recursively.

Because all duplicated copies originate from the same source span, mapping conditions by span would make `_A` and `!_A` overlap. Each copy therefore duplicates its tokens (`ShaderSyntaxToken.Duplicate`) and marks its range (`ConditionalTokenRange.IsHoisted`).
Results split from a single macro expansion also share the call site span and are treated as duplicated copies.

The limit per unit is 256 copies or 400,000 total duplicated tokens. Exceeding it selects symbols to fix ([ConfigurationSpace.ChooseToFix](../../../src/Shaderlyn.CFamily/Preprocessing/ConfigurationSpace.cs)) and records them in `DeclinedBothBranchSymbols` and [BothBranchDecline](../../../src/Shaderlyn.CFamily/Preprocessing/PreprocessorTypes.cs) with the reason.
[ShaderCompilationBuilder.ParseAllConfigurations](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) removes those symbols from `BothBranchSymbols` and re-runs preprocessing; an over-limit result is never used.

| Reason | Label in `--inspect` (translated) |
| --- | --- |
| `RegionNotSelfContained` | Variant combinations in a single statement or declaration exceed the limit |
| `CallsConfigurationDependentMacro` | Variant combinations in a single macro expansion exceed the limit |

Label mappings live in [AnalysisInspectorSymbols.cs](../../../src/Shaderlyn.Cli/Inspection/AnalysisInspectorSymbols.cs).

#### What defines a variant

A variant is determined by four layers. Dropping any layer results in analyzing a nonexistent variant:

| Layer | Contents | Where applied |
| --- | --- | --- |
| Environment | `SHADER_API_*`, `UNITY_VERSION`, and similar (one assumed set) | Unity: [UnityOptions.DefaultPredefinedMacros](../../../src/Shaderlyn.Unity/UnityOptions.cs); other environments: `ConfigurePreprocessor`; `--define` ([ValueOptions](../../../src/Shaderlyn.Cli/CommandLineOptions.cs)) |
| Kernel macros | Extra macros passed by `#pragma kernel KMain USE_X` for that kernel only | `ExtraMacros` in [ProgramBlockExtractor](../../../src/Shaderlyn.Unity/ProgramBlockExtractor.cs), [WithExtraMacros](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) |
| Symbols | Shader keywords enabled in this variant | [ConfigurationMacros](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) |
| Declaration constraints | Same-line symbols are mutually exclusive; `multi_compile` without `_` always enables one | [SymbolConstraints](../../../src/Shaderlyn.Core/Syntax/SymbolConstraints.cs) |

Both the default variant and every expanded variant stack these four layers in the exact same order (`ConfigurationMacros`).
Handling any layer separately creates gaps on one path; for instance, an earlier bug omitted kernel macros when building variants.

If enabling a value condition conflicts with another symbol's current value under declaration constraints, that other symbol is switched to a compatible value ([ResolveExcludedValues](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)). In Unreal's `TSRDecimateHistory.usf`, `DIM_16BIT_VALU` cannot be `1` when `PLATFORM_SUPPORTS_REAL_TYPES` is `0` (`exclude`); without switching, the `DIM_16BIT_VALU == 1` tree represented an impossible variant whose condition became `Never`, causing it to resolve against the wrong side of a duplicated declaration (`CF0410`).

### Appendix 4: Parsing

[HlslParser](../../../src/Shaderlyn.Hlsl/Parsing/HlslParser.cs) accepts only `PreprocessResult.Tokens` and never sees the condition range table.
The preprocessor never invokes the parser.

### Appendix 5: Per-variant expansion

`SelectConfigurations` ([ShaderCompilationBuilder.cs](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)) builds the list of variants to expand. Under default settings, only symbols fixed due to exceeding the duplication limit are targeted:

1. Single-symbol variants enabling each fixed symbol individually
2. Multi-symbol combinations enabling two or more fixed symbols together, ordered from smallest combinations upward. Because combinations grow exponentially, only one representative overflow combination is kept to report `CF0102`

When `SemanticsOptions.BothBranchSymbols` restricts merging to a subset of symbols, unmerged symbols also generate:

- **Single-symbol variants** for symbols referenced by conditions in the file being analyzed, or declared and referenced inside an included header
- **Required combinations** ([RequiredConfigurations](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)) for branches only reachable when multiple symbols are defined simultaneously (such as `#if defined(_A) && defined(_B)` or nested `#ifdef`), collected by running with all declared symbols merged (`PreprocessResult.RequiredSymbolCombinations`)

Symbols kept in the single tree are excluded from variants, because their branches already exist in every tree.
Variants of the same priority are sorted alphabetically so ordering is deterministic across runs, dropping from the end when the limit is reached.

If a variant tree hits the duplication limit on another symbol that only splits under that variant, that symbol is added to the fixed set and expansion restarts from the default tree.

The limit is controlled by [SemanticsOptions.DefaultMaxSymbolVariants](../../../src/Shaderlyn.Semantics/SemanticsOptions.cs) (default `8`) and [CommandLineOptions.ReadMaxSymbolVariants](../../../src/Shaderlyn.Cli/CommandLineOptions.cs), and included in the cache key ([AnalysisCacheKey.AppendOptions](../../../src/Shaderlyn.Cli/Caching/AnalysisCacheKey.cs)).
Overflow entries go into `UnexploredSymbols` (single symbols) and `UnexploredSymbolCombinations` (combinations) ([ShaderCompilation.UnexploredSymbols](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs), [UnexploredSymbolCombinations](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs)).

Each variant expands with the same merged symbols as the default variant, fixing only the enabled symbol(s) and symbols mutually exclusive with them ([Expand](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)). Expanding without merging would drop unrelated merged branches from the variant tree and cause tree matching to attach unrelated negated symbols to them.

### Appendix 6: Condition index

[ConditionalMerge.Merge](../../../src/Shaderlyn.Semantics/Conditional/ConditionalMerge.cs) compares the default tree against each variant tree, and [ConditionMapBuilder.Build](../../../src/Shaderlyn.Semantics/Conditional/ConditionMapBuilder.cs) indexes the result:

| Output | Contents | Code |
| --- | --- | --- |
| `ConditionalNodes` | Nodes and their presence conditions | [ConditionalNode](../../../src/Shaderlyn.Semantics/Conditional/ConditionalMerge.cs) |
| `NodeInsertions` | Nodes existing only in a variant tree and their parent insertion point in the default tree | [NodeInsertion](../../../src/Shaderlyn.Semantics/Conditional/ConditionalMerge.cs) |
| `UnmergedLocations` | Locations that failed to match; reported as [CF0103](../rules/CF0103.md) | [ConditionMap.UnmergedLocations](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) |

The condition index also collects merged ranges emitted inside variants (`CollectEmittedRegions`), since a variant-only node may sit inside a merged branch in that variant's tree.

For duplicated statements:

- Ranges are matched by token identity instead of source span: if a node's first and last tokens belong to the same duplicated copy, it receives that copy's condition (`ConditionMap.GetHoistedCondition`)
- Tree-diff results are ignored only where one tree has duplicated copies and the other has an unduplicated statement at the same span ([FindAmbiguousCopies](../../../src/Shaderlyn.Semantics/Conditional/ConditionMapBuilder.cs)). There, position cannot tell which copy matches the single statement (which previously mislabeled `float4 d` as `!_B` under `multi_compile _A _B`). Elsewhere, diff results are kept; discarding them everywhere stripped `_B` from statements duplicated inside `#ifdef _B`, causing false [CF0314](../rules/CF0314.md) errors

#### Presence conditions (`SymbolCondition`)

[SymbolCondition](../../../src/Shaderlyn.Core/Syntax/SymbolCondition.cs) is a sum-of-products (disjunctive normal form) over symbol truth values.
Special values are `Always` (default), `Never`, and `Unknown` (could not be represented), combined via `And`, `Or`, and `Negate`.
It implements `IEquatable<SymbolCondition>` and can be used as a dictionary key.

[ConditionMap.GetCondition](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) builds a node's condition in this order:

1. If inside an unmerged location, returns `Unknown` (never falls back from unknown to `Always`)
2. Intersects diff-derived conditions while walking up ancestor nodes
3. Intersects Approach A merged region conditions
4. If inside a duplicated statement copy, intersects that copy's condition

`IsAlwaysPresent` ([IsAlwaysPresent](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs)) is `GetCondition(node).IsAlways`.

### Appendix 7: Names and types

Variants are assumed by [ExpressionTypeBinder.EnumerateAssumptions](../../../src/Shaderlyn.Semantics/Programs/ExpressionTypeBinder.cs), and per-assumption types are computed by the evaluator returned from [GetEvaluatorFor](../../../src/Shaderlyn.Semantics/Programs/ExpressionTypeBinder.cs).
Functions with the same name returning different types across variants are handled the same way: names whose return types still vary after filtering by argument count are collected upfront (`VaryingFunctions`) and narrowed to visible declarations per assumption.

### Appendix 8: Rules and editor

#### APIs available to rules

For how to write rules, see the [Custom Rules API Reference](../custom-rules/api-reference.md). Implementation locations are listed below:

| API | Contents | Code |
| --- | --- | --- |
| `Programs` | Per-block analysis results for the default variant | [ShaderCompilation.cs](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `SymbolVariants` | Variant analysis results (`EnabledSymbols` holds the enabled symbol names; 2 or more for combination variants) | [SymbolVariants](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `UnexploredSymbols` | Single-symbol variants dropped due to the variant limit | [UnexploredSymbols](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `UnexploredSymbolCombinations` | Combination variants dropped due to the variant limit, with the directive location starting the branch requiring that combination | [UnexploredSymbolCombinations](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `GetConditionMap()` | Presence condition index | [ConditionMap.cs](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) |
| `GetInsertedChildren(node)` | Variant-only nodes inserted as children of `node` | [GetInsertedChildren](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) |
| `EnumerateOwnNodes(program)` | Traversal helper that returns declarations, their descendants, and inserted nodes with their descendants | [EnumerateOwnNodes](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs), [EnumerateInserted](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |

Inserted nodes returned by `EnumerateOwnNodes` are filtered by `IsReportable`: nodes written directly in user files (the current file and user-authored included headers) and nodes originating from macro bodies written in those files (`ShaderSyntaxToken.MacroDefinitionSpan` / `MacroDefinitionSource`).
Nodes from Unity or external package headers and macros defined in them are excluded.

Unanalyzed identifiers consulted by "does not exist" rules live on [ShaderCompilation.UnanalyzedIdentifiers](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) (`SkippedRootIdentifiers` for the current file and `SkippedUserHeaderIdentifiers` for user-authored headers, both tracked by position and cleared if another variant analyzed that position; `SkippedIncludedIdentifiers` tracks Unity and external package headers by name only).

#### Symbol-related rules

| ID | Detection logic | Code |
| --- | --- | --- |
| [CF0201](../rules/CF0201.md) | Names in `ConditionalIdentifiers` that are not declared, match underscore+uppercase naming, are not macros, and appear in the current file. Suppressed in standalone header files (`.hlsl`, etc.) | [ShaderSymbolAnalyzer.ReportUndeclared](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs), [IsMaterialSymbol](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |
| [CF0202](../rules/CF0202.md) | Declared symbols appearing in neither conditions nor runtime references, when declared in the current file | [ReportUnused](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |
| [CF0203](../rules/CF0203.md) | `#if` / `#elif` conditions built solely from declared symbols and constants that evaluate to false under every valid symbol combination. Only checked in the current file. Detected during preprocessing ([NoteIfNeverTrue](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessor.Conditionals.cs)); no variant is created for such branches | [ReportNeverTrue](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |
| [CF0102](../rules/CF0102.md) | One diagnostic per symbol in `UnexploredSymbols`, located at the first condition in the current file referencing it (or start of file if none). Also one per entry in `UnexploredSymbolCombinations`, located at the directive starting the branch that requires that combination | [UnexploredSymbolAnalyzer.cs](../../../src/Shaderlyn.Rules/Semantics/UnexploredSymbolAnalyzer.cs) |
| [CF0314](../rules/CF0314.md) | Reported when the conjunction of two declarations' presence conditions is satisfiable, except that if a variant satisfying that condition was expanded, only when both declarations appear in that variant's tree | [RedeclarationAnalyzer.Collides](../../../src/Shaderlyn.Rules/Hlsl/RedeclarationAnalyzer.cs) |
| [CF0103](../rules/CF0103.md) | Each location in `UnmergedLocations` | [UnresolvedConditionAnalyzer.Analyze](../../../src/Shaderlyn.Rules/Semantics/UnresolvedConditionAnalyzer.cs) |
| [CF0412](../rules/CF0412.md) | Assigns symbol values until the truth value of every target member's and initializer element's presence condition is determined, then counts and compares only those active in each partition. Excludes variants where the declaration does not exist or that the tree does not represent (`GetTreeConfiguration`) | [ValueConversionAnalyzer.CheckInitializerList](../../../src/Shaderlyn.Rules/Hlsl/ValueConversionAnalyzer.cs) |
| `CF0311` and others | Skips reporting where the condition is `Unknown` | [CallSignatureAnalyzer.AnalyzeCall](../../../src/Shaderlyn.Rules/Hlsl/CallSignatureAnalyzer.cs) |

#### Editor (VS Code extension)

The editor allows viewing the file under a selected variant:

| Item | Description | Code |
| --- | --- | --- |
| `shaderlyn/conditionSymbols` | Returns selectable symbol candidates. `declared` indicates whether the name is declared as a variant symbol (`#pragma` in Unity, `symbols:` in config for other environments; v0.1 `declaredByPragma` returns the same value). Multi-value symbols appear per value (`QUALITY==2`) with `variable` and `value`. Mutual-exclusion groups are represented by each symbol's `groups` (all group indices it belongs to) and the response's `groups` (`requiresOne` per group). `group` / `requiresOne` reflect only the first group (for older extensions) | [OnConditionSymbolsAsync](../../../src/Shaderlyn.LanguageServer/ShaderLanguageServer.cs), [ConditionSymbol](../../../src/Shaderlyn.LanguageServer/ConditionSymbols.cs) |
| `shaderlyn/setDefinedSymbols` | Re-analyzes with the selected names defined | [OnSetDefinedSymbolsAsync](../../../src/Shaderlyn.LanguageServer/ShaderLanguageServer.cs) |
| `shaderlyn/inactiveRegions` | Publishes inactive regions to dim | [PublishInactiveRegionsAsync](../../../src/Shaderlyn.LanguageServer/ShaderLanguageServer.cs) |
| Hover | Lists duplicated copies at the same location per variant ([HoverBuilder](../../../src/Shaderlyn.LanguageServer/HoverBuilder.cs)). On macros, shows per-variant expansions at the call site; on `#define` lines, shows that line's definition and condition ([HoverMacros](../../../src/Shaderlyn.LanguageServer/HoverMacros.cs), `PreprocessResult.WrittenDefinitions`) | |

#### `--inspect`

| Tab | Implementation |
| --- | --- |
| HLSL | [AnalysisInspector.WritePrograms](../../../src/Shaderlyn.Cli/Inspection/AnalysisInspector.cs). Fetches `GetCondition` per node and emits `#if` whenever it differs from the parent |
| Symbol handling | [AnalysisInspector.WriteSymbolStates](../../../src/Shaderlyn.Cli/Inspection/AnalysisInspectorSymbols.cs). Priority order: expanded variants -> dropped by limit -> enabled in default variant -> declined without creating a variant -> Approach A -> unused in conditions |

### Verification

| Test | What it compares | Code |
| --- | --- | --- |
| Expansion accuracy across all variants | Tokens projected per variant from the merged token stream against preprocessing that single variant fixed on its own. Compares both handwritten shapes and automatically generated combinations of `#if`, macros, and includes | [MergedTreeOracleTests](../../../tests/Shaderlyn.Tests/MergedTreeOracleTests.cs) |
| Merged vs. unmerged consistency | Default analysis (using Approach A) against analysis with Approach A disabled. Because both are approximations, a shared gap would not be caught | [BothBranchConsistencyTests](../../../tests/Shaderlyn.Tests/BothBranchConsistencyTests.cs) |
| Exhaustive variant oracle | Default analysis against the union of analyzing every Unity variant individually. The exhaustive union is the ground truth | [ConfigurationOracleTests](../../../tests/Shaderlyn.Tests/ConfigurationOracleTests.cs) |
| Per-shape behavior | Verifies whether each code shape uses Approach A and which variants are generated | [VariantShapeTests](../../../tests/Shaderlyn.Tests/VariantShapeTests.cs) |

The exhaustive variant oracle works as follows:

- Variants are enumerated independently in the test without calling `ShaderSymbols` (`multi_compile` without `_` picks one symbol; others include "none"). Reusing the implementation's parser would mask bugs shared by both sides
- Each single variant is analyzed in fixed-variant mode (`SemanticsOptions.FixedSymbolConfiguration`, disabling both Approach A and Approach B). Fixing the variant prevents names in excluded branches from being treated as "might be defined elsewhere"
- Comparison checks rule IDs and locations only, ignoring message wording. Coverage diagnostics (`CF0101`, `CF0102`, `CF0103`, `TOOL0004`) and cross-variant "never exists" rules (`SL1001`, `SL1002`, `SL1004`, `CF0201`, `CF0202`) are excluded
- Conditional diagnostics `CF0311`, `CF0313`, and `CF0315` from default analysis are matched as equivalent to `CF0310` and `CF0312` from fixed-variant analysis
- Shaders with known gaps are listed in `KnownGaps` with a reason; once fixed, they must be removed (forgetting to remove them fails the test)

## See also

- [CLI Usage](cli-usage.md#symbol-variant-expansion-limit): `--max-symbol-variants`
- [CF0102](../rules/CF0102.md): Unexplored symbol paths remain
- [CF0103](../rules/CF0103.md): Condition could not be resolved at a location
- [Custom Rules API Reference](../custom-rules/api-reference.md): `GetConditionMap()` and `SymbolCondition`
- [Architecture](../internals/architecture.md): For contributors, where conditional compilation fits in the full pipeline including ShaderLab
- [Design Decisions: Conditional Compilation](../internals/design-decisions.md#conditional-compilation): Rationale and rejected alternatives
