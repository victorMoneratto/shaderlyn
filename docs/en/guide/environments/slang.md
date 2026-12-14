# Slang

[日本語](../../../guide/environments/slang.md) | English

Slang files (`.slang`) are analyzed as Slang even without a configuration file, and even when located under a configuration file for another environment. The VS Code extension behaves the same way.

**Files are checked with common C-family rules (prefix `CF`) verified for Slang and Slang-specific rules (prefix `SG`; [rule list](../../rules/README.md#slang)).**
The `SG` rules report the same errors as slangc 2026.19 on the same line as slangc.

- Syntax builds on HLSL with Slang additions: `import` / `module`, `func`, `let`, `var`, generics (`<T : IFoo>`, `where`), `interface`, `extension`, `typealias`, `associatedtype`, `property`, `__init`, `__subscript`, pointers (`T*`), `is` / `as`, lambda expressions, `try` / `catch` / `throw` / `defer`, and GLSL-style qualifiers (`layout(...)`).
- Types follow HLSL 2021 type rules plus Slang standard library names (from tables built from slang 2026.19 source). Untyped `let` / `var` declarations are checked using the type of their initializer.
- Undeclared type names in variable, parameter, return, and field types, struct bases, generic constraints (`<T : IFoo>`, `where T : IFoo`), and `throws` clauses report [CF0310](../../rules/CF0310.md).
  Qualified names (such as `ns::T` and `T.Differential`) are not checked yet.
- Enumerators can be written unqualified only for enums marked with `[UnscopedEnum]` (otherwise `Fruit.Apple`). If you pass `-unscoped-enum` to slangc, set [`slang: unscoped-enums`](../configuration.md#slang) to `true`.
- Importing experimental modules (such as `slang.neural`) is an error ([SG0362](../../rules/SG0362.md)), matching slangc's default. If you pass `-experimental-feature` to slangc, set [`slang: experimental-features`](../configuration.md#slang) to `true`.
- Generic entry points are an error ([SG0358](../../rules/SG0358.md)), matching slangc without explicit type arguments. If you supply type arguments via slangc's `-specialize` or `-entry main<Foo>`, or Slang's `specialize` API, set [`slang: generic-entry-points`](../configuration.md#slang) to `true`.
- Matching slangc, a variable cannot reference itself in its own initializer (the right-hand `e` in `int e = e;` refers to an outer `e`). A variable declared in a `for` initializer is not in scope outside the loop. `a` in `if (let a = x)` is in scope only in the `then` branch.
- Modules in `import a.b;` (`a/b.slang`) are searched in the file's folder and [`include-paths`](../configuration.md), and their declarations are loaded.
  Missing modules report [CF0021](../../rules/CF0021.md). Built-in modules bundled with slangc (such as `slang.neural`) are not searched on disk.
- Matching slangc, empty struct initializers `{ }`, integer literals widening to 64-bit, and local variables shadowing parameters are not reported.
  Missing return paths ([CF0501](../../rules/CF0501.md)) and vector construction with too few components when including a vector (`float4(v.xy, 1)`) are reported as warnings.
- Implicit narrowing conversions (`float3 t = v;` where `v` is `float4`, or matrix to vector) are errors in slangc unlike HLSL, so they report [CF0410](../../rules/CF0410.md), [CF0401](../../rules/CF0401.md), and [CF0411](../../rules/CF0411.md).
- Duplicate functions ([CF0314](../../rules/CF0314.md)) and functions without a body ([CF0311](../../rules/CF0311.md)) are not checked until generic constraints and linkage specifications are analyzed.

Verified against Slang's test suite (both error and passing tests under `tests/`), Slang examples, SaschaWillems Vulkan examples, and Falcor's Slang shaders: Shaderlyn reports the same errors on the same lines as slangc, and reports no errors on files that slangc accepts.

### What is not detected yet

Among errors reported by slangc, the following are not yet reported:

- Parts of generic and interface type checking: type argument inference, interface requirements, overload resolution, and existential type arguments (type arguments that fail constraints are reported by SG0349).
- Most automatic differentiation checks (`fwd_diff` / `bwd_diff` types, matching derivative function signatures, etc.; loop iteration limits in differentiable functions (SG0350) and differentiation attribute names are reported).
- Errors that depend on compile-time capabilities or dynamic dispatch (`-conformance`). Entry points and stages selected on the command line are checked if declared in `units:`.
- Code generation and optimization stage errors (instructions unsupported by the target, loop unrolling, and so on).
- Visibility across modules split with `implementing` / `__include` within the file being analyzed itself (split imported modules are supported).
- Errors from a statement containing a syntax error to the end of that function (other functions are still checked; when a syntax error occurs outside a function, checks based on missing declarations are stopped, reported with [CF0101](../../rules/CF0101.md)).
- Other individual semantic checks (some overload selection and type mismatch cases).

Out of Slang's error tests (965 files, 2,011 error lines rejected by slangc), Shaderlyn currently reports 1,194 lines on the exact same line as slangc (1,206 lines when comparing with recorded slangc arguments converted to a configuration file via `tools/oracles/compare.mjs --use-args`).

Hover, go to definition, completion, and signature help in the VS Code extension also include functions and structs from `import`ed modules as well as standard library types (such as `CoopVec`).

## Configuration file example

```yaml
version: 1
environment: slang
include-paths:
  - shaders/modules   # Folder searched for imported modules
symbols:
  - name: USE_FOG     # Analyze both branches of #ifdef USE_FOG
```

Set the compilation target with [`slang: target`](../configuration.md#slang) (rules differ for CPU and CUDA, such as allowing resources inside buffers).
Declare configuration axes under `symbols:` just as in GLSL.
If you select entry points with slangc's `-entry` and `-stage` instead of `[shader("...")]`, list `entry` and `stage` in `units:` ([units](../configuration.md#units)).
Templates and samples are in [samples/environments/slang](../../../../samples/environments/slang/).
