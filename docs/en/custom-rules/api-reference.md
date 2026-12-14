# Rule Public API Reference

[日本語](../../custom-rules/api-reference.md) | English

## Requirements for all analyzers

- List every diagnostic you report in `SupportedDiagnostics`. Omitting one raises [TOOL0005](../rules/TOOL0005.md).
- Match the number of placeholders in the message format with the number of arguments you pass. A mismatch raises [TOOL0006](../rules/TOOL0006.md).
- Do not store mutable state on the analyzer. A single instance is shared across all files, and multiple files are analyzed in parallel.
  Create per-file state with [`RegisterAnalysisStartAction`](#analysiscontext).

## Table of contents

- [Analyzers](#analyzers)
- [Registering actions](#registering-actions)
- [Context passed to actions](#context-passed-to-actions)
- [Diagnostics](#diagnostics)
- [Syntax trees](#syntax-trees)
  - [ShaderLab node types](#shaderlab-node-types)
  - [HLSL node types](#hlsl-node-types)
  - [Inspecting syntax details](#inspecting-syntax-details)
- [Semantic model](#semantic-model)
- [Environments](#environments)
- [Testing](#testing)

### Type index

Node types (such as `PassSyntax`) are listed in the [ShaderLab node types](#shaderlab-node-types) and [HLSL node types](#hlsl-node-types) tables.

| Type / member | Section |
| --- | --- |
| [`AnalysisContext`](#analysiscontext) | Registering actions |
| [`AnalysisStartContext`](#analysisstartcontext) | Registering actions |
| [`AnalysisTarget`](#analysistarget) | Semantic model |
| [`AnalyzedProgram`](#analyzedprogram) | Semantic model |
| [`AnalyzerOptions`](#analyzeroptions) | Semantic model |
| [`CallCompatibility`](#callcompatibility-shaderlynsemanticsprograms) | Semantic model |
| [`ConditionalTokenRange`](#conditionaltokenrange-shaderlyncfamilypreprocessing) | Semantic model |
| [`ConditionMap`](#conditionmap-shaderlynsemanticsconditional) | Semantic model |
| [`Diagnostic`](#diagnostic) | Diagnostics |
| [`DiagnosticAnalyzer`](#diagnosticanalyzer-shaderlyncoreanalysis) | Analyzers |
| [`DiagnosticDescriptor`](#diagnosticdescriptor-shaderlyncorediagnostics) | Diagnostics |
| [`DiagnosticSeverity`](#diagnosticseverity) | Diagnostics |
| [`HlslIntrinsics`](#hlslintrinsics-hlsl-intrinsic-functions) | Syntax trees |
| [`HlslTypeClassifier`](#hlsltypeclassifier-classifying-hlsl-type-names) | Syntax trees |
| [`Location`](#location-and-textspan) | Diagnostics |
| [`ResolveCall`](#resolvecall) | Semantic model |
| [`ResolveName`](#resolvename) | Semantic model |
| [`ShaderAnalysisContext`](#shaderanalysiscontext) | Registering actions |
| [`ShaderCompilation`](#shadercompilation-shaderlynsemantics) | Semantic model |
| [`ShaderLiteral`](#shaderliteral-literal-values-and-types) | Syntax trees |
| [`ShaderRuleAnalyzer`](#shaderruleanalyzer-shaderlynsemanticsanalysis) | Analyzers |
| [`ShaderRuleVerifier`](#shaderruleverifier-shaderlyntesting) | Testing |
| [`ShaderSyntaxFacts`](#shadersyntaxfacts-syntax-rules) | Syntax trees |
| [`ShaderTypeSystem`](#shadertypesystem-type-system) | Syntax trees |
| [`SymbolCondition`](#symbolcondition-shaderlyncoresyntax) | Semantic model |
| [`TextSpan`](#location-and-textspan) | Diagnostics |

---

## Analyzers

### `DiagnosticAnalyzer` (`Shaderlyn.Core.Analysis`)

The base class for all rules.

| Member | Description |
| --- | --- |
| `abstract ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics` | Diagnostics that this analyzer can report |
| `abstract void Initialize(AnalysisContext context)` | Registers actions. Called once when the driver is created |

Actions registered in `Initialize` apply to every file analyzed afterward.

### `ShaderRuleAnalyzer` (`Shaderlyn.Semantics.Analysis`)

The base class for analyzers that inspect embedded HLSL nodes.

| Member | Description |
| --- | --- |
| `abstract void InitializeShader(ShaderAnalysisContext context)` | Registers actions for HLSL nodes |
| `virtual ShaderLanguages Languages` | Languages to target. Defaults to `ShaderLanguages.Hlsl` (Unity, plain HLSL, Unreal Engine, custom engines). Can be combined with `Glsl`, `Godot`, `Slang`, `Wgsl`, or `All` ([Cookbook](cookbook.md#languages-and-environments-beyond-unity)) |
| `sealed override void Initialize(...)` | Cannot be overridden |

This base class handles the following automatically:

- Reports nothing when no semantic model is available.
- Walks only user-written code: the shader file itself and headers written and included by the user (such as shared `.hlsl` files).
  It does not walk inside headers from Unity or external packages ([Which nodes are reportable](#which-nodes-are-reportable)).
- **Walks both the default-configuration tree and variant trees where symbols are enabled.**
  Each node is passed with the context of the tree it belongs to (`c.Program`).
  Code whose syntax is identical across configurations but whose types differ (for example, macros switched with `#ifdef`) can be checked with each configuration's types.
- Code at the same location is visited once per `Pass` and configuration (code in `HLSLINCLUDE` appears in each `Pass` tree).
  **Reports with the same rule, span, and arguments are deduplicated to one.** Reports with different messages are all kept.
  If you count or aggregate across visits, deduplicate them yourself.

You can check the condition under which a node exists via `c.Condition` (already intersected with the configuration analyzed for that tree).

---

## Registering actions

### `AnalysisContext`

Namespace: `Shaderlyn.Core.Analysis`. Passed to `Initialize`.

| Method | Description |
| --- | --- |
| `RegisterNodeAction<TNode>(Action<NodeAnalysisContext<TNode>>)` | Runs for each matching node type |
| `RegisterSyntaxTreeAction(Action<SyntaxTreeAnalysisContext>)` | Runs once per file |
| `RegisterAnalysisStartAction(Action<AnalysisStartContext>)` | Creates per-file state |

Specify a [ShaderLab node type](#shaderlab-node-types) for `TNode`.
Specifying a base type fires for all derived types.

No matter how many actions you register, the syntax tree is traversed only once.

### `ShaderAnalysisContext`

Namespace: `Shaderlyn.Semantics.Analysis`. Passed to `InitializeShader`.

| Method | Description |
| --- | --- |
| `RegisterNodeAction<TNode>(Action<ShaderNodeAnalysisContext<TNode>>)` | Runs for each matching node type |
| `RegisterNodeAction<TNode>(Action<ShaderNodeAnalysisContext<TNode>>, NodeActionOptions)` | Runs only for nodes matching the specified options |

Specify an [HLSL node type](#hlsl-node-types) for `TNode`.

#### `NodeActionOptions`

| Property | Description |
| --- | --- |
| `ReachableFromEntryPoints` | Only invoke for nodes inside functions reachable by call chains from an entry point. Nodes outside functions are still invoked as usual. If the tree has no identifiable entry points, all functions are visited |
| `When` | Only invoke for nodes that can exist in the given configuration. `ReportWhen` inside the callback is also intersected with this condition |

`When` accepts either a `SymbolCondition` or a string using `#if` syntax.

```csharp
context.RegisterNodeAction<InvocationExpressionSyntax>(Check, new NodeActionOptions
{
    ReachableFromEntryPoints = true,
    When = "defined(SHADER_API_MOBILE) && !defined(_A) && QUALITY >= 2",
});

// You can also pass a SymbolCondition directly
When = SymbolCondition.Symbol("SHADER_API_MOBILE").And(SymbolCondition.Symbol("_A", isDefined: false)),
```

- Supported string syntax: `defined(X)` / `defined X` / `X`, integer comparisons on valued symbols (`==`, `!=`, `<`, `<=`, `>`, `>=`), `!`, `&&`, `||`, and parentheses.
- Valued symbols (such as `QUALITY`) are interpreted against the unit's declared values (`QUALITY >= 2` expands to `QUALITY == 2 || QUALITY == 3`). A bare `X` means `X != 0`.
- Syntax errors throw `FormatException` at registration time. Comparing a non-valued symbol to an integer throws `FormatException` during analysis (TOOL0001).

### `AnalysisStartContext`

Scoped to a single file. Variables created here live only for the duration of analyzing that file.

| Member | Description |
| --- | --- |
| `Unit` / `Options` / `CancellationToken` | The file being analyzed and current options |
| `RegisterNodeAction<TNode>(...)` | A node action active only for this file |
| `RegisterAnalysisEndAction(Action<AnalysisEndContext>)` | Called after traversal finishes. Report diagnostics from collected data here |

---

## Context passed to actions

Registered actions receive a context object holding the target node and reporting methods.
The exact type depends on the action (`NodeAnalysisContext<TNode>`, `SyntaxTreeAnalysisContext`, `AnalysisEndContext`, or `ShaderNodeAnalysisContext<TNode>`), and all of them share the following members:

| Member | Description |
| --- | --- |
| `Node` | The node being inspected (node actions only) |
| `Unit` | The file being analyzed ([`AnalysisTarget`](#analysistarget)) |
| `Options` | Runtime options ([`AnalyzerOptions`](#analyzeroptions)) |
| `CancellationToken` | Cancellation token |
| `ReportDiagnostic(descriptor, args...)` | Reports a diagnostic spanning the entire node (node actions only) |
| `ReportDiagnostic(descriptor, span, args...)` | Reports a diagnostic on a specific span |
| `ReportDiagnostic(diagnostic)` | Reports a pre-built `Diagnostic` as is |

`ShaderNodeAnalysisContext<TNode>` adds the following members:

| Member | Description |
| --- | --- |
| `Compilation` | Semantic model of the shader ([`ShaderCompilation`](#shadercompilation-shaderlynsemantics)). Never `null` |
| `Program` | The code block this node belongs to ([`AnalyzedProgram`](#analyzedprogram)): either the default-configuration tree or a variant tree. Use `Compilation.GetExpressionTypeBinder(Program)` to resolve types |
| `Condition` | The condition under which this node exists (`SymbolCondition`). Equivalent to `Compilation.GetEffectiveCondition(Node, Program)`. Do not report based on it when `IsUnknown` is true |
| `ReportWhen(when, descriptor, args...)` / `ReportWhen(when, descriptor, span, args...)` | Reports a diagnostic conditioned on a configuration. `{0}` in the message receives the configuration prefix (empty if true in all configurations), and `args` fill `{1}` onward. See below |

#### `ReportWhen`

Reports a configuration-conditional diagnostic by combining conditions in the proper order.

```csharp
// Message format: "{0}Function '{1}' cannot be used."
c.ReportWhen(SymbolCondition.Symbol(keyword), Rule, c.Node.Target.Span, function);
// -> "When _A is defined, Function 'tex2Dlod' cannot be used."
```

1. Reported condition = node condition &times; tree configuration (`GetTreeConfiguration`) &times; `when` &times; `NodeActionOptions.When`.
2. Impossible configurations and configurations that reach `#error` are excluded (`IsPossibleIn`). If nothing remains, nothing is reported.
3. If the condition cannot be tracked (`IsUnknown`), nothing is reported.
4. Reports with the same location and arguments are merged by taking the union of their conditions across passes and configurations, then emitted at the end of analysis.
5. The final condition is simplified for readability (`Simplify`).

If you call `ReportDiagnostic` per tree instead, only the first tree's report survives deduplication at that location, dropping the conditions from other trees.
Always use `ReportWhen` when including the configuration in the diagnostic message.

Analyzers that do not inherit from `ShaderRuleAnalyzer` can do the same thing with `ConditionalReports` (`Shaderlyn.Semantics.Analysis`).
Collect entries with `Add(program, node, when, descriptor, location, args...)` and materialize diagnostics with `Build()`.
When message arguments depend on the combined condition, use `Add(program, node, when, descriptor, location, key, condition => [...])` (`key` holds the non-condition arguments used to group matching reports).
For reports inside a merged-branch tree that talk about configurations outside that tree's configuration (such as "type differs in this configuration"), pass `withTreeConfiguration: false` to omit intersecting with the tree configuration.

---

## Diagnostics

### `DiagnosticDescriptor` (`Shaderlyn.Core.Diagnostics`)

```csharp
new DiagnosticDescriptor(
    id: "MY0001",
    title: "Short title",
    messageFormat: "'{0}' cannot be used.",
    category: "Usage",
    defaultSeverity: DiagnosticSeverity.Warning,
    description: "Why this is a problem and how to fix it.",
    helpLinkUri: "https://example.com/MY0001");
```

| Parameter | Description |
| --- | --- |
| `id` | Uppercase letter prefix + 4 digits. Any other format throws an exception |
| `title` | Short summary used in listings |
| `messageFormat` | `string.Format` template |
| `category` | `Correctness`, `Usage`, `Naming`, and so on |
| `defaultSeverity` | `Info`, `Warning`, or `Error`. `None` is not allowed |
| `description` | Explanation for users who receive the diagnostic |
| `helpLinkUri` | URL to detailed documentation |

| Property | Description |
| --- | --- |
| `IdPrefix` | Alphabetic prefix of the ID |
| `RequiredMessageArgumentCount` | Number of arguments required by `messageFormat`. Escaped `{{` is not counted |

### `DiagnosticSeverity`

Values: `None`, `Info`, `Warning`, `Error`.
`None` means disabled and is used to turn off rules in configuration files.

### `Diagnostic`

| Member | Description |
| --- | --- |
| `Id` / `Descriptor` / `Severity` / `Location` | Core properties |
| `GetMessage()` | Final formatted message with arguments substituted |
| `MessageArgumentCount` | Number of arguments supplied |
| `WithSuggestedReplacement(text)` | Attaches a single replacement candidate that editors can apply in one step |
| `WithFix(fix)` / `Fixes` | Attaches or reads structured fixes (`DiagnosticFix`). Can edit spans outside the diagnostic location |
| `WithSeverity(...)` / `WithLocation(...)` | Returns a copy with the specified property replaced |

You can also construct diagnostics with `Diagnostic.Create(descriptor, location, args...)`.

### `DiagnosticFix` and `TextReplacement`

Represents a single fix for a diagnostic. Editors present these as code actions (quick fixes).

| Member | Description |
| --- | --- |
| `Title` | Action label shown in the editor menu (such as "Add static") |
| `Replacements` | Sequence of `TextReplacement(span, newText)` edits. Spans must be in the same file as the diagnostic and must not overlap |
| `IsPreferred` | Whether editors may treat this as the preferred fix. Only set to `true` when applying the fix eliminates the diagnostic without changing the author's intended meaning |
| `DiagnosticFix.Insert(title, position, text)` / `DiagnosticFix.Replace(title, span, text)` | Creates a single-edit fix |

```csharp
context.ReportDiagnostic(
    Diagnostic.Create(MyRules.MissingStatic, location, name)
        .WithFix(DiagnosticFix.Insert("Add static", constToken.Span.Start, "static ")));
```

Tokens originating from macro expansion (`IsFromMacroExpansion`) point to either the macro invocation or the macro definition. Rewriting those spans can break unrelated code, so do not attach fixes to them.

### `Location` and `TextSpan`

Create locations with `Location.Create(sourceText, span)`.
Read line and column positions from `Location.LineSpan`.

`TextSpan.Contains(position)` excludes the end position; `TextSpan.IntersectsWith(position)` includes it.
Use `IntersectsWith` when the position immediately after a word should still count as being on that word (for example, editor cursor positions).

---

## Syntax trees

### Common (`Shaderlyn.Core.Syntax`)

Members common to every `SyntaxNode`:

| Member | Description |
| --- | --- |
| `Span` | Character span in the file |
| `Parent` | Parent node, or `null` at the root |
| `ChildNodes()` | Direct child nodes |
| `DescendantNodesAndSelf()` | This node and all of its descendants |

HLSL nodes also have `Source`, returning the source text of the file the node came from.
For nodes inside an included header, `Source` is that header's text.

You can inspect which node types appear where using `--inspect`:

```bash
shaderlyn Assets/Shaders/Lit.shader --unity-project . --inspect tree.html
```

### ShaderLab node types

Namespace: `Shaderlyn.ShaderLab.Syntax`. All types derive from `ShaderLabSyntaxNode`.

Direct subclasses of `ShaderLabSyntaxNode`:

| Type | Represents |
| --- | --- |
| `ShaderLabCompilationUnitSyntax` | Root of the file |
| `ShaderDeclarationSyntax` | `Shader "Name" { ... }` |
| `BlockSyntax` | `{ ... }` |
| `PropertyDeclarationSyntax` | One entry inside `Properties` |
| `PropertyTypeSyntax` | Property type, such as `2D` or `Range(0, 1)` |
| `PropertyAttributeSyntax` | Property attribute such as `[HDR]` |
| `TagSyntax` | One tag entry such as `"RenderType" = "Opaque"` |
| `ShaderLabStatementSyntax` | Base class for items inside a block (abstract) |
| `CommandArgumentSyntax` | Base class for command arguments (abstract) |
| `PropertyDefaultValueSyntax` | Base class for property default values (abstract) |

Subclasses of `ShaderLabStatementSyntax`:

| Type | Represents |
| --- | --- |
| `SubShaderSyntax` | `SubShader { ... }` |
| `PassSyntax` | `Pass { ... }` |
| `CategorySyntax` | `Category { ... }` |
| `PropertiesBlockSyntax` | `Properties { ... }` |
| `TagsBlockSyntax` | `Tags { ... }` |
| `StencilBlockSyntax` | `Stencil { ... }` |
| `CommandSyntax` | Commands such as `Cull Back` |
| `GrabPassSyntax` | `GrabPass { ... }` |
| `ProgramBlockSyntax` | `HLSLPROGRAM` / `CGPROGRAM` / `HLSLINCLUDE` block |
| `SkippedTokensSyntax` | Tokens skipped by the parser |

Subclasses of `CommandArgumentSyntax`:

| Type | Represents |
| --- | --- |
| `LiteralArgumentSyntax` | Literal value such as `Back` |
| `PropertyReferenceArgumentSyntax` | Property reference such as `[_Cull]` |
| `ArgumentSeparatorSyntax` | Separator between arguments |

Subclasses of `PropertyDefaultValueSyntax`:

| Type | Represents |
| --- | --- |
| `ScalarDefaultValueSyntax` | Numeric value such as `0.5` |
| `VectorDefaultValueSyntax` | Vector value such as `(1, 1, 1, 1)` |
| `TextureDefaultValueSyntax` | Texture value such as `"white" {}` |

### HLSL node types

Namespace: `Shaderlyn.CFamily.Syntax` (nodes shared across C-family languages). HLSL-only nodes (`ConstantBufferDeclarationSyntax` and `NamespaceDeclarationSyntax`) are in `Shaderlyn.Hlsl.Syntax`. All types derive from `ShaderSyntaxNode`.

Direct subclasses of `ShaderSyntaxNode`:

| Type | Represents |
| --- | --- |
| `CompilationUnitSyntax` | Root of a code block |
| `TypeSyntax` | Type reference: `Name`, `ModifierTokens`, `TemplateArguments`. Type-side array ranks (such as GLSL `vec4[3] x`) are in `ArrayRanks` |
| `ParameterSyntax` | Function parameter |
| `VariableDeclaratorSyntax` | Name and initializer of one declared variable |
| `SemanticSyntax` | Semantic such as `: SV_Target` |
| `AttributeSyntax` | Attributes such as `[loop]` or `[branch]` |
| `DeclarationSyntax` | Base class for declarations (abstract) |
| `ExpressionSyntax` | Base class for expressions (abstract) |
| `StatementSyntax` | Base class for statements (abstract) |

Subclasses of `DeclarationSyntax`:

| Type | Represents |
| --- | --- |
| `FunctionDeclarationSyntax` | Function: `Name`, `ReturnType`, `Parameters`, `Body`, `IsDefinition`. Operator overloads (HLSL 2021) have `IsOperator == true` and `Name` like `operator+`. Explicit specialization type arguments are in `SpecializationTokens` |
| `VariableDeclarationSyntax` | Variable or uniform: `Type`, `Variables` |
| `StructDeclarationSyntax` | Struct: `Name`, `Members`, `Fields`. Inheritance (HLSL 2021 `struct D : B`) exposes `BaseType` and `BaseTypeName`. HLSL 2021 `class` and `interface` also use this node (distinguished by `Keyword`). Explicit specialization type arguments are in `SpecializationTokens`. For GLSL interface blocks with an instance name, `Name` includes the qualifier (such as `in block`, via `NameOverride`) |
| `ConstantBufferDeclarationSyntax` | `cbuffer`. Expansions of `CBUFFER_START` also produce this node |
| `NamespaceDeclarationSyntax` | `namespace X { ... }` |
| `EnumDeclarationSyntax` | `enum` / `enum class` (HLSL 2021): `Name`, `IsScoped`, `Members` (`EnumMemberSyntax` with `Name` and `Value`) |
| `TemplateDeclarationSyntax` | `template<typename T>` (HLSL 2021): `ParameterNames` (`T`) and `Declaration` (the following function or struct). Explicit specializations (`template<>`) have empty `ParameterNames` |
| `TypedefDeclarationSyntax` | `typedef` |
| `IncompleteDeclarationSyntax` | Tokens that could not be parsed as a complete declaration |

Subclasses of `ExpressionSyntax`:

| Type | Represents |
| --- | --- |
| `InvocationExpressionSyntax` | Call expression: `Target`, `Arguments`. Calls with explicit type arguments (HLSL 2021 `Twice<float4>(x)`) set `HasTypeArguments` and `TypeArgumentTokens` |
| `IdentifierExpressionSyntax` | Name reference: `Name` |
| `GenericNameExpressionSyntax` | Generic type name with type arguments (the left side of `::` in HLSL 2021 `TVec<float, 2>::Const(1.0)`): `Name`, `TypeArguments`. Does not evaluate to a value type |
| `MemberAccessExpressionSyntax` | `a.b` |
| `ElementAccessExpressionSyntax` | `a[i]` |
| `LiteralExpressionSyntax` | Literal |
| `BinaryExpressionSyntax` | `a + b` |
| `AssignmentExpressionSyntax` | `a = b`, `a += b` |
| `PrefixUnaryExpressionSyntax` | `-a`, `++a` |
| `PostfixUnaryExpressionSyntax` | `a++` |
| `ConditionalExpressionSyntax` | `a ? b : c` |
| `CastExpressionSyntax` | `(float)a` |
| `ParenthesizedExpressionSyntax` | `( a )` |
| `InitializerListExpressionSyntax` | `{ 1, 2 }` |
| `ArrayTypeExpressionSyntax` | Array type written as an expression (the target of a GLSL array constructor such as `float[](0.1, 0.2)`): `ElementType`, `ArrayRanks`. Never appears in HLSL trees |
| `ConditionDeclarationExpressionSyntax` | Variable declaration inside a `while` or `for` condition (such as GLSL `while (bool b = x < 45)`): `Declaration`. Never appears in HLSL trees |
| `IncompleteExpressionSyntax` | Tokens that could not be parsed as a complete expression |

Subclasses of `StatementSyntax`:

| Type | Represents |
| --- | --- |
| `BlockStatementSyntax` | `{ ... }` |
| `ExpressionStatementSyntax` | Expression statement |
| `LocalDeclarationStatementSyntax` | Local variable declaration |
| `IfStatementSyntax` | `if` |
| `ForStatementSyntax` | `for` |
| `WhileStatementSyntax` | `while` |
| `DoWhileStatementSyntax` | `do ... while` |
| `SwitchStatementSyntax` | `switch` |
| `SwitchLabelStatementSyntax` | `case` / `default` |
| `ReturnStatementSyntax` | `return` |
| `JumpStatementSyntax` | `break` / `continue` / `discard` |
| `EmptyStatementSyntax` | Empty `;` statement |
| `IncompleteStatementSyntax` | Tokens that could not be parsed as a complete statement |

### Inspecting syntax details

#### `ShaderLiteral`: Literal values and types

Namespace: `Shaderlyn.CFamily.Syntax`. Parses hexadecimal, octal, and suffixed literals accurately.

| Member | Description |
| --- | --- |
| `GetTypeName(token)` | `int`, `uint`, `float`, `half`, or `double` |
| `TryGetInt64(token, out value)` | Integer value |
| `TryGetDouble(token, out value)` | Numeric value. Use this for threshold comparisons |
| `GetKind(token)` | `Decimal`, `Hexadecimal`, `Octal`, `Floating`, or `None` |
| `GetDigits(token)` | Text without suffixes |

```csharp
if (ShaderLiteral.TryGetInt64(literal.Token, out long index)) { ... }
```

#### `ShaderSyntaxFacts`: Syntax rules

Namespace: `Shaderlyn.CFamily.Syntax`.

| Member | Description |
| --- | --- |
| `TryGetArrayLength(rankTokens, out length)` | Total element count represented by bracket ranks (product for multidimensional arrays) |
| `IsAssignmentOperator(kind)` / `IsCompoundAssignment(kind)` | Whether an operator token is an assignment or compound assignment |
| `GetCompoundAssignmentOperand(kind)` | Underlying operator of a compound assignment (for example, `%` for `%=`) |
| `GetKeyword(statement)` | Leading keyword token of the statement |

Array lengths can also be read directly from declarators and parameters:

```csharp
if (variable.TryGetArrayLength(out int length)) { ... }   // VariableDeclaratorSyntax
if (parameter.TryGetArrayLength(out int length)) { ... }  // ParameterSyntax
```

#### `ShaderTypeSystem`: Type system

Namespace: `Shaderlyn.Semantics.Symbols`. Represents the type system (types and built-in functions) of the analyzed language, available via `compilation.TypeSystem`.
**For language-agnostic rules, query type names, conversions, and built-ins through this API.** Both HLSL `float3` and GLSL `vec3` normalize to the same representation (a 3-component `float` vector).

| Member | Description |
| --- | --- |
| `Classify(typeName)` | Classifies into `ShaderTypeClass` |
| `TryDescribeNumeric(typeName, out shape)` | Decomposes into base name, rows, and columns (`ShaderNumericShape`) |
| `Compose(shape)` / `ComposeNumeric(baseName, components)` | Inverse of decomposition; builds the language's type name |
| `IsConvertible(valueType, targetType, exact)` / `IsTruncating(...)` | Checks implicit convertibility using the same logic as built-in rules |
| `IsKnownFunction(name, tree)` / `IsKnownConstant(name)` | Checks whether a name is a built-in function or constant. Language version (compiler and HLSL version for HLSL) is taken from the tree |
| `IsTextureSamplingFunction(name)` / `GetTextureMethodReturnType(name)` | Whether a function/method samples a texture, and its return type |
| `ComponentNameSets` | Vector component name sets (for HLSL, `xyzw` and `rgba`) |

```csharp
// float4x4 -> BaseName "float", Rows 4, Columns 4
compilation.TypeSystem.TryDescribeNumeric(type.Name, out ShaderNumericShape shape);
```

`HlslTypeClassifier`, `HlslConversion`, and `HlslIntrinsics` below expose the HLSL tables directly.
Use them in rules that inspect HLSL-specific rules (such as constant buffer packing).

#### `HlslTypeClassifier`: Classifying HLSL type names

Namespace: `Shaderlyn.Semantics.Symbols`.

| Member | Description |
| --- | --- |
| `Classify(typeName)` | Classifies into `ShaderTypeClass` |
| `TryDescribeNumeric(typeName, out shape)` | Decomposes into base name, rows, and columns |
| `Compose(shape)` / `ComposeNumeric(baseName, components)` | Inverse of decomposition |
| `GetWiderBaseName(left, right)` | Wider of two numeric base types |

```csharp
// float4x4 -> BaseName "float", Rows 4, Columns 4
HlslTypeClassifier.TryDescribeNumeric(type.Name, out ShaderNumericShape shape);
```

`HlslConversion.IsConvertible(valueType, targetType, exact)` answers whether an implicit conversion is allowed using the same logic as built-in rules.

#### `HlslIntrinsics`: HLSL intrinsic functions

Namespace: `Shaderlyn.Semantics.Symbols`.

| Member | Description |
| --- | --- |
| `IsKnownFunction(name)` | Whether the name is an HLSL intrinsic function |
| `IsTextureSamplingFunction(name)` | Whether the name is a texture sampling function or method |
| `GetTextureMethodReturnType(name)` | Return type of texture methods such as `Sample` |

---

## Semantic model

### `AnalysisTarget`

Namespace: `Shaderlyn.Core.Analysis`. Represents a single file being analyzed.

| Member | Description |
| --- | --- |
| `Text` | Source text of the target file |
| `Root` | Root of the syntax tree, or `null` if parsing did not succeed |
| `FilePath` | Path to the target file |
| `GetModel<TModel>()` | Returns the attached model of the given type, or `null` if unavailable |

### `ShaderCompilation` (`Shaderlyn.Semantics`)

The semantic model for a single shader, obtained via `GetModel<ShaderCompilation>()`.

| Member | Description |
| --- | --- |
| `Programs` | Analysis results per code block |
| `SymbolVariants` | Analysis results for configurations with individual symbols enabled |
| `TryGetUniform(name, out _)` | Looks up a uniform by name |
| `HasCompleteDependencies` | Whether all `#include` directives were resolved |
| `MayLackOverloadsOf(name)` | Whether unresolved includes might declare overloads of `name` |
| `AppearsOutsideAnalyzedCode(name)` | Whether `name` appears in a region not analyzed in any configuration or inside a macro body (across the whole shader) |
| `AppearsOutsideAnalyzedCode(name, program)` | Same check scoped to a single code block (Pass or kernel). **Use this overload for per-Pass checks** so skipping analysis in another Pass does not suppress checks in this Pass |
| `UnanalyzedIdentifiers` | Names appearing in regions that were not analyzed in any configuration |
| `AllDeclaredNames` | Names of all variables, parameters, functions, structs, and constant buffers declared across all trees (including included headers) |
| `LocalOnlyDeclaredNames` | Subset of names declared only as local variables or parameters. Because visibility depends on scope, verify with `ResolveName` |
| `HeaderDeclaredNames` | Subset of names declared in included headers. Declarations written in the current file differ per Pass, so group those by `AnalyzedProgram.BlockKey` |
| `EnumerateRuleNodes()` | **Use this to walk nodes for inspection.** Yields user-written nodes across both the default tree and variant trees paired with their owning `AnalyzedProgram` |
| `EnumerateRuleDeclarations()` | Same, yielding top-level declarations paired with their owning `AnalyzedProgram` |
| `GetEffectiveCondition(node, program)` | Condition under which `node` exists, intersected with the configuration analyzed for `program` |
| `TryEnumerateConfigurations(nodes, program, out configurations)` | Valid combinations of symbols referenced in the nodes' conditions and which nodes exist in each. **Counting and summing rules must count per configuration with this method** ([Count per configuration in counting rules](#count-per-configuration-in-counting-rules)) |
| `GetTreeConfiguration(program)` | The portion of the configuration represented by `program` that is not captured by per-node presence conditions (for the default tree, that none of the variant symbols are enabled). **Rules that intersect conditions across multiple trees must multiply node conditions by this**, or they will draw conclusions about combinations no tree analyzed |
| `GetHeaderDeclaredNames(block)` | Names declared in headers included by that code block (Pass or kernel), excluding headers included only by other Passes |
| `EnumerateOwnNodes(program)` | Yields nodes for presenting a single unified tree, attaching variant-only nodes under the default tree. Do not use for rule checks |
| `Language` | Analyzed language (`ShaderLanguages`). Use when a multi-language rule branches on language |
| `IsReportable(node)` | **Whether it is valid to report on this node (use this)** |
| `IsReportable(token)` | Whether it is valid to report on this token. Use when reporting on part of a node |
| `IsUserFile(path)` | Whether `path` is a user file (this file or a header written and included by the user) |
| `IsWrittenHere(node)` | Whether `node` is written directly in this file. Intended for editor operations, not for diagnostic reportability |
| `IsFromOwnMacro(node)` | Whether `node` originated from the body of a macro defined in a user file |
| `CodeTokens` | Pre-macro-expansion tokens of this file |
| `UserIncludeCodeTokens` | Pre-macro-expansion tokens of user-written included headers (locations point into those headers) |
| `GetConditionMap()` | Map of which symbol configurations each node exists in |
| `ResolveCall(invocation, program)` | Resolves which function declaration a call invokes |
| `GetFunctionDeclarations(name)` | All function declarations with the given name |
| `HasFunctionDeclarations` | Whether at least one function declaration exists |
| `GetExpressionTypeBinder(program)` | Returns the `ExpressionTypeBinder` for evaluating expression types |
| `Environment` | The environment (`IShaderEnvironment`) that created this model ([Environments](#environments)) |
| `Source` | Environment-specific parsed source info (for Unity, the ShaderLab syntax tree) |

Unity-specific data (`Properties`, the ShaderLab tree, render pipeline profile, standalone flag) is retrieved via `compilation.GetUnity()` (`UnityShaderModel` in `Shaderlyn.Unity`). It returns `null` for models created in non-Unity environments.

| `UnityShaderModel` member | Description |
| --- | --- |
| `Properties` | Declarations in the `Properties` block |
| `Tree` | ShaderLab syntax tree |
| `Profile` | Render pipeline profile |
| `IsStandaloneHlsl` | Whether this is a standalone file such as `.compute` |
| `IsReferencedFromShaderLab(name)` | Whether the name is referenced from ShaderLab |

#### Which nodes are reportable

**Always check `IsReportable(node)` before reporting a diagnostic.** Reporting issues inside Unity or external package headers, or inside code generated by their macros, produces diagnostics the user cannot fix.

```csharp
if (!context.Compilation.IsReportable(node))
{
    return;
}
```

`IsReportable` allows the following two cases. A "user file" is either the file being analyzed or a header written and included by the user (such as a shared `.hlsl` file), as determined by `IsUserFile`.
In the CLI and language server, everything except Unity and external package headers (files under `Library` or bundled with the Unity Editor) is treated as a user file.

| Allowed | Diagnostic location |
| --- | --- |
| Code written directly in a user file | That code's location (points into the header if it is in a header) |
| Code originating from the body of a macro defined in a user file (`IsFromOwnMacro`) | **The macro body's location** |

The first category also includes:

- **Code written in macro arguments.** In `SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv)` or `HEADER_ID(uv.z)`, `uv` and `uv.z` were written by the user at the call site, so diagnostics point to the argument span (`ShaderSyntaxToken.MacroArgumentSpan`).
- **Nodes whose leading token comes from a header macro.** In `fixed4 frag(v2f i) : SV_Target { ... }`, `fixed4` expands from a macro in `HLSLSupport.cginc`, while `frag` and the rest are written by the user.

Parts generated by a header macro's body are excluded, even when they wrap user arguments.
Examples include the parentheses generated by `#define HEADER_ID(x) (x)` and the `.instanceID` generated by `UNITY_SETUP_INSTANCE_ID(v)` in `v.instanceID`.
If your rule reports on only part of a node (such as a member name token), check `IsReportable(token)` on that part as well.

**Code in user headers is visited in the context of the shader that includes it.**
`ShaderRuleAnalyzer`'s `ReportDiagnostic(descriptor, span, ...)` attaches the span to the node's own source file, so header nodes automatically point into the header.
In a rule inheriting directly from `DiagnosticAnalyzer`, passing only a `TextSpan` attaches it to the file currently being analyzed.
When reporting on a header node from a `DiagnosticAnalyzer`, pass the full location via `Diagnostic.Create(descriptor, node.GetLocation(), ...)`.
`IsWrittenHere` is meant for editor features (hover, go to definition) and excludes user headers; do not use it to decide reportability.

For the second category, `node.GetLocation()` automatically points to the macro body, so rules need no special handling.
No matter how many times the macro is invoked, diagnostics merge onto that single location in the macro body:

```hlsl
#define HELPER_DECL half4 helper() { return undeclared; }
                                  // ^^^^^^^^^^ Reported here
HELPER_DECL
```

Tokens passed as macro arguments are not marked as coming from the macro body because they were written at the call site.

#### Walking nodes for analysis

**Use `EnumerateRuleNodes()` when walking nodes for inspection.**
It traverses both the default-configuration tree and variant trees in their respective contexts, just like built-in rules:

```csharp
HashSet<(string FilePath, int Start)> reported = [];

foreach ((ShaderSyntaxNode node, AnalyzedProgram program) in compilation.EnumerateRuleNodes())
{
    if (node is not InvocationExpressionSyntax invocation || !compilation.IsReportable(invocation))
    {
        continue;
    }

    // Resolve types from the node's owning tree so configuration-dependent types are accurate.
    ExpressionTypeBinder binder = compilation.GetExpressionTypeBinder(program);

    // Effective condition already includes the configuration analyzed for this tree.
    SymbolCondition present = compilation.GetEffectiveCondition(invocation, program);

    // The same location appears once per Pass and configuration, so deduplicate by file and position.
    // Because user headers are walked too, position alone could collide across files.
    ...
}
```

Among merged branches, code requiring a symbol that is not enabled in the current tree is only visited in the variant tree where that symbol is enabled (when such a variant tree exists).
Because declarations in the default tree are expanded with the default configuration's macros, a variable `CTYPE color` switched by `#if !defined(ENABLE_ALPHA)` has type `float3` in the default tree, while `color.w` inside `#ifdef ENABLE_ALPHA` is checked as `float4` in the tree where `ENABLE_ALPHA` is enabled.

`EnumerateOwnNodes(program)` yields variant-only nodes as children of the default tree.
Because that would evaluate types in a configuration the node does not belong to, do not use it for rule checks.

**An unconditional node inside a variant tree does not mean "in every configuration."**
It only means unconditional within the configuration where that variant's symbol is enabled.
With mutually exclusive symbols like `#pragma multi_compile_fragment _ _A _B`, an `#ifndef _B` block appears unconditionally inside the `_A` tree.
`GetEffectiveCondition` accounts for this by intersecting with the tree's `AnalyzedCondition`.

#### Count per configuration in counting rules

A tree with merged branches contains nodes that never coexist at compile time.
If `#ifdef _A` and `#else` each contain one texture sample, the tree holds two sample nodes, even though every configuration performs only one.
**Rules that count or sum nodes (call budgets, statement counts, size limits) must never count raw tree nodes directly.**
Use `TryEnumerateConfigurations` to filter nodes per valid configuration and compare the maximum against your limit:

```csharp
List<StatementSyntax> statements = [.. body.DescendantNodesAndSelf().OfType<StatementSyntax>()];

// Skip counting if any node has an unknown condition or there are too many symbols (exceeds MaxConfigurationSymbols).
if (!compilation.TryEnumerateConfigurations(statements, program, out var configurations) || configurations.IsEmpty)
{
    return;
}

int count = configurations.Max(configuration => statements.Count(configuration.Contains));
```

Impossible combinations (such as enabling two symbols from the same `#pragma` line simultaneously) are automatically excluded.
`SampleBudgetAnalyzer`, `FunctionLengthLimitAnalyzer`, and `ConstantBufferSizeLimitAnalyzer` in the cookbook follow this pattern.

#### Notes on drawing per-configuration conclusions

Rules that **report specific configurations** (such as "declaration is missing in configuration X" or "does not return in configuration X") must follow two precautions:

- **Node presence conditions are relative to the default tree.** Inside a variant tree with symbols enabled (including multi-symbol variants), a node actually present in that tree may carry a condition that does not match. Perform per-configuration analysis on the default tree, and treat each variant tree as a single configuration (built-in rules CF0310, CF0401-0342, and CF0501 follow this pattern).
- **Intersect with the tree's configuration (`GetTreeConfiguration(program)`).** The default tree's `AnalyzedCondition` is `Always`, even though it actually represents the configuration where all variant symbols are disabled. Without intersecting, you may report conclusions for combinations that no tree analyzed.

| `AnalyzedProgram` member | Description |
| --- | --- |
| `EnabledSymbols` | Symbols enabled in this tree |
| `AnalyzedCondition` | Those enabled symbols as a `SymbolCondition` (`Always` for the default configuration) |
| `BlockKey` | Key identifying independently compiled code blocks (Passes, compute shader kernels). The default configuration and its variants share the same key. Group by this key when collecting and matching declarations |

Evaluate expression types through the binder returned by `GetExpressionTypeBinder(program)`.
Constructing `ExpressionTypeBinder` directly with `new` re-collects declarations and struct fields every time.

| `ExpressionTypeBinder` member | Description |
| --- | --- |
| `GetEvaluatorFor(node)` | Returns an `ExpressionTypeEvaluator` scoped to the function enclosing `node` |
| `CountComponents(expression)` | Number of numeric components in the expression (for example, `3` for `float3`), or `null` if unknown |
| `ResolveName(identifier)` | Declaration that `identifier` refers to at that location (see [`ResolveName`](#resolvename) below) |

Name lookup walks outward through enclosing brace blocks from the identifier's location.
Even within the same function, redeclaring a name inside an inner block treats the inner and outer variables as distinct.
Outside functions, lookup checks uniforms first, then `static` / `groupshared` variables.

### `ResolveName`

Determines which variable declaration an identifier refers to at its location, using the same resolution as type evaluation.
Searching declarations by name alone can confuse it with a local variable of the same name in another function.

```csharp
if (c.Node is IdentifierExpressionSyntax identifier)
{
    NameResolution resolution = c.Compilation.GetExpressionTypeBinder(c.Program).ResolveName(identifier);

    if (resolution.Kind == DeclaredNameKind.Global && resolution.TryGetArrayLength(out int length))
    {
        // Global array where all candidate declarations agree on the length
    }
}
```

| `NameResolution.Kind` | Description |
| --- | --- |
| `Local` | Local variable or parameter inside a function |
| `Global` | Variable outside functions (uniform, `static` / `groupshared`, constant buffer member) |
| `NotFound` | No declaration found (including names only declared in another configuration) |
| `Undecidable` | Cannot be determined. Do not report based on this |

`Candidates` holds the matching declarations (`DeclaredName`); there may be multiple if different configurations resolve to different declarations.
Each `DeclaredName` exposes `Declarator`, `Type`, and the `Condition` under which it is visible at that point.
Resolution returns `Undecidable` when:

- The function contains an unbraced declaration with ambiguous scope, such as `if (x) float a;`.
- A preceding statement contains nested unbraced `for` loops whose initializers declare the same name (`for (...) for (int j = 0; ...) ...;` followed by `j`), which triggers an internal compiler error in fxc.

Variables declared in a `for` initializer remain visible after the loop within the enclosing braces (matching Unity's compiler behavior).

### `ResolveCall`

Determines which function declaration an invocation calls.
When functions are overloaded, the name alone does not determine the callee.
`ResolveCall` filters candidates by presence condition and selects one using the argument types.

```csharp
OverloadResolution resolution = c.Compilation.ResolveCall(c.Node, c.Program);

if (resolution.IsResolved)
{
    // resolution.Declaration     ... resolved function declaration
    // resolution.ParameterTypes  ... its parameter type names
}
```

| Member | Description |
| --- | --- |
| `Status` | Resolution outcome (see table below) |
| `Declaration` | Resolved function declaration, or `null` if unresolved |
| `ParameterTypes` | Parameter type names of the resolved declaration |
| `Candidates` | Candidates filtered by name and presence condition |
| `ArgumentTypes` | Argument types (`null` for unknown arguments) |
| `IsResolved` | Whether a single declaration was resolved |

| `Status` | Meaning |
| --- | --- |
| `Resolved` | A single declaration matched |
| `Intrinsic` | Built-in intrinsic function (no user declaration) |
| `NotDeclared` | No declaration with that name exists in this configuration |
| `ArgumentCountMismatch` | No declaration accepts this number of arguments |
| `NoMatch` | Argument count matches, but no declaration accepts these argument types |
| `Ambiguous` | Multiple declarations match with no clear winner |
| `Unknown` | Cannot be determined |

This is an approximation of HLSL overload resolution.
While real compilers rank candidates by conversion cost, Shaderlyn picks the compatible candidate with the most exact parameter-type matches and returns `Ambiguous` on a tie.

Member calls of the form `obj.Method(...)` are not resolved against function declarations because methods are not declared as free functions.
Texture methods (such as `Sample`) return `Intrinsic`; other member calls return `Unknown`.

### `EnumerateCallees`

Enumerates functions transitively called from a function. Recursion and depth limits are handled by the API.

```csharp
foreach (CalledFunction callee in c.Compilation.EnumerateCallees(c.Node, c.Program, maxDepth: 8))
{
    // callee.Function ... called function declaration
    // callee.Call     ... invocation site calling it
    // callee.When     ... condition to reach it (product of call-site and declaration conditions)
    // callee.Depth    ... call depth (1 for direct calls)
}
```

- Each function is yielded only once, at the shallowest depth where it is first reached.
- If an overloaded call does not resolve uniquely, all candidates are traversed. Intrinsics and calls with no declaration are skipped.
- `When` is not intersected with the tree configuration. Use `ReportWhen` when reporting diagnostics.

### `TryGetIdentifierUndeclaredCondition`

Checks whether there is a configuration in which the global variable referenced by an identifier is undeclared, and returns that configuration if so. Uses the same logic as built-in rule CF0315.

```csharp
if (c.Compilation.TryGetIdentifierUndeclaredCondition(c.Node, c.Program, out SymbolCondition undeclared))
{
    // undeclared ... configuration where the identifier is used without a declaration (Always if never declared)
}
```

- Applies only to global variables (including constant buffer members). Returns `false` for local variables, parameters, and names never declared as globals in any tree (which fall under CF0310).
- Compares the usage condition (location condition &times; tree configuration) against the declaration condition (union of same-named declarations in that tree), excluding impossible configurations and configurations reaching `#error`.
- Returns `false` when conditions cannot be tracked, when the name appears in code unanalyzed in every configuration, or when dependencies are incomplete.

### `GetTypesByConfiguration`

A method on `ExpressionTypeBinder` (`Compilation.GetExpressionTypeBinder(Program)`) that evaluates an expression's type per configuration.

```csharp
foreach (ConditionalType type in binder.GetTypesByConfiguration(expression))
{
    // type.When ... configuration, type.Type ... type in that configuration
}
// For color in `#ifdef _A float3 color; #else float4 color; #endif`: (_A, float3) and (!_A, float4)
```

`Evaluate` returns `null` (unknown) when a name's type splits across configurations. Configurations with unknown types are omitted from the results. `When` is not intersected with the tree configuration.

### `CallCompatibility` (`Shaderlyn.Semantics.Programs`)

Helpers to check call-to-declaration compatibility manually.
`ResolveCall` and built-in rules (CF0401-CF0403) use the same checks.

| Member | Description |
| --- | --- |
| `AcceptsArgumentCount(parameters, count)` | Whether the argument count fits the parameter list (parameters with defaults may be omitted) |
| `IsWriteback(parameter)` | Whether a parameter is `out` or `inout` |
| `IsWritebackModifier(modifier)` | Whether a modifier token is `out` or `inout` |
| `IsAssignable(expression)` | Whether an expression can receive a writeback (`false` for literals, arithmetic results, and so on) |
| `IsPresentWith(conditions, declaration, call)` | Whether `declaration` can coexist with `call` in some configuration (returns `true` if conditions are unknown) |

### `ConditionMap` (`Shaderlyn.Semantics.Conditional`)

Returned by `GetConditionMap()`. Indexes which symbol configurations each syntax node exists in.
Members written inside `#ifdef _NORMALMAP` are not stripped from the tree; they appear in the tree annotated as "exists only when `_NORMALMAP` is defined."

| Member | Description |
| --- | --- |
| `IsAlwaysPresent(node)` | Whether the node exists in every configuration (equivalent to `GetCondition(node).IsAlways`) |
| `GetCondition(node)` | Condition under which the node exists (`SymbolCondition`). Nested conditions are intersected |
| `IsPossible(condition)` | Whether any valid configuration satisfies `condition`, accounting for mutual exclusion on the same `#pragma` line and non-`_` `multi_compile` lines where one symbol is always enabled |
| `EnumerateConditional()` | Enumerates all nodes with non-trivial conditions |
| `UnmergedLocations` | Locations whose conditions could not be tracked (reported as `CF0103`) |
| `IsComplete` | Whether all conditions were tracked without any unmerged locations |

**When an error occurs only in specific configurations, include the configuration in the diagnostic.** Built-in rules follow this convention.
Every symbol configuration represents code that will eventually be compiled, so an error occurring in even one configuration is a real bug that would otherwise surface only when that symbol is enabled.

Express the check with condition algebra. For example, "is there a configuration where a called function has no definition?" (CF0311) checks whether `callCondition && !definedCondition` is satisfiable:

```csharp
SymbolCondition call = conditions.GetCondition(invocation);
SymbolCondition defined = conditions.GetCondition(definition);

if (call.IsUnknown || defined.IsUnknown)
{
    return;   // Do not report based on untracked conditions
}

SymbolCondition missing = call.And(defined.Negate());

if (conditions.IsPossible(missing))
{
    // Include the configuration in the message. ToString() returns strings like "!_NORMALMAP"
    context.ReportDiagnostic(Diagnostic.Create(descriptor, location, name, missing.IsAlways ? "in all configurations" : $"when {missing}"));
}
```

When you only want nodes present in every configuration (for example, when proving absence without counting conditional declarations), use `IsAlwaysPresent`.

### `SymbolCondition` (`Shaderlyn.Core.Syntax`)

A boolean combination of symbol states.

| Member | Description |
| --- | --- |
| `Always` / `Never` / `Unknown` | Always true / never true / could not be tracked |
| `IsAlways` / `IsNever` / `IsUnknown` | Checks which of the above applies |
| `Symbol(name, isDefined)` | Single-symbol condition (`isDefined: false` produces `!name`) |
| `And(other)` / `Or(other)` / `Negate()` | Boolean combinators |
| `EnumerateSymbols()` | Symbol names referenced in the condition |

To check whether two conditions can hold simultaneously, use `ConditionMap.IsPossible(a.And(b))`.
Checking `a.And(b).IsNever` is not enough: condition algebra alone does not know that `_X` and `_Y` in `#pragma multi_compile _ _X _Y` are mutually exclusive, so it treats `_X && _Y` as satisfiable.

**Never report on `Unknown`.**
Treating an untracked condition as `Always` or `Never` produces diagnostics for configurations that cannot actually occur.
See [Cookbook: Restricting functions by conditional compilation symbol](cookbook.md#5-restricting-functions-by-conditional-compilation-symbol) for an example.

### `AnalyzedProgram`

Analysis result for a single code block.

| Member | Description |
| --- | --- |
| `Tree` | HLSL syntax tree of the block |
| `Uniforms` / `Structs` / `FunctionNames` / `FunctionSignatures` | Declarations visible in the block |
| `KernelName` | Name distinguishing units built from the same span (`.compute` kernel name) |
| `EnabledSymbols` | Symbols enabled in this configuration (empty for the default configuration) |
| `Variants` | Variant space read by the environment from this tree (`VariantSpace`) |
| `EntryPoints` | Entry points read by the environment (default-configuration tree only) |
| `Unit` | The analyzed compilation unit (`ShaderCompilationUnit`) |

In Unity environments, retrieve the enclosing `Pass` and ShaderLab block via `program.GetUnityBlock()` (`UnityProgramBlock`) using `Pass`, `PassName`, and `Block`.

### `ConditionalTokenRange` (`Shaderlyn.CFamily.Preprocessing`)

A range of tokens emitted conditionally by the preprocessor, enumerated via `program.Tree.PreprocessResult.ConditionalRegions`.
Positions are indices into the post-expansion token list (`PreprocessResult.Tokens`).

| Member | Description |
| --- | --- |
| `Start` | Starting index in the expanded token list |
| `Length` | Number of tokens in the range |
| `Condition` | Condition under which the range exists (`SymbolCondition`) |
| `IsHoisted` | Whether this range was duplicated per macro definition for a statement using a conditionally defined macro (condition hoisting) |

Ranges with `IsHoisted == true` represent the same statement emitted once per macro definition:

```hlsl
#ifdef _A
#define CTYPE float3
#else
#define CTYPE float4
#endif

CTYPE d = 1.0;   // Produces two ranges: float3 d = 1.0; (_A) and float4 d = 1.0; (!_A)
```

**Hoisted ranges cannot be distinguished by source location.**
Because every duplicate shares the same source span (the location of `CTYPE d = 1.0;`), converting to `Location` or `TextSpan` causes the `_A` and `!_A` copies to overlap.
Each duplicate has distinct token instances, so compare by token identity if you need to tell them apart.

If you only need the presence condition of a syntax node, use `ConditionMap.GetCondition(node)` instead of reading these ranges directly; hoisted conditions are already included there.

### `AnalyzerOptions`

| Member | Description |
| --- | --- |
| `GetEffectiveSeverity(descriptor)` | Effective severity after configuration overrides |
| `IsEnabled(descriptor)` | Whether the rule is enabled |
| `TryGetOption(ruleId, name, out value)` | Reads a per-rule option string from the configuration file |
| `GetIntOption(ruleId, name, defaultValue)` | Same, parsed as an integer |
| `WithExtension<T>(x)` / `GetExtension<T>()` | Passes arbitrary strongly typed configuration data |

Severity overrides are applied uniformly by the driver; rules do not need to read severity settings manually.

---

## Environments

You can skip this section if you are only writing rules. Use these APIs when teaching Shaderlyn about a custom engine's conventions.
See [Cookbook: Custom engine environments](cookbook.md#custom-engine-environments) for a complete example.

### `IHlslEnvironment` / `IShaderEnvironment` (`Shaderlyn.Semantics.Environments`)

Supplies engine conventions (variant axes, entry points, predefined macros, generated includes) to analysis.
`IShaderEnvironment` is the language-agnostic interface; environments using HLSL implement `IHlslEnvironment` (which adds HLSL parsing on top of `IShaderEnvironment`).
Built-in implementations include `UnityHlslEnvironment` (`Shaderlyn.Unity`) and `HlslEnvironment` (plain HLSL; Unreal uses `UnrealOptions.CreateEnvironment`).
Retrieve the environment that produced a semantic model via `compilation.Environment`.

| Member | Role |
| --- | --- |
| `ConfigurePreprocessor` / `PrepareUnit` | Shared and per-unit preprocessor settings (language version, macros) |
| `Parse` | Parses unit code in the environment's language. `IHlslEnvironment` parses as HLSL by default (no need to implement) |
| `ReadDeclaredVariants` / `ReadVariants` | Variant space (`VariantSpace`), read before and after preprocessing |
| `ReadEntryPoints` | Entry points (`ShaderEntryPoint`), checked by CF0301 |
| `LooksLikeVariantSymbol` | Whether an undeclared name should be reported as a missing variant declaration (CF0201) |
| `IsGeneratedInclude` | Whether an include is generated at build time (suppresses CF0021) |
| `GetFunctionsDeclaredIn` | Function names that an unresolved include might declare. Return empty if it declares none, or `null` if unknown (default). Used by CF0401 / CF0402 |

### `ShaderCompilation.Create`

Creates a semantic model from a sequence of compilation units (`ShaderCompilationUnit`) and an environment.
To treat an entire file as a single compilation unit, use `HlslEnvironment.WholeFile(text)`.

### `VariantSpace` / `VariantValues` (`Shaderlyn.Core.Syntax`)

Represents the variant configuration space, containing declarations (`VariantDeclaration`) and mutually exclusive groups (`VariantGroup`).
Create valued symbols with `VariantSpace.ForValues("QUALITY", [0, 1, 2])`.
This builds a group where exactly one value condition (such as `QUALITY == 2`) is active at a time, formatted as `QUALITY == 2`.

### `HostEnvironment` (`Shaderlyn.Cli`)

Registers a custom environment in your custom CLI (`Program.RunAsync`) and language server (`ShaderLanguageServer`).
Provides the environment name, display name, file extensions to scan when given a folder, and a factory function.

## Testing

### `ShaderRuleVerifier` (`Shaderlyn.Testing`)

| Member | Description |
| --- | --- |
| `new ShaderRuleVerifier(params analyzers)` | Analyzers under test; only the specified analyzers run |
| `AddInclude(path, content)` | Adds an in-memory `#include` file without reading from disk |
| `WithOptions(options)` | Supplies options equivalent to a configuration file |
| `WithPredefinedMacros(macros)` | Supplies predefined macros |
| `WithEnvironment(environment)` | Selects the environment (`unity`, `hlsl`, `unreal`, `glsl`, `godot`, `slang`, `wgsl`). Inferred from file extension if omitted |
| `Analyze(source, filePath)` | Runs analysis and returns diagnostics. The extension selects ShaderLab vs. standalone HLSL, GLSL (`.vert`, etc.), Godot (`.gdshader`), Slang (`.slang`), WGSL (`.wgsl`), or Unreal Engine (`.usf`, `.ush`) |
| `static Describe(diagnostics)` | Formats diagnostics for test failure messages |

Returned diagnostics already have suppression comments applied, matching what users see.

---

## Related

- [Writing Custom Rules](tutorial.md) — Step-by-step workflow and principles
- [Rule Cookbook](cookbook.md) — Copy-and-adapt working examples
- [Conditional Compilation](../guide/conditional-compilation.md) — How presence conditions are constructed
- [Configuration](../guide/configuration.md)
