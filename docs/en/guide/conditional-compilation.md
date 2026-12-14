# Conditional Compilation Analysis

[日本語](../../guide/conditional-compilation.md) | English

This guide explains how Shaderlyn analyzes code switched by `#ifdef` and `#if`, starting from input and proceeding stage by stage. It covers how each stage treats conditional code and what gets reported when parts cannot be analyzed. For a high-level overview, start with [How branches are analyzed](#how-branches-are-analyzed) and [Analysis pipeline](#analysis-pipeline). For implementation details, see the [Appendix](#appendix-implementation-details) at the end.

For branches involving symbols declared with `#pragma`, Shaderlyn checks both sides. Branches that can be handled together syntactically are analyzed in a single pass, while other regions are analyzed by changing the active configuration. Which approach is used depends on the shape of the code.

`CF0102` is reported when some configurations were left unexplored (for example, due to the variant limit), and `CF0103` is reported when nodes cannot be matched across configurations. See [5.3](#53-limit-and-cf0102) and [6.3](#63-when-matching-fails-cf0103) for details.

The [Appendix](#appendix-implementation-details) walks through the same pipeline from the implementation side. All examples in this guide have been verified against actual analysis output.

## Contents

- [Why analyze both branches?](#why-analyze-both-branches)
- [How branches are analyzed](#how-branches-are-analyzed)
- [Analysis pipeline](#analysis-pipeline)
- [1. Lexical analysis](#1-lexical-analysis)
- [2. Parsing symbol declarations](#2-parsing-symbol-declarations)
- [3. Preprocessing](#3-preprocessing)
- [4. Parsing](#4-parsing)
- [5. Per-configuration expansion (Approach B)](#5-per-configuration-expansion-approach-b)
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
If an analyzer only checks the single default configuration, it misses errors in code that is only active in other configurations.

Shaderlyn **checks both sides** of branches controlled by symbols declared with `#pragma`.

## How branches are analyzed

Conditional code is analyzed using one of two approaches depending on the shape of the region:

| Approach | What it does | Stages |
| --- | --- | --- |
| Approach A (emit both branches side by side) | Emits tokens from both branches sequentially and parses them into a single syntax tree in one pass. Each node is tagged with the condition under which it exists | [3](#3-preprocessing), [4](#4-parsing), [6](#6-condition-index) |
| Approach B (analyze per configuration) | Separately preprocesses and parses a configuration with the symbol enabled, then matches the resulting tree against the default configuration's tree | [5](#5-per-configuration-expansion-approach-b), [6](#6-condition-index) |

On this page, each configuration created by Approach B is called a *variant*.
Each variant increases analysis time, and once the limit (default `8`) is reached, remaining symbols are not expanded and are reported as [CF0102](../rules/CF0102.md).
In addition, combinations of separate Approach B regions are only checked if they are written in a condition ([5.4](#54-combinations-not-written-in-conditions)).
Which approach applies to each region is decided during preprocessing.

## Analysis pipeline

Each code block (such as an `HLSLPROGRAM` or a `.compute` kernel) is processed in the following order:

| Stage | Input -> Output | How conditions are handled |
| --- | --- | --- |
| [1. Lexical analysis](#1-lexical-analysis) | Source text -> Token stream | Directives are not yet interpreted as conditions |
| [2. Parsing symbol declarations](#2-parsing-symbol-declarations) | `#pragma` tokens -> Declared symbols and constraints between them | Determines which names are symbols |
| [3. Preprocessing](#3-preprocessing) | Token stream -> Directive-free token stream + table of condition ranges | Decides per region whether both branches can be emitted side by side (Approach A). Conditions are stored in the range table |
| [4. Parsing](#4-parsing) | Token stream -> Single syntax tree | The parser is unaware of conditions |
| [5. Per-configuration expansion](#5-per-configuration-expansion-approach-b) | Unmerged symbols -> Repeats stages 3-4 for each variant | Decides which configurations to create and whether the limit is reached |
| [6. Condition index](#6-condition-index) | Range table and variants -> Per-node presence conditions | Maps ranges to syntax nodes and matches variant trees against the default tree |
| [7. Names and types](#7-names-and-types) | Tree and conditions -> Per-configuration types | Assumes configurations to determine types |
| [8. Rules and editor](#8-rules-and-editor) | Results above -> Diagnostics, hover, `--inspect` | Reports diagnostics with their conditions; skips reporting when a condition is unknown |

If an included header declares symbols, those symbols are added and stages 2-3 are re-run ([`#pragma` in included headers](#pragma-in-included-headers)).

**By the time parsing runs, neither macros nor `#if` directives remain in the token stream.** Conditions are kept on the side as a table mapping token ranges to conditions, and attached to syntax nodes once the tree is built.
Using the following code as an example, here is what each stage produces:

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
| 3 | Token stream `float Shade ( ) { float3 d = 1 ; float4 d = 1 ; d . x = 2 ; return d . x ; }`<br>Range table: tokens 5-9 are `_A` (hoisted copy), tokens 10-14 are `!_A` (hoisted copy), tokens 15-20 are `_A`<br>Macro table contains only the default configuration's `CTYPE` (`float4`) |
| 4 | A tree with 4 statements inside the function body. Having both `float3 d` and `float4 d` side by side does not bother the parser |
| 5 | No variants created (every region was handled by Approach A) |
| 6 | `float3 d = 1;` has `_A`, `float4 d = 1;` has `!_A`, `d.x = 2;` has `_A`, `return d.x;` is unconditional |
| 7 | `d` in `return d.x;` has type `float3` when `_A`, and `float4` when `!_A` |
| 8 | Rules check per configuration. Hover lists types per configuration, and `--inspect` annotates each hoisted copy with `#if _A` / `#if !_A` |

## 1. Lexical analysis

Source text is split into a stream of tokens. `#ifdef _A` becomes three tokens (`#`, `ifdef`, `_A`) and is not yet interpreted as a condition.

In `.shader` files, ShaderLab portions are masked out before extracting code blocks and lexing them (see [Architecture](../internals/architecture.md)).

## 2. Parsing symbol declarations

Any `#pragma` whose name **starts with** `shader_feature`, `multi_compile`, or `dynamic_branch` is treated as declaring symbols (shader keywords in Unity terminology).
This includes `shader_feature_local`, `multi_compile_local_fragment`, and `multi_compile_instancing`.

```hlsl
#pragma multi_compile _ _A _B        // Declares _A and _B
#pragma shader_feature_local _DETAIL // Declares _DETAIL
```

- Every identifier on that line is treated as a declared symbol. Names consisting solely of underscores (`_`, `__`, ...) represent the "no symbol" configuration and are excluded
- Symbols on the same line are mutually exclusive. On a `multi_compile` line without `_`, exactly one symbol is always enabled. These constraints are used when generating configurations (stage 5) and when rules intersect conditions (stage 8)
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

A header's `#pragma` directives **cannot be known until the header is included**.
Therefore, Shaderlyn preprocesses once, re-collects declarations from the result, and if any included header declared symbols, preprocesses again with those symbols included.
Symbols declared in headers are treated identically to `#pragma` directives written in the shader itself:

- `#ifdef _HEADER_QUALITY` emits both branches into a single tree (Approach A).
  Calling `Shade` reports [CF0311](../rules/CF0311.md) (not defined when `!_HEADER_QUALITY`)
- Shapes that cannot be merged are expanded as variants (Approach B).
  `#if` directives inside the header are also treated as conditional branches for **symbols declared by that header itself**
- If a header contains `#pragma multi_compile MODE_A MODE_B` without `_`, `MODE_A` is defined in the default configuration as well. Without picking this up, analysis would run on a nonexistent configuration where neither symbol is defined

## 3. Preprocessing

Preprocessing resolves `#include` directives, expands macros, evaluates `#if` directives, and produces the token stream passed to the parser.
This runs in the default configuration (declared symbols disabled, except the first symbol on any `multi_compile` line without `_`).
Preprocessing is re-run if an included header declared symbols ([`#pragma` in included headers](#pragma-in-included-headers)) or if a macro defined inside a merged branch is expanded in code ([3.5](#35-switching-include-directives)).

For each `#if` region that tests a declared symbol, Shaderlyn decides whether **both branches can be emitted side by side in the token stream**.
If so, it uses Approach A. Otherwise, it emits only the default configuration's branch and marks the symbol as a candidate for Approach B (stage 5).

This stage produces three outputs:

| Output | Contents |
| --- | --- |
| Token stream | Directives removed, with both sides included for merged branches |
| Condition range table | Maps token index ranges to conditions. Matched to syntax nodes in stage 6 |
| Macro table | **Only the last active definition in the default configuration.** Definitions from other configurations are recorded separately with their conditions (3.3) |

### 3.1 Parsing condition expressions

Expressions of the following forms are parsed into symbol conditions ("which symbols must be enabled for this branch to be active"):

| Syntax | Treatment |
| --- | --- |
| `#ifdef X` / `#ifndef X` | Parsed as a symbol condition |
| `#if defined(X)` / `#if defined X` | Parsed as a symbol condition (parentheses optional) |
| `#if X` | Parsed as a symbol condition if `X` is a declared symbol |
| `#if !X`, `#if A && B`, `#if A \|\| B`, `#if (A)` | Parsed as a symbol condition |
| `#if X == 1`, `#if X != 0`, `#if X > 0` | Evaluated as a value expression. If `X` is a declared symbol, a variant configuration is created to check it (Approach B) |
| `#if X == 2`, `#if defined(_X) && defined(_Y)` (same line) | Cannot be true in any configuration. Reports [CF0203](../rules/CF0203.md) and creates no variant |
| `#if SHADER_API_D3D11` | Not a declared symbol; evaluated as a value expression |

`#ifdef _A`, `#if _A`, and `#if defined(_A)` are treated identically. Unity defines enabled symbols as macros with value `1`, and URP itself uses `#if _ALPHATEST_ON`.

**Value comparisons cannot be merged with Approach A.** Although `#if _A == 1` and `#if _A` are active in the same configurations, the former is not parsed as a symbol condition, so a separate variant with `_A` enabled is created.

**Conditions that can never be true in any configuration are reported as [CF0203](../rules/CF0203.md) (Info).**
For any condition built solely from declared symbols and constants, Shaderlyn tests all valid combinations of symbol states; if every combination evaluates to false, the condition is reported as never true.
Impossible combinations (such as enabling two symbols from the same `#pragma` line, or disabling every symbol on a `multi_compile` line without `_`) are not tested.
Conditions referencing environment macros like `SHADER_API_*` are not flagged, because they may be true on another platform.

Environment macros such as `SHADER_API_*` and `UNITY_VERSION` are evaluated using a single assumed set of values (customizable with `--define`).

### 3.2 Emitting both branches side by side (Approach A)

If an `#ifdef` region is closed at statement or declaration boundaries, tokens from both branches are emitted sequentially:

```hlsl
#ifdef _A
    return Helper();     // <- Rules check this code directly
#else
    return 0;
#endif
```

**Compound conditions also work with Approach A.** Because the condition is kept as `_A && _B`, there is no need to enumerate combinations:

```hlsl
#if defined(_A) && defined(_B)
    return Helper();     // <- Code inside is checked
#endif
```

Regions handled by Approach A do not create variants. Even with `--max-symbol-variants 0`, their behavior does not change and `CF0102` is not reported.

A region is merged when every branch has balanced delimiters (`{}`, `()`, `[]`) and ends with `;` or `}` (empty branches are also allowed).
The reason for this rule is explained in [4. Parsing](#4-parsing).
A nested `#if` is merged only when its enclosing `#if` is also merged.
Branches that can never be active together with their enclosing condition (for example, testing another symbol from the same `#pragma` line) are not emitted.

Regions that switch `#define` directives are merged **only if the defined macros are used exclusively inside preprocessor conditions**.
For instance, defining `#define USE_A 1` inside `#ifdef _A` and testing it only in `#ifdef USE_A` allows `USE_A` to be resolved as the condition `_A`, so merging does not alter macro expansion.

### 3.3 Macros whose definitions depend on conditions (Condition hoisting)

When a macro's body changes depending on a condition and that macro is used in code, **the statement using the macro is re-expanded once per definition and emitted side by side**:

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

**Duplication is necessary because conditions can only attach to syntax node presence.**
Conditions attached in stage 6 express "which configurations this node exists in"; a single declaration node cannot have different types in different configurations.
Furthermore, macros are expanded and gone after preprocessing, so expanding only one definition here would prevent the other definition from ever reaching the syntax tree.
Emitting one statement per definition reduces the problem to the same form as 3.2, allowing Approach A to handle it.

Function-like macros work the same way, re-expanding together with their arguments.
Macros switched across three or more branches with `#if ... #elif ... #else` or nested `#if` blocks are also hoisted.
An `#elif` definition receives the conjunction of the negation of all earlier branch conditions and its own condition.
A nested `#if` definition receives the conjunction of the outer and inner conditions.
Redefining after `#undef` is also hoisted: an `#undef` under condition `C` narrows prior definitions' conditions to `prior && !C` (so `#define BODY v = 3;` followed by `#ifdef _A` / `#undef BODY` / `#define BODY { v = 1; }` gives the earlier definition condition `!_A`).
Definitions inside user-authored included headers (such as shared `.hlsl` files) are also recorded with their merged branch conditions and hoisted.
Definitions in Unity or external package headers are not hoisted.
Macros defined with the same name in separate `#ifdef` blocks (`#ifdef _A` and `#ifdef _B`) are hoisted as well.
If the definitions do not cover all configurations (no `#else`), an undefined branch copy is also produced.
Up to 4 branches (including the undefined branch) are hoisted per macro.
If a single statement uses two or more condition-dependent macros, Shaderlyn duplicates it for each valid combination of definitions (for example, `VTYPE n = SCALE * v;` where `VTYPE` varies on `_NORMALMAP` and `SCALE` varies on `_DETAIL` produces 4 copies).
Each combination's condition is the conjunction of the individual definitions' conditions, omitting combinations ruled out by symbol constraints.
Up to 3 macros and up to 8 combinations are supported per statement.

If the branches switching `#define` also contain non-`#define` code (such as function or variable declarations), both branches are merged and statements using the macro are hoisted per definition. If an unhoistable use is encountered (expansion inside another macro's body, inside a merged branch, or a statement where hoisting fails), preprocessing is re-run without merging that symbol.
Macros with only a single definition (defined only inside `#ifdef _A` with no other definition) are not hoisted.

**The parser determines the statement boundaries for hoisting.** Counting delimiters alone gets the boundary wrong when a macro introduces an unmatched brace (such as `#define BEGIN struct Foo {`).
If the expansion for each definition does not parse as complete statements or declarations, Shaderlyn retries at the next candidate boundary.
If no candidate parses, it skips hoisting and expands with the default configuration's value.
When the macro itself terminates a statement (such as `if (v > 0) BODY` followed by `#ifdef` or an enclosing block's `}`), the position right before that directive or `}` is also tried as a boundary candidate.

Indirect use through another macro body (such as `#define COLOR_TYPE CTYPE` used in `COLOR_TYPE color = 1;`) is also hoisted at the call site for each definition of `CTYPE`, tracing up to 8 levels deep.

In the following cases, macro hoisting cannot handle the symbol and it falls back to Approach B:

| Code shape | Why it uses Approach B |
| --- | --- |
| Branches switching definitions also contain code AND contain `#undef` or `#include` | `#undef` in a merged branch alters the macro table for later branches; `#include` contents are not yet parsed when deciding whether to merge |
| 5 or more definitions (including the undefined configuration) | Would emit too many copies of the same statement |
| An `#elif` condition cannot be parsed as a symbol condition | The condition for that branch's definition is unknown |
| An `#if` appears inside the statement using the macro | Duplicating the statement would process the directive twice |
| A single statement uses 4 or more condition-dependent macros, or produces 9 or more combinations | Would emit too many copies of the same statement |

Although the hoisted statements occupy the same source line, Shaderlyn tracks which configuration each copy belongs to.
Editor hover displays the type and macro expansion per configuration (hovering `CTYPE` shows `float3` when `_A` and `float4` when `!_A`), and the HLSL tab in `--inspect` labels each copy with `#if _A` / `#if !_A`.

### 3.4 Mid-statement `#if` directives (Condition hoisting)

Regions where `#if` splits the middle of a statement (so emitting both branches directly would not form a valid statement) are handled with the same idea as 3.3: **the enclosing statement from before `#if` through its end is duplicated once per branch and emitted side by side.**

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

Splitting only a type name (`#ifdef _A` / `float2` / `#else` / `float4` / `#endif` / `v = 0;`) or conditionally adding initializer elements (`float4 c = { 1, 2, 3` / `#ifdef _A` / `, 4` / `#endif` / `};`) works the same way.
In the initializer example, the configuration without `_A` has only 3 elements, so [CF0412](../rules/CF0412.md) is reported for `!_A`.
`#elif` branches are hoisted with the conjunction of the negations of earlier branches and their own condition.
If there is no `#else`, an additional copy with no branch body is emitted for configurations where none of the branches are active.

This form does not create variants. Errors that occur only when two separate `#if` directives are active simultaneously are still caught during type checking by assuming configurations ([7. Names and types](#7-names-and-types)).

In the following cases, region hoisting is not performed and Approach B is used instead:

| Code shape | Why it uses Approach B |
| --- | --- |
| The duplicated unit would contain a `{ }` block (conditionally adding function parameters, splitting only a return type, or splitting only an `if` header) | Duplicating the entire function or `if` body would make unconditional code conditional and report the same error once per configuration |
| A branch contains directives other than `#elif`, `#else`, or `#endif` | Duplicating the unit would process directives multiple times |
| 5 or more branches (including the implicit empty branch when `#else` is absent) | Would emit too many copies of the same statement |
| The condition cannot be parsed as a symbol condition, an enclosing `#if` is not merged, or a branch uses a condition-dependent macro | Same reasons as in the table in 3.6 |

If a statement hoisted by region hoisting also uses a condition-dependent macro (3.3), that macro is not hoisted at the same time.
At most one hoisting pass applies to a given unit, so the macro's symbol falls back to Approach B.

### 3.5 Switching `#include` directives

Regions that switch `#include` directives also merge both included headers under their respective conditions.

However, if a macro defined inside one of those headers is expanded in code, that expansion would only reflect a single configuration.
When that happens, Shaderlyn removes the symbol from the merge set and re-preprocesses the block using Approach B.
Macros defined directly inside `#ifdef` blocks in the shader itself are handled by hoisting in 3.3.

In the following example, `a.hlsl` and `b.hlsl` define `VALUE_TYPE`, so this uses Approach B:

```hlsl
#ifdef _A
#include "a.hlsl"       // #define VALUE_TYPE float3
#else
#include "b.hlsl"       // #define VALUE_TYPE float4
#endif

VALUE_TYPE v = Shade();
```

In the next example, the headers only define functions and `VALUE_TYPE` is switched in a separate `#ifdef`. This is handled by Approach A:

```hlsl
#ifdef _A
#include "a.hlsl"
#else
#include "b.hlsl"
#endif

#ifdef _A
#define VALUE_TYPE float3
#else
#define VALUE_TYPE float4
#endif

VALUE_TYPE v = Shade();
```

If an `#include` and a `#define` used in code appear in the same branch, the region cannot be merged as an include switch and falls back to Approach B.

### 3.6 Regions that cannot be merged

Whenever a region cannot be merged, `--inspect` displays the reason and the location of the `#if` directive in the "Symbol handling" (シンボルの扱い) tab:

| Reason shown in `--inspect` | Matching code shape |
| --- | --- |
| Branch contents are not closed at statement/declaration boundaries | Shapes that region hoisting (3.4) cannot handle (conditionally adding parameters, splitting only a return type, splitting only an `if` header) |
| Branch defines a macro used in code | Shapes listed in the table in 3.3 |
| Branch switches included files | Combining `#include` with a `#define` used in code in the same branch |
| Missing `#endif` | Unterminated `#if` (also reports [CF0002](../rules/CF0002.md)) |
| Branch uses a macro whose definition varies by configuration | Using a macro that varies on `_A` inside `#ifdef _B` |
| Condition expression cannot be parsed as a symbol condition | `#if _A == 1`, `#if defined(_A) + 1 > 1` |
| Enclosing `#if` was not merged | Writing an `#if` nested inside an unmerged `#if` |
| `#elif` following an unmerged `#if` | An `#if ... #elif ... #endif` whose first branch could not be merged |
| Macro defined in a merged branch is used in code | Expanding a macro defined inside a conditionally included header (3.5) |

In the examples below, the left side uses Approach B while the right side uses Approach A.
Mid-statement splits (`float m` / `#ifdef _A` / `= 1` / `#else` / `= 2` / `#endif` / `;`) are handled by Approach A via hoisting (3.4).

```hlsl
// Conditional parameter list             // Whole function conditional
float Helper(float a                      #ifdef _A
#ifdef _A                                 float Helper(float a, float b) { return a; }
    , float b                             #else
#endif                                    float Helper(float a) { return a; }
    ) { return a; }                       #endif
```

```hlsl
// Uses V (varies on _A) inside _B        // V is declared outside the condition
#ifdef _B                                 float v = V;
    return V;                             #ifdef _B
#else                                         return v;
    return 0;                             #else
#endif                                        return 0;
                                          #endif
```

Additional reasons are recorded if a directive came from a macro expansion, or when a variant encounters a region that the default configuration did not merge.
These are also shown in the "Symbol handling" tab.

## 4. Parsing

The parser receives only the token stream from stage 3 and builds a single syntax tree. **It knows nothing about conditions.**
Merged branches are parsed straight through as consecutive tokens without directives.

This is why Approach A requires each merged branch to be closed at statement or declaration boundaries.
If `float m` / `#ifdef _A` / `= 1` / `#else` / `= 2` / `#endif` / `;` were merged as-is, the parser would see `float m = 1 = 2 ;`, which is not a valid statement.
When split at statement boundaries, the parser sees `float m = 1 ; float m = 2 ;`, which is simply two declarations with the same name and keeps the syntax tree intact.
Stage 6 records the conditions showing that the two declarations never coexist.
For mid-statement `#if` directives, stage 3 hoists and duplicates the statement per branch (3.4), so the parser receives this valid form.

## 5. Per-configuration expansion (Approach B)

For symbols that could not be merged in stage 3, Shaderlyn re-runs stages 3-4 in variant configurations with those symbols enabled.

### 5.1 Eligible symbols

Only symbols satisfying all of the following criteria are expanded as variants:

- Declared via `#pragma` (branches on undeclared symbols can never be active and are handled by [CF0201](../rules/CF0201.md))
- Tested by an `#if` in the file being analyzed.
  However, **`#if` directives inside included headers are also eligible under certain conditions** (5.2)
- Not produced as a result of macro expansion
- Not already merged by Approach A

### 5.2 Configurations created

| Configuration | Description | Shown in `--inspect` |
| --- | --- | --- |
| Single symbol | Enables one candidate symbol at a time | `_A` |
| Required combination | Enables symbols that must be defined together for a branch to be active, such as `#if defined(_A) && defined(_B)` or `#ifdef _B` nested inside `#ifdef _A` | `_A+_B` |
| Packed configuration | Enables multiple independent symbols (for example, symbols affecting separate functions) in a single expansion, after verifying the result matches expanding them individually | `{_A,_B}` |

**Shaderlyn does not generate all possible combinations.** Exhaustive enumeration produces `2^n` configurations.
Instead, it only creates **combinations explicitly written in conditions**, so the count grows only with what is written.
Nested directives form the conjunction with their enclosing conditions. Even when an outer branch is skipped, nested conditions inside it are still parsed.

```hlsl
#pragma multi_compile _ _A
#pragma multi_compile _ _B

float F(float x)
{
#if defined(_A) && defined(_B)
    if (Missing() > 0)   // <- Checked in the configuration with both _A and _B enabled
#else
    if (x > 0)
#endif
    {                    // <- Only the if-header is split, so this uses Approach B (3.4)
        return 1;
    }
    return 0;
}
```

Because enabling only `_A` or only `_B` never enters this branch, Shaderlyn creates a configuration for the conjunction `_A && _B`.
It reports `CF0310` (`'Missing' is not declared when _A && _B`).

A combination is only created when every symbol in it is declared.
Negated terms (`!_A`) are satisfied by leaving them undefined, so they are omitted from the combination. Disjunctions (`||`) are already covered by individual configurations.
Symbols on the same `#pragma` line (such as `_X` and `_Y` in `#pragma multi_compile _ _X _Y`) are mutually exclusive, so their combination is never created.

For `#pragma multi_compile MODE_A MODE_B` (without `_`), one symbol is always active, so the default configuration defines the first symbol `MODE_A`.
The `#else` branch of `#ifdef MODE_A ... #else` is checked in the variant with `MODE_B` enabled.

For **conditions inside included headers**, single-symbol variants are created only for:

- Symbols declared by the header itself ([`#pragma` in included headers](#pragma-in-included-headers))
- Symbols declared by the current file that could not be merged inside the header.
  Header `#ifdef` blocks are first tried with Approach A; variants are only created for symbols that fail to merge

Shaderlyn does **not** make every header condition on a shader-declared symbol into a variant candidate.
URP shaders declare over 40 symbols whose conditions mostly live in headers; turning all of them into candidates would produce dozens of variants per block and flood the output with `CF0102` diagnostics once the limit is hit.

### 5.3 Limit and CF0102

The number of variants is capped (default `8`, configurable with `--max-symbol-variants`):

```bash
shaderlyn Assets/Shaders --unity-project . --max-symbol-variants 16
```

- **The limit applies only to Approach B.** Symbols merged with Approach A never consume the variant budget, regardless of how many there are
- A packed configuration (`{_A,_B}`) counts as a single variant regardless of how many symbols it packs
- Symbols and combinations dropped because the limit was reached are reported as [CF0102](../rules/CF0102.md). This is an informational notice that unexplored paths remain, not an error in the shader
- Passing `0` disables Approach B completely. Every symbol whose `#ifdef` cannot be handled by Approach A is reported as `CF0102`.
  Because declarations that exist only in variants cannot be seen, rules that report "missing declaration" suppress reports for those names
- Analysis time grows linearly with the number of expanded variants
- The variant limit is part of the analysis cache key; changing it invalidates the cache and re-runs analysis

When the limit is reached, configurations are kept in the following priority order, dropping from the end:

1. Packed configurations (checked first because one expansion covers multiple symbols)
2. Single-symbol configurations referenced by conditions in the current file
3. Combinations written in conditions (conjunctions and nested `#if` directives)
4. Configurations created from conditions inside included headers

Symbols are excluded from packing if they come from a `multi_compile` line without `_`, define macros or switch `#include` directives inside branches, modify the same function or struct as another candidate, or appear together in a required combination.

Dropped combinations are reported as combinations in `CF0102`.

When `CF0102` is reported, you can inspect the dropped symbols and their conditions in the "Symbol handling" tab of `--inspect`. To adjust the limit, see [CLI Usage: Symbol variant limit](cli-usage.md#symbol-variant-expansion-limit). For which code shapes fall back to Approach B, see [Examples by analysis approach](#examples-by-analysis-approach).

### 5.4 Combinations not written in conditions

Approach B creates only single-symbol configurations and combinations written in conditions.
**Code that breaks only when two separate Approach B regions are active simultaneously is not checked:**

```hlsl
#pragma multi_compile _ _A
#pragma multi_compile _ _B

#ifdef _A
float2 Get(float x)      // Splits only the return type -> Approach B (3.4)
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
    if (x > 0)           // Splits only the if-header -> Approach B (3.4)
#endif
    {
        return 1;
    }
    return 0;
}
```

Neither the `_A`-only configuration nor the `_B`-only configuration has an error, and `_A && _B` never appears in any condition, so no `_A+_B` variant is created.
**This gap is not reported**, because both `_A` and `_B` were expanded and the limit was not reached.

**Combinations of Approach A regions ARE checked**, because type checking assumes configurations ([stage 7](#7-names-and-types)).
This includes mid-statement hoisting (3.4): writing `#ifdef _A` / `float2` / `#else` / `float4` / `#endif` / `v = 0;` together with `float r` / `#ifdef _B` / `= v.z` / ... reports [CF0312](../rules/CF0312.md) on `v.z` under `_A && _B`.
Even for Approach B regions, if `#if defined(_A) && defined(_B)` is written or `#ifdef _B` is nested inside `#ifdef _A`, that combination is created and checked (5.2).

## 6. Condition index

Using the range table from stage 3 and the variants from stage 5, Shaderlyn computes the presence condition for each node in the syntax tree.
Rules query this via [`GetConditionMap()`](../custom-rules/api-reference.md#conditionmap-shaderlynsemanticsconditional).

### 6.1 From ranges to nodes

Ranges emitted by Approach A are converted to source spans, and nodes contained within a span receive its condition.
Nested conditions are combined with logical AND.

Statements duplicated by hoisting (3.3) all share the same source span, so source positions cannot distinguish them.
Instead, each hoisted copy has distinct token instances, and conditions are attached based on which copy a node's first and last tokens belong to.

### 6.2 Checking code that exists only in variants

The default tree and each variant tree are diffed, tagging nodes that appear only on one side with their corresponding conditions.
Nodes that exist only in a variant tree are recorded together with their insertion parent in the default tree, and rules traverse those inserted nodes as well. Code inside branches picked up by Approach B is therefore checked too:

```hlsl
#ifdef _A
    if (Missing() > 0)   // <- Checked here ('Missing' is not declared when _A)
#else
    if (x > 0)
#endif
    {
        return 1;
    }
```

Names declared inside variant-only branches can also be referenced from the default configuration.

Errors in code produced by macro expansion are also reported **if the macro is defined in the user's file**.
The diagnostic points to the macro's **body**, not the call site, because the body is where the fix belongs and multiple calls to the same macro collapse into a single diagnostic:

```hlsl
#ifdef _A
#define HELPER_DECL float Helper() { return Undefined(); }   // <- Reported here
#else
#define HELPER_DECL
#endif
HELPER_DECL
```

**Diagnostics inside macros from Unity or external package headers are not reported**, because users cannot edit them.
Macros defined in user-authored included headers (such as shared `.hlsl` files) are reported at the macro body just like macros in the current file.
Tokens passed as macro arguments come from the call site and are reported at the call site.

### 6.3 When matching fails (CF0103)

Even after expanding a variant with Approach B, tree matching can sometimes fail.
This happens when the same location becomes **a different kind of statement** across configurations:

```hlsl
#pragma multi_compile _ _MODE_A _MODE_B

#if defined(_MODE_A)
#define BODY { v = 1; }
#elif defined(_MODE_B)
#define BODY v = 2;
#elif defined(_MODE_C)
#define BODY v = 3;
#elif defined(_MODE_D)
#define BODY v = 4;
#else
#define BODY v = 5;             // 5 definitions exceed 3.3 hoisting limit -> Approach B
#endif

if (v > 0)
    BODY
```

Here, the body of `if` is a block statement in one configuration and an expression statement in another.
This location is reported as [CF0103](../rules/CF0103.md).

To avoid false positives, rules that rely on presence conditions ([CF0311](../rules/CF0311.md), [CF0313](../rules/CF0313.md), [CF0401](../rules/CF0401.md)) do not report anything at an unmerged location.

**When a statement or declaration simply takes a different form at the same position, `CF0103` is not reported.** Both forms are kept as existing only in their respective configurations.
The example below uses Approach B, does not produce `CF0103`, and checks both forms:

```hlsl
#define VALUE half(Missing())   // <- Checked when !SHADER_DEBUG
#ifdef SHADER_DEBUG
#undef VALUE
#define VALUE 1
float _DebugScale;              // Code and #undef in same branch -> cannot hoist (3.3) -> Approach B
#endif
half4 frag() : SV_Target { half v = VALUE; return v; }
```

Splitting is supported for statements and declarations whose own tokens differ across configurations.
In the `if` example above, only the statement kind of the body changes while the `if` statement's own tokens stay the same; splitting the entire `if` statement would make unconditional code inside the body conditional, so Shaderlyn does not do that.

Even if an `#if` crosses statement boundaries, matching succeeds as long as the per-configuration trees align structurally.
The following pattern does not trigger `CF0103`:

```hlsl
#ifdef _TOP
    if (a < b)
#else
    y = c - y;
    if (y < d)
#endif
    {
        // Present in the default tree, so code inside is checked
    }
```

## 7. Names and types

When a name's declaration varies by configuration, Shaderlyn assumes specific configurations and determines the type using only declarations visible in each assumed configuration.
The assumptions cover combinations of symbols appearing in the conditions of the declarations involved in the expression.

In the [Analysis pipeline](#analysis-pipeline) example, `d` in `return d.x;` sees only `float3 d` under `_A` and only `float4 d` under `!_A`, yielding types `float3` and `float4` respectively. `d.x` is `float` in both configurations.

For separate regions merged by Approach A, cross-branch combinations of distinct `#ifdef` blocks are also checked through these assumptions ([5.4](#54-combinations-not-written-in-conditions)).

## 8. Rules and editor

- **Diagnostics include their conditions.** An error that occurs in only one configuration is still a real bug, so it is reported with its configuration attached (for example, `'Helper' is not declared when _A.`)
- **Nothing is reported where the condition is unknown.** This applies to `CF0103` locations
- **Editor hover** lists types and macro expansions per configuration when they vary.
  Hovering on a `#define` line shows that line's definition and the condition under which it is active
- **`--inspect`** exports the full analysis details into a single HTML file

What `--inspect` shows for conditional compilation:

| Tab | Contents |
| --- | --- |
| HLSL | Syntax tree of declarations in the file. Conditional nodes are annotated with `#if <condition>`, including each hoisted copy |
| Symbol handling (シンボルの扱い) | For each declared symbol: whether it was merged by Approach A, expanded by Approach B (and which variants were created), dropped by the limit, or unused in conditions, along with the reason it used Approach B and the location of the `#if` responsible |

Selecting a reason row in the "Symbol handling" tab highlights the causing `#if` in the source view.
See [3.6 Regions that cannot be merged](#36-regions-that-cannot-be-merged) for the reasons and matching code shapes.

## Examples by analysis approach

| Code shape | Section | Approach | Consumes variant limit | Code inside checked by rules |
| --- | --- | --- | --- | --- |
| Closed at statement/declaration boundaries | [3.2](#32-emitting-both-branches-side-by-side-approach-a) | A | No | Yes |
| Closed with compound conditions (`&&` / `\|\|`) | [3.2](#32-emitting-both-branches-side-by-side-approach-a) | A | No | Yes |
| Switching `#define` (macro only used in conditions) | [3.2](#32-emitting-both-branches-side-by-side-approach-a) | A | No | Yes |
| Switching `#define` (macro used in code; 3.3 shape) | [3.3](#33-macros-whose-definitions-depend-on-conditions-condition-hoisting) | A | No | Yes (including macro body if user-authored) |
| Switching `#include` (header macros not used in code) | [3.5](#35-switching-include-directives) | A | No | Yes |
| Value comparison (`#if _A == 1`) | [3.1](#31-parsing-condition-expressions) | B | Yes | Yes |
| Mid-statement split, type-name-only split, or initializer element split | [3.4](#34-mid-statement-if-directives-condition-hoisting) | A | No | Yes |
| Splitting parameter lists, return types, or `if` headers (containing function/`if` body) | [3.4](#34-mid-statement-if-directives-condition-hoisting) | B | Yes | Yes |
| Condition-dependent macro used in a shape 3.3 cannot hoist | [3.3](#33-macros-whose-definitions-depend-on-conditions-condition-hoisting) | B | Yes | Yes |
| Macro defined in a conditionally included header used in code | [3.5](#35-switching-include-directives) | B | Yes | Yes |
| Configuration-dependent macro used inside another symbol's `#ifdef` | [3.6](#36-regions-that-cannot-be-merged) | B | Yes | Yes |
| Tree matching failed | [6.3](#63-when-matching-fails-cf0103) | B | Yes | Condition-based rules do not report ([CF0103](../rules/CF0103.md)) |
| Variant limit reached | [5.3](#53-limit-and-cf0102) | — | — | Only code in the default configuration ([CF0102](../rules/CF0102.md)) |

This table summarizes how the current analyzer handles each code shape. Individual examples and criteria are detailed in [3.3](#33-macros-whose-definitions-depend-on-conditions-condition-hoisting), [3.4](#34-mid-statement-if-directives-condition-hoisting), and [3.6](#36-regions-that-cannot-be-merged).

## Known limitations

Below are the current implementation limitations, intentional or otherwise. Every item has been verified by running actual analysis.

| # | Stage | Details |
| --- | --- | --- |
| 1 | 5 | **Combinations of separate Approach B regions that are not written in conditions are not tested.** Code that fails only when an Approach B `#ifdef _A` and an Approach B `#ifdef _B` are both active is not checked in any configuration, and `CF0102` is not reported ([example](#54-combinations-not-written-in-conditions)). Combinations of Approach A regions are checked during type checking, and explicit conjunctions or nested conditions are generated as combinations |
| 2 | 6 | **Macro bodies from Unity or external package headers are not reported.** Macro bodies written in the current file or user-authored headers are reported at their definition sites |
| 3 | 5 | **Not every header condition on shader-declared symbols becomes a variant candidate.** Both branches are first tried with Approach A; variants are only created for symbols that fail to merge ([5.2](#52-configurations-created)) |
| 4 | 8 | **Rules based on "does not exist" (`SL1001`, `SL1004`, `URP0001`, `CF0301`, `CF0310`) treat identifiers seen in inactive branches of Unity or external package headers as unanalyzed.** Skipped branches in the current file and user-authored headers are tracked by position and only counted if no configuration analyzed that position; Unity and external package headers are tracked by name only, so errors involving the same identifier name in an inactive branch are missed |
| 5 | 3 | **Conditions comparing against values other than 1 (such as `#if X == 2`) are never true.** Unity defines enabled symbols as `1`, so they cannot be true at runtime either. Conditions built solely from declared symbols and constants are reported as [CF0203](../rules/CF0203.md); conditions referencing environment macros or other macros are not reported |
| 6 | 5 | **`dynamic_branch` symbols do not create variants unless tested in preprocessor conditions.** When used in runtime branches (`if (_A)`), both sides are already analyzed |
| 7 | 5 | **When the variant limit is reached, symbols are dropped in alphabetical order** rather than by importance |
| 8 | 8 | **`CF0102` is reported only at the first condition testing a given symbol.** Subsequent `#ifdef` blocks for the same symbol are also unanalyzed, but do not receive separate diagnostics |
| 9 | 5 | **A `shader_feature` line without `_` is treated as also allowing a "none enabled" configuration.** Unity 2019.4 documentation describes this behavior, whereas Unity 6 documentation is ambiguous; if Unity does not generate that configuration, Shaderlyn may report errors from a nonexistent configuration |
| 10 | 3 | **Condition-dependent macro hoisting has limits and exceptions.** If a macro has 5 or more definitions (including undefined), if a statement uses 4 or more such macros or yields 9 or more combinations, or if branches with code also contain `#undef` or `#include`, that symbol falls back to Approach B. Definitions in Unity or external package headers are not hoisted either |

Item 1 is the only case that breaks the principle of "report whatever was skipped": it is neither analyzed nor reported.

Remaining limitations for user-authored headers (such as analyzing a standalone header file) are documented in [Design Decisions: Remaining Issues](../internals/design-decisions.md#open-issues).

---

## Appendix: Implementation details

This section is intended for contributors. To make it easier to audit for gaps, it maps each stage above to the actual implementation using the same stage numbers.

Code links refer to file paths and member names without line numbers (which drift as code evolves). Search for the member name in the linked file.

Entry points per stage:

| Stage | Entry point |
| --- | --- |
| 1-4 | [HlslSyntaxTree.Parse](../../../src/Shaderlyn.Hlsl/HlslSyntaxTree.cs) ([ShaderPreprocessor.Preprocess](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessor.cs) -> [HlslParser](../../../src/Shaderlyn.Hlsl/Parsing/HlslParser.cs)). Lexing happens when the preprocessor reads a file ([ShaderLexer](../../../src/Shaderlyn.CFamily/Syntax/ShaderLexer.cs)) |
| Repeating 2-5 | [ShaderCompilationBuilder.Build](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) |
| 6 | [ConditionMapBuilder.Build](../../../src/Shaderlyn.Semantics/Conditional/ConditionMapBuilder.cs), built lazily on the first call to `GetConditionMap()` |
| 7 | [ExpressionTypeBinder](../../../src/Shaderlyn.Semantics/Programs/ExpressionTypeBinder.cs) |

### Appendix 2: Symbol declarations per environment

Which names count as declared symbols varies by environment ([IShaderEnvironment](../../../src/Shaderlyn.Semantics/Environments/IShaderEnvironment.cs)).
Analysis and rules consult only the [VariantSpace](../../../src/Shaderlyn.Core/Syntax/VariantSpace.cs) produced by the environment.
For Unity, all logic lives in [ShaderSymbols.cs](../../../src/Shaderlyn.Unity/ShaderSymbols.cs).
Other environments (plain HLSL, Unreal) build their variant space from `symbols:` in the configuration file.

| Decision | Code |
| --- | --- |
| Declaring `#pragma` names (prefix match) | [ShaderSymbols.DeclaringPragmaPrefixes](../../../src/Shaderlyn.Unity/ShaderSymbols.cs), [IsDeclaringPragmaName](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |
| Arguments (all identifier tokens on the line) | [ShaderSymbols.EnumerateDeclared](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |
| Excluded arguments (underscore-only names) | [ShaderSymbols.IsNoSymbol](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |

Declarations are collected through two paths:

| Path | Input | When used | Code |
| --- | --- | --- | --- |
| `ReadVariants(unit, result)` | Post-preprocess result (`PragmaDirective` in Unity) | `CF0201` / `CF0202`, selecting variant candidates | Unity: [ShaderSymbols.ReadVariantSpace](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |
| `ReadDeclaredVariants(unit, tokens)` | Raw lexed token stream | Needed **before** preprocessing to know which names are symbols | Unity: [ShaderSymbols.ReadVariantSpaceFromTokens](../../../src/Shaderlyn.Unity/ShaderSymbols.cs) |

Unity's `ReadDeclaredVariants` inspects **only the `#pragma` directives in the file being analyzed**; declarations in included headers are not yet known.
Therefore, after the first preprocess pass, `ReadVariants` re-collects declarations, and if included headers declared new symbols, Shaderlyn adds them to the merge set and constraints and **re-preprocesses** ([ShaderCompilationBuilder.TryAddIncludedSymbols](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)).
Re-preprocessing only happens when `#ifdef` / `#if` directives actually test those newly added symbols.

Symbol usage is also tracked through two paths:

| Path | Contents | Code |
| --- | --- | --- |
| `ConditionalIdentifiers` | Identifier tokens tested in preprocessor conditions | [PreprocessResult.ConditionalIdentifiers](../../../src/Shaderlyn.CFamily/Preprocessing/PreprocessorTypes.cs) |
| `CollectRuntimeReferences(codeTokens)` | Identifiers appearing in code (for `dynamic_branch`); skips lines starting with `#` | [ShaderSymbolAnalyzer.CollectRuntimeReferences](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |

### Appendix 3: Preprocessing

#### Parsing condition expressions

[ShaderPreprocessorDirectives.cs](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) converts condition expressions into `SymbolCondition`.
The entry point is [TryReadDefinedCondition](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs), parsing in precedence order: `||`, `&&`, unary (`!`), and atoms (`defined(X)`, declared symbol checks, valued symbol comparisons, and other units not split by `||` or `&&`).

| Syntax | Code |
| --- | --- |
| `#ifdef X` / `#ifndef X` | [EvaluateDefinedLine](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs) |
| `#if defined(X)` / `#if defined X` | [ReadDefinedAtom](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) |
| `#if X` (only when `X` is a declared symbol) | [ReadSymbolAtom](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) |
| `!`, `&&`, `\|\|`, parentheses | [ReadOrExpression](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs), [ReadUnaryExpression](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) |
| Value expressions like `#if X == 1` | Returns `null` above. If `X` is a declared symbol, [ReadSymbolAtom](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) still records the reference |

"Declared symbol" checks use `BothBranchSymbols` (next subsection). Expressions that cannot be converted go through [DeclineBothBranchSymbolsIn](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) and are evaluated for their value in the current configuration, keeping only one branch (decline reason: `UnreadableCondition`).

References are recorded via `RecordConditionalIdentifier` ([definition](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs)) from four call sites:

| Call site | Form |
| --- | --- |
| [ReadSymbolAtom](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) | Bare identifier in an `#if` expression (recorded even if not declared) |
| [ReadDefinedAtom](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs) | Converting `defined(X)` into a condition |
| [EvaluateDefinedLine](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs) | `#ifdef X` / `#ifndef X` |
| [ResolveDefinedOperators](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs) | Evaluating `defined` as a numeric value |

#### Approach A implementation

The symbols eligible for merging (`BothBranchSymbols`) are collected automatically per code block from that block's `#pragma` directives ([ShaderCompilation.Build](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs), [CollectBlockSymbols](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)).
There is no CLI flag to override this (`--keep-both-branches` was removed).
`SemanticsOptions.BothBranchSymbols` still exists and is used in two places:

| Consumer | Purpose |
| --- | --- |
| Language server ([AnalysisSession.cs](../../../src/Shaderlyn.LanguageServer/AnalysisSession.cs)) | Cleared when displaying a user-selected configuration in the editor |
| Tests | Forces execution through the Approach B path. [BothBranchConsistencyTests](../../../tests/Shaderlyn.Tests/BothBranchConsistencyTests.cs) runs both default and empty sets and asserts identical diagnostics |

Whether a region is safe to merge is decided by lookahead scanning in [ConditionalRegionScanner.cs](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionalRegionScanner.cs) ([Scan](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionalRegionScanner.cs), [ClassifyBranch](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionalRegionScanner.cs); classifications in [ConditionalRegionLayout](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionalRegionScanner.cs)):

| Classification | Criteria |
| --- | --- |
| `Mergeable` | Every branch has balanced delimiters (`{}`, `()`, `[]`) and ends with `;` or `}` (empty branches allowed) |
| `NotSelfContained` | Fails the above (mid-statement, parameter list, ends with `,`, and so on). If the enclosing unit contains no `{ }` block, hoisted per branch (next subsection) |
| `DefinesMacros` | Region contains `#define` / `#undef`. Merged only if defined names are used solely in conditions ([CanMerge](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs)) |
| `SwitchesIncludes` | Region contains `#include`. Any `#define` inside follows the same criteria as `DefinesMacros` (`MergeSwitchedIncludes`). Region end is still located without scanning contents ([FindRegionEnd](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionalRegionScanner.cs)); previously, returning early caused trailing `#define` lines after the region to be misattributed to it |
| `Unterminated` | Missing `#endif` |

Additional notes:

- Inner `#if` blocks are classified first by the same rules; if an inner block is not `Mergeable`, the outer block returns that same classification
- Directive lines themselves are ignored when checking tokens (since they are not emitted)
- Nested blocks are merged **only when their enclosing block is also merged** ([ChooseKeptCondition](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs))
- Variants merge only the regions that the default configuration merged (`PreprocessorOptions.MergeOnlyRegions`). Because mergeability depends on macro state, letting variants make different merge decisions would introduce diffs unrelated to the active symbol. Regions are keyed by directive `(file, offset)` including included headers, and preserved in include cache records so reused headers do not lose them
- Variants are expanded with the same `DeclaredSymbols` as the default configuration. Conditional macro definitions (such as `#define WNB` inside `#if !defined(_B)`) record conditions using `DeclaredSymbols`; leaving it empty caused variants to skip merging `#ifdef WNB` and attach unrelated negated keywords (observed with `WRITE_NORMAL_BUFFER` in HDRP's `Lit.shader`)
- If an unmerged condition tests a macro defined inside a merged branch, the branch's symbol is removed from the merge set and preprocessing is re-run (`NoteMergedMacroConditionUse`). Because merged `#define` directives stay active in every configuration, evaluating existence there would otherwise take the defined branch even in configurations without the definition
- Keywords removed from the merge set during a re-run are added to variant candidates even if their conditions appear only in headers, since non-mergeable keywords do not record merge declines
- Keywords expanded without merging have fixed values in that configuration. When such a keyword appears in a recorded conditional macro's condition, it is substituted with its known value before deciding whether to merge (`SymbolCondition.Assume`). Without substitution, a `#define` from an inactive branch leaks into the configuration (observed in HDRP's `Lit.shader`: `_HEIGHTMAP` -> `_CONSERVATIVE_DEPTH_OFFSET` -> `SV_POSITION_QUALIFIERS`). Condition hoisting likewise skips definitions unreachable in that configuration
- If a macro defined inside a merged branch is expanded in code, that symbol is removed from the merge set and the block is re-preprocessed (`PreprocessResult.MergedMacroConflicts`, [ParseWithoutMergedMacroConflicts](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)). Uses inside included headers are tracked in include records as well

Symbols appearing in declined regions are recorded in `DeclinedBothBranchSymbols` and become Approach B candidates ([DeclineBothBranchSymbolsIn](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs), [CollectMergedSymbols](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)).
If a symbol fails to merge in even one region, it becomes a candidate even if it merged successfully in other regions.

#### Condition hoisting

Implemented in [ShaderPreprocessorHoisting.cs](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs):

- Macro definitions are recorded with their conditions even inside skipped branches ([RecordConditionalDefinition](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDefines.cs)). `#undef` (including inside skipped branches) narrows prior definitions' conditions to `prior ∧ ¬(undef path condition)` ([ForgetConditionalDefinitions](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDefines.cs)), discarding the record if the condition is unknown or `Always`. Without narrowing, redefining after `#undef` was falsely reported as redefinition without `#undef` (`CF0002`)
- Definitions in user-authored headers are recorded with their merged branch condition (`CurrentCondition`), since header paths do not treat the current file's symbols as path conditions. Definitions in skipped header branches are not recorded. Expansions performed during hoisting are not counted as `MergedMacroConflicts` ([NoteMergedMacroUse](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDefines.cs)). User-authored headers are not cached or reused (`IsUserHeaderInclude`) because conditional definitions are not captured in cached outputs
- A macro is hoisted when it has at least 2 distinct conditional definitions with known conditions and at most 4 total branches including the undefined branch ([GetHoistableDefinitions](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs))
- Even if an identifier in a statement is not itself condition-dependent, Shaderlyn traces through macro bodies up to 8 levels deep; if it reaches exactly one hoistable macro, the statement is hoisted for that macro's definitions ([FindHoistableThroughMacros](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs)). Results are memoized per macro definition and invalidated whenever the macro table or conditional definitions change
- When a statement references 2 or more condition-dependent macros, it is hoisted for each valid combination of their definitions ([CombineWithOtherMacros](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs)), up to 3 macros and 8 combinations. If exceeded, only the triggering macro is hoisted
- Regions containing both switched `#define` directives and code are merged as long as they contain no `#undef` or `#include` ([CanMergeWithHoisting](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs)). Macro uses are hoisted, and unhoistable expansions trigger a re-run via `MergedMacroConflicts`
- When a nested `#if` splits a merged branch, the full span of the outer branch is also recorded under the outer condition ([CloseBranchRange](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDirectives.cs)). Because node conditions only apply when a node falls inside a single range, functions with an `#if` inside their body previously got no condition (`Always`) and triggered false `CF0314` duplicate-declaration errors across branches
- Statement boundary candidates ([EnumerateUnitEnds](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs)) include delimiter-balanced `;` and `}` tokens as well as the position before a directive or before an enclosing block's closing `}`, handling macros that terminate a statement themselves (`if (v > 0) BODY` followed by `#ifdef`, or `{ ... BODY }`)
- Because all hoisted copies originate from the same source span, mapping conditions by span would make `_A` and `!_A` overlap and collapse to `Always`. Each hoisted copy therefore duplicates its tokens (`ShaderSyntaxToken.Duplicate`) and marks its range (`ConditionalTokenRange.IsHoisted`)
- When a `#define`-only region (containing only `#define`, `#undef`, `#if`, `#ifdef`, `#ifndef`, `#elif`, `#else`, `#endif`; [FindHoistableDefinitions](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs)) was declined with `RegionDefinesMacros`, and every code expansion of its macros was satisfied by hoisting, the symbol is restored as merged at the end of preprocessing ([RestoreHoistedDeclines](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs)). This restoration also covers `#elif` symbols in the same region (`FollowsUnmergedBranch`), symbols declined on the `#if` line, and nested `#if` symbols (`OuterNotMerged`, [FindEnclosingHoistableMacros](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs)). Required combinations collected in that region are only kept if the symbol was not restored. Any non-hoisted expansion is recorded by [NoteUnhoistedExpansion](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorHoisting.cs) (failed hoisting, expansion inside another macro body or header where hoisting did not run, or expansion while hoisting a different macro in the same statement)
- Mid-statement `#if` regions (`NotSelfContained`) duplicate the enclosing statement from its start before `#if` to its end after `#endif` per branch ([TryHoistRegion](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorRegionHoisting.cs)). Hoisting is declined if the unit contains a non-initializer `{` (not immediately preceded by `=`, `,`, or `{`), if any branch contains directives other than `#elif` / `#else` / `#endif`, if an `#elif` condition cannot be parsed, or if there are 5 or more branches. Like `FindDeclineReason`, it also checks for unmerged outer conditions and calls to configuration-dependent macros
- Unit boundary tracking (`NoteUnitBoundary`) does not treat initializer braces as statement boundaries, so hoisting starts before the declaration rather than inside the brace list
- Even on early returns during scanning (non-self-contained `#else` / `#elif`, unmergeable inner `#if`, or `#include`), the scanner still locates the end of the region ([ConditionalRegionScanner.Scan](../../../src/Shaderlyn.CFamily/Preprocessing/ConditionalRegionScanner.cs)) so region hoisting can search for the unit end after `#endif`
- After hoisting a statement, the unit anchor advances past the hoisted unit and brace depth is recounted (`MoveUnitAnchorPastUnit`)

#### Recording decline reasons

[BothBranchDecline](../../../src/Shaderlyn.CFamily/Preprocessing/PreprocessorTypes.cs) records the symbol, reason (`BothBranchDeclineReason`), file, and directive span (`DirectiveSpan`) via [AddDeclinedSymbol](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorDefines.cs).
It does not affect analysis behavior; it is consumed by the `--inspect` "Symbol handling" tab and Unity built-in shader corpus measurements ([UnityCorpusTests](../../../tests/Shaderlyn.Tests/UnityCorpusTests.cs)).

| Reason | Label in `--inspect` (translated) |
| --- | --- |
| `RegionNotSelfContained` | Branch contents are not closed at statement/declaration boundaries |
| `RegionDefinesMacros` | Branch defines a macro used in code (could not be covered by per-definition hoisting) |
| `RegionSwitchesIncludes` | Branch switches included files |
| `RegionUnterminated` | Missing `#endif` |
| `CallsConfigurationDependentMacro` | Branch uses a macro whose definition varies by configuration |
| `UnreadableCondition` | Condition expression cannot be parsed as a symbol condition (evaluated as a value) |
| `OuterNotMerged` | Enclosing `#if` was not merged |
| `FollowsUnmergedBranch` | `#elif` following an unmerged `#if` |
| `NotInFile` | Directive originated from a macro expansion |
| `OutsideDefaultMergedRegions` | Region was not merged in the default configuration |
| (`MacroConflictSymbols`) | Macro defined in a merged branch is used in code (such as switched `#include`) |

Label mappings live in [AnalysisInspectorSymbols.cs](../../../src/Shaderlyn.Cli/Inspection/AnalysisInspectorSymbols.cs).

#### What defines a configuration

A configuration is determined by four layers. Dropping any layer results in analyzing a nonexistent configuration:

| Layer | Contents | Where applied |
| --- | --- | --- |
| Environment | `SHADER_API_*`, `UNITY_VERSION`, and similar (one assumed set) | Unity: [UnityOptions.DefaultPredefinedMacros](../../../src/Shaderlyn.Unity/UnityOptions.cs); other environments: `ConfigurePreprocessor`; `--define` ([ValueOptions](../../../src/Shaderlyn.Cli/CommandLineOptions.cs)) |
| Kernel macros | Extra macros passed by `#pragma kernel KMain USE_X` for that kernel only | `ExtraMacros` in [ProgramBlockExtractor](../../../src/Shaderlyn.Unity/ProgramBlockExtractor.cs), [WithExtraMacros](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) |
| Symbols | Shader keywords enabled in this configuration | [ConfigurationMacros](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs) |
| Declaration constraints | Same-line symbols are mutually exclusive; `multi_compile` without `_` always enables one | [SymbolConstraints](../../../src/Shaderlyn.Core/Syntax/SymbolConstraints.cs) |

Both the default configuration and every variant stack these four layers in the exact same order (`ConfigurationMacros`).
Handling any layer separately creates gaps on one path; for instance, an earlier bug omitted kernel macros when building variants.

### Appendix 4: Parsing

[HlslParser](../../../src/Shaderlyn.Hlsl/Parsing/HlslParser.cs) accepts only `PreprocessResult.Tokens` and never sees the condition range table.
Condition hoisting asks the same parser via [IsCompleteUnits](../../../src/Shaderlyn.Hlsl/Parsing/HlslParser.cs) whether duplicated fragments form complete statements, because delimiter counts and trailing punctuation alone cannot reject broken fragments like `float v = ;`.

### Appendix 5: Per-configuration expansion

`SelectVariantSymbols` ([ShaderCompilationBuilder.cs](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)) builds the list of configurations to expand:

**(a) Single-symbol configurations.** Selects every name satisfying all of:

- Declared via `#pragma`
- Not merged by Approach A
- Not introduced by macro expansion
- Referenced by a condition in **the file being analyzed** (header conditions are handled in (c))

**(b) Required combinations** ([SelectVariantCombinations](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)):

- Collected for each unmerged branch by **conjuncting all enclosing branch conditions** ([RecordRequiredCombinations](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorConditionals.cs), [EnumerateRequiredCombinations](../../../src/Shaderlyn.Core/Syntax/SymbolCondition.cs)). Even if an outer branch is skipped, nested conditions are still parsed
- Only symbols declared by the block (`PreprocessorOptions.DeclaredSymbols`) count as symbols in conditions. Because this is passed separately from `BothBranchSymbols`, disabling merging does not alter the collected combinations
- Every symbol in the combination must be declared. Mixing in Approach A symbols is allowed (an unmerged `#ifdef _B` inside a merged `#ifdef _A` is active in neither `_A` alone nor `_B` alone). Combinations consisting solely of merged symbols are already represented in the default tree and are skipped
- Rejecting same-line combinations and skipping impossible nested branches in Approach A are handled by [SymbolConstraints](../../../src/Shaderlyn.Core/Syntax/SymbolConstraints.cs) (`PreprocessorOptions.SymbolConstraints`). Rules checking whether intersected conditions are satisfiable call `ConditionMap.IsPossible`. In the combined index across all passes, only pairs mutually exclusive in every pass are treated as exclusive
- Conditions shown in diagnostics and hover are simplified by removing redundant terms implied by constraints (`ConditionMap.Simplify` -> [SymbolConstraints.Reduce](../../../src/Shaderlyn.Core/Syntax/SymbolConstraints.cs)). Negations of mutually exclusive symbols are dropped, and negating all but one symbol on a `multi_compile` line without `_` simplifies to that remaining symbol (for example, under `multi_compile _A _B` and `multi_compile _C _D`, `(_A && !_C && _D) || (!_B && !_C && _D)` simplifies to `_A && _D`)
- For a `multi_compile` line without `_`, the default configuration and any variant that does not enable one of its symbols automatically defines the first symbol ([ConfigurationMacros](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)). Enabling only the first symbol duplicates the default configuration and is skipped; branches requiring the first symbol to be absent generate a variant enabling another symbol from the same line ([SymbolConstraints.EnumerateRequiredCombinations](../../../src/Shaderlyn.Core/Syntax/SymbolConstraints.cs)). `shader_feature` is excluded ([Known limitations](#known-limitations) #9, [ShaderSymbols.IsRequiredSet](../../../src/Shaderlyn.Unity/ShaderSymbols.cs))

**(c) Header condition configurations.** Single-symbol variants are generated only for:

- Symbols declared by the header itself (`IncludedDeclaredSymbols`)
- Symbols declared by the current file that failed to merge inside the header (`declinedInHeaders`), since the unmerged branch would otherwise not appear in any tree

**Configurations are ordered (a), (b), (c)**, dropping from the end when the limit is reached.
(a) is sorted alphabetically and (b) by joined symbol string, ensuring deterministic ordering across runs.

Independent keywords are packed into a single expansion (`PackIndependentSymbols`). Which keyword caused each diff is determined from overlapping `#if` chains (`KeywordRegions`); if ambiguous, those keywords are re-expanded individually. A packed configuration consumes only 1 slot of the variant limit.

The limit is controlled by [SemanticsOptions.DefaultMaxSymbolVariants](../../../src/Shaderlyn.Semantics/SemanticsOptions.cs) (default `8`) and [CommandLineOptions.ReadMaxSymbolVariants](../../../src/Shaderlyn.Cli/CommandLineOptions.cs), and included in the cache key ([AnalysisCacheKey.AppendOptions](../../../src/Shaderlyn.Cli/Caching/AnalysisCacheKey.cs)).
Overflow entries go into `UnexploredSymbols` (single symbols) and `UnexploredSymbolCombinations` (combinations) ([ShaderCompilation.UnexploredSymbols](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs), [UnexploredSymbolCombinations](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs)).

Each variant expands with the same merged symbols as the default configuration, fixing only the enabled symbol(s) and symbols mutually exclusive with them ([Expand](../../../src/Shaderlyn.Semantics/Programs/ShaderCompilationBuilder.cs)). Expanding without merging would drop unrelated merged branches from the variant tree and cause tree matching to attach unrelated negated symbols to them.

### Appendix 6: Condition index

[ConditionalMerge.Merge](../../../src/Shaderlyn.Semantics/Conditional/ConditionalMerge.cs) compares the default tree against each variant tree, and [ConditionMapBuilder.Build](../../../src/Shaderlyn.Semantics/Conditional/ConditionMapBuilder.cs) indexes the result:

| Output | Contents | Code |
| --- | --- | --- |
| `ConditionalNodes` | Nodes and their presence conditions | [ConditionalNode](../../../src/Shaderlyn.Semantics/Conditional/ConditionalMerge.cs) |
| `NodeInsertions` | Nodes existing only in a variant tree and their parent insertion point in the default tree | [NodeInsertion](../../../src/Shaderlyn.Semantics/Conditional/ConditionalMerge.cs) |
| `UnmergedLocations` | Locations that failed to match; reported as [CF0103](../rules/CF0103.md) | [ConditionMap.UnmergedLocations](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) |

The condition index also collects merged ranges emitted inside variants (`CollectEmittedRegions`), since a variant-only node may sit inside a merged branch in that variant's tree.

For statements duplicated by hoisting:

- Ranges are matched by token identity rather than source span: if a node's first and last tokens belong to the same hoisted copy, it receives that copy's condition (`ConditionMap.GetHoistedCondition`)
- Tree-diff results are ignored only where one tree has hoisted copies and the other has an unhoisted statement at the same span ([FindAmbiguousCopies](../../../src/Shaderlyn.Semantics/Conditional/ConditionMapBuilder.cs)). There, position cannot tell which copy matches the single statement (which previously mislabeled `float4 d` as `!_B` under `multi_compile _A _B`). Elsewhere, diff results are kept; discarding them everywhere stripped `_B` from statements hoisted inside `#ifdef _B`, causing false [CF0314](../rules/CF0314.md) errors

#### Presence conditions (`SymbolCondition`)

[SymbolCondition](../../../src/Shaderlyn.Core/Syntax/SymbolCondition.cs) represents a sum-of-products (disjunctive normal form) over symbol truth values.
Special values are `Always` (default), `Never`, and `Unknown` (could not be represented), combined via `And`, `Or`, and `Negate`.
It implements `IEquatable<SymbolCondition>` and can be used as a dictionary key.

[ConditionMap.GetCondition](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) builds a node's condition in this order:

1. If inside an unmerged location, returns `Unknown` (never falls back from unknown to `Always`)
2. Intersects diff-derived conditions while **walking up ancestor nodes**
3. Intersects Approach A merged region conditions
4. If inside a hoisted statement copy, intersects that copy's condition

`IsAlwaysPresent` ([IsAlwaysPresent](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs)) is `GetCondition(node).IsAlways`.

### Appendix 7: Names and types

Configurations are assumed by [ExpressionTypeBinder.EnumerateAssumptions](../../../src/Shaderlyn.Semantics/Programs/ExpressionTypeBinder.cs), and per-assumption types are computed by the evaluator returned from [GetEvaluatorFor](../../../src/Shaderlyn.Semantics/Programs/ExpressionTypeBinder.cs).
Functions with the same name returning different types across configurations are handled the same way: names whose return types still vary after filtering by argument count are collected upfront (`VaryingFunctions`) and narrowed to visible declarations per assumption.

### Appendix 8: Rules and editor

#### APIs available to rules

For how to write rules, see the [Custom Rules API Reference](../custom-rules/api-reference.md). Implementation locations are listed below:

| API | Contents | Code |
| --- | --- | --- |
| `Programs` | Per-block analysis results for the default configuration | [ShaderCompilation.cs](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `SymbolVariants` | Variant analysis results (`EnabledSymbols` holds the enabled symbol names; 2 or more for combination variants) | [SymbolVariants](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `UnexploredSymbols` | Single-symbol configurations dropped due to the variant limit | [UnexploredSymbols](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `UnexploredSymbolCombinations` | Combination configurations dropped due to the variant limit, with the directive location starting the branch requiring that combination | [UnexploredSymbolCombinations](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |
| `GetConditionMap()` | Presence condition index | [ConditionMap.cs](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) |
| `GetInsertedChildren(node)` | Variant-only nodes inserted as children of `node` | [GetInsertedChildren](../../../src/Shaderlyn.Semantics/Conditional/ConditionMap.cs) |
| `EnumerateOwnNodes(program)` | Traversal helper yielding declarations, their descendants, and **inserted nodes with their descendants** | [EnumerateOwnNodes](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs), [EnumerateInserted](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) |

Inserted nodes returned by `EnumerateOwnNodes` are filtered by `IsReportable`: nodes written directly in user files (the current file and user-authored included headers) and **nodes originating from macro bodies written in those files** (`ShaderSyntaxToken.MacroDefinitionSpan` / `MacroDefinitionSource`).
Nodes from Unity or external package headers and macros defined in them are excluded.

Unanalyzed identifiers consulted by "does not exist" rules live on [ShaderCompilation.UnanalyzedIdentifiers](../../../src/Shaderlyn.Semantics/ShaderCompilation.cs) (`SkippedRootIdentifiers` for the current file and `SkippedUserHeaderIdentifiers` for user-authored headers, both tracked by position and cleared if another configuration analyzed that position; `SkippedIncludedIdentifiers` tracks Unity and external package headers by name only).

#### Symbol-related rules

| ID | Detection logic | Code |
| --- | --- | --- |
| [CF0201](../rules/CF0201.md) | Names in `ConditionalIdentifiers` that are not declared, match underscore+uppercase naming, are not macros, and appear in the current file. Suppressed in standalone header fragments (`.hlsl`, etc.) | [ShaderSymbolAnalyzer.ReportUndeclared](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs), [IsMaterialSymbol](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |
| [CF0202](../rules/CF0202.md) | Declared symbols appearing in neither conditions nor runtime references, when declared in the current file | [ReportUnused](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |
| [CF0203](../rules/CF0203.md) | `#if` / `#elif` conditions built solely from declared symbols and constants that evaluate to false under every valid symbol combination. Only checked in the current file. Detected during preprocessing ([NoteIfNeverTrue](../../../src/Shaderlyn.CFamily/Preprocessing/ShaderPreprocessorNeverTrue.cs)); no variant is created for such branches | [ReportNeverTrue](../../../src/Shaderlyn.Rules/Hlsl/ShaderSymbolAnalyzer.cs) |
| [CF0102](../rules/CF0102.md) | One diagnostic per symbol in `UnexploredSymbols`, located at the first condition in the current file referencing it (or start of file if none). Also one per entry in `UnexploredSymbolCombinations`, located at the directive starting the branch that requires that combination | [UnexploredSymbolAnalyzer.cs](../../../src/Shaderlyn.Rules/Semantics/UnexploredSymbolAnalyzer.cs) |
| [CF0314](../rules/CF0314.md) | Reported when the conjunction of two declarations' presence conditions is satisfiable, except that if a variant satisfying that condition was expanded, only when both declarations actually appear in that variant's tree | [RedeclarationAnalyzer.Collides](../../../src/Shaderlyn.Rules/Hlsl/RedeclarationAnalyzer.cs) |
| [CF0103](../rules/CF0103.md) | Each location in `UnmergedLocations` | [UnresolvedConditionAnalyzer.Analyze](../../../src/Shaderlyn.Rules/Semantics/UnresolvedConditionAnalyzer.cs) |
| [CF0412](../rules/CF0412.md) | Assumes symbol combinations (up to 12 symbols) from the presence conditions of target members and initializer elements, comparing counts per configuration. Excludes configurations where the declaration does not exist or that the tree does not represent (`GetTreeConfiguration`) | [ValueConversionAnalyzer.CheckInitializerList](../../../src/Shaderlyn.Rules/Hlsl/ValueConversionAnalyzer.cs) |
| `CF0311` and others | Skips reporting where the condition is `Unknown` | [CallSignatureAnalyzer.AnalyzeCall](../../../src/Shaderlyn.Rules/Hlsl/CallSignatureAnalyzer.cs) |

#### Editor (VS Code extension)

The editor allows viewing the file under a selected configuration:

| Item | Description | Code |
| --- | --- | --- |
| `shaderlyn/conditionSymbols` | Returns selectable symbol candidates. `declared` indicates whether the name is declared as a configuration axis (`#pragma` in Unity, `symbols:` in config for other environments; v0.1 `declaredByPragma` returns the same value). Valued symbols appear per value (`QUALITY==2`) with `variable` and `value`. Mutual-exclusion groups are represented by each symbol's `groups` (all group indices it belongs to) and the response's `groups` (`requiresOne` per group). `group` / `requiresOne` reflect only the first group (for older extensions) | [OnConditionSymbolsAsync](../../../src/Shaderlyn.LanguageServer/ShaderLanguageServer.cs), [ConditionSymbol](../../../src/Shaderlyn.LanguageServer/ConditionSymbols.cs) |
| `shaderlyn/setDefinedSymbols` | Re-analyzes with the selected names defined | [OnSetDefinedSymbolsAsync](../../../src/Shaderlyn.LanguageServer/ShaderLanguageServer.cs) |
| `shaderlyn/inactiveRegions` | Publishes inactive regions to dim | [PublishInactiveRegionsAsync](../../../src/Shaderlyn.LanguageServer/ShaderLanguageServer.cs) |
| Hover | Lists hoisted copies at the same location per configuration ([HoverBuilder](../../../src/Shaderlyn.LanguageServer/HoverBuilder.cs)). On macros, shows per-configuration expansions at the call site; on `#define` lines, shows that line's definition and condition ([HoverMacros](../../../src/Shaderlyn.LanguageServer/HoverMacros.cs), `PreprocessResult.WrittenDefinitions`) | |

#### `--inspect`

| Tab | Implementation |
| --- | --- |
| HLSL | [AnalysisInspector.WritePrograms](../../../src/Shaderlyn.Cli/Inspection/AnalysisInspector.cs). Fetches `GetCondition` per node and emits `#if` whenever it differs from the parent |
| Symbol handling | [AnalysisInspector.WriteSymbolStates](../../../src/Shaderlyn.Cli/Inspection/AnalysisInspectorSymbols.cs). Priority order: expanded variants -> dropped by limit -> enabled in default configuration -> declined without creating a variant -> Approach A -> unused in conditions |

### Verification

| Test | What it compares | Code |
| --- | --- | --- |
| Merged vs. unmerged consistency | Default analysis (using Approach A) against analysis with Approach A disabled. Because both are approximations, a shared gap would not be caught | [BothBranchConsistencyTests](../../../tests/Shaderlyn.Tests/BothBranchConsistencyTests.cs) |
| Exhaustive configuration oracle | Default analysis against the union of analyzing every Unity configuration individually. The exhaustive union serves as ground truth | [ConfigurationOracleTests](../../../tests/Shaderlyn.Tests/ConfigurationOracleTests.cs) |
| Per-shape behavior | Verifies whether each code shape uses Approach A and which variants are generated | [VariantShapeTests](../../../tests/Shaderlyn.Tests/VariantShapeTests.cs) |

**How the exhaustive configuration oracle works:**

- Configurations are enumerated independently in the test without calling `ShaderSymbols` (`multi_compile` without `_` picks one symbol; others include "none"). Reusing the implementation's parser would mask bugs shared by both sides
- Each single configuration is analyzed with fixed configuration mode (`SemanticsOptions.FixedSymbolConfiguration`, disabling both Approach A and Approach B). Fixing the configuration ensures names in excluded branches are not treated as "might be defined elsewhere"
- Comparison checks rule IDs and locations only, ignoring message wording. Coverage diagnostics (`CF0101`, `CF0102`, `CF0103`, `TOOL0004`) and cross-configuration "never exists" rules (`SL1001`, `SL1002`, `SL1004`, `CF0201`, `CF0202`) are excluded
- Conditional diagnostics `CF0311`, `CF0313`, and `CF0315` from default analysis are matched as equivalent to `CF0310` and `CF0312` from fixed-configuration analysis
- Shaders with known gaps are listed in `KnownGaps` with a reason; once fixed, they must be removed (forgetting to remove them fails the test)

## See also

- [CLI Usage](cli-usage.md#symbol-variant-expansion-limit) — `--max-symbol-variants`
- [CF0102](../rules/CF0102.md) — Unexplored symbol paths remain
- [CF0103](../rules/CF0103.md) — Condition could not be resolved at a location
- [Custom Rules API Reference](../custom-rules/api-reference.md) — `GetConditionMap()` and `SymbolCondition`
- [Architecture](../internals/architecture.md) — For contributors: where conditional compilation fits in the full pipeline including ShaderLab
- [Design Decisions: Conditional Compilation](../internals/design-decisions.md#conditional-compilation) — Rationale and rejected alternatives
