# Writing Custom Rules

[日本語](../../custom-rules/tutorial.md) | English

This tutorial walks through writing a custom rule for your project's shader conventions and running it in both the CLI and editors.
Once your first rule works, continue to the [Custom Rule Writing Guide](guide.md).

> **When having an AI coding agent write rules**, copy [skills/shaderlyn-custom-rule](../../../skills/shaderlyn-custom-rule/SKILL.en.md) to
> `.claude/skills/shaderlyn-custom-rule/SKILL.md` in your project (it uses the Claude Code Skill format, and other agents can read it as instructions too).
> It instructs the agent to check built-in rules first and to inspect the syntax tree and semantic model instead of string-matching source text.

## Contents

- [Writing Custom Rules](#writing-custom-rules)
  - [Contents](#contents)
  - [1. Start from the cookbook](#1-start-from-the-cookbook)
  - [2. Set up the project](#2-set-up-the-project)
  - [3. Write the rule](#3-write-the-rule)
    - [3-1. Define the rule](#3-1-define-the-rule)
    - [3-2. Create the analyzer](#3-2-create-the-analyzer)
    - [3-3. Inspect the analysis result](#3-3-inspect-the-analysis-result)
  - [4. Write tests](#4-write-tests)
  - [5. Build a CLI with your custom rules](#5-build-a-cli-with-your-custom-rules)
    - [5-1. Run custom rules in editors](#5-1-run-custom-rules-in-editors)
      - [Create the server project](#create-the-server-project)
      - [Write Program.cs](#write-programcs)
      - [Publish](#publish)
  - [6. What to read next](#6-what-to-read-next)
  - [Related](#related)

---

## 1. Start from the cookbook

If the [Rule Cookbook](cookbook.md) already has an example close to what you need, start from it and adjust as needed.

The actual source files are in [samples/Shaderlyn.Cookbook](../../../samples/Shaderlyn.Cookbook).
Copy the files into the project you create in [Section 2](#2-set-up-the-project).
Diagnostic descriptors are grouped in `CookbookRules.cs`, so include or replace it as needed.
You can also copy the tests (`tests/Shaderlyn.Tests/CookbookTests.cs`) into your test project from [Section 4](#4-write-tests).

---

## 2. Set up the project

The required libraries are distributed as NuGet packages.
Create a class library project for your rules and reference `Shaderlyn.Semantics`.

```bash
dotnet new classlib -o MyShaderRules
dotnet add MyShaderRules package Shaderlyn.Semantics
```

`MyShaderRules.csproj` looks like this:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Shaderlyn.Semantics" Version="(version to use)" />
  </ItemGroup>

</Project>
```

| Package | When you need it |
| --- | --- |
| `Shaderlyn.Semantics` | When writing rules; pulls in `Shaderlyn.Core` as well as `ShaderLab`, `CFamily`, and `Hlsl` |
| `Shaderlyn.Testing` | When writing tests (in your test project) |
| `Shaderlyn.Cli` | When building a CLI with your custom rules ([Section 5](#5-build-a-cli-with-your-custom-rules)) |
| `Shaderlyn.LanguageServer` | When building a language server with your custom rules ([Section 5-1](#5-1-run-custom-rules-in-editors)) |

**Keep all Shaderlyn packages on the exact same version.** All Shaderlyn packages are released together with the same version, and mixing different versions is not supported.

---

## 3. Write the rule

As an example, let's write a rule that forbids `half` types.

### 3-1. Define the rule

```csharp
using Shaderlyn.Core.Diagnostics;

internal static class MyRules
{
    public static DiagnosticDescriptor NoHalf { get; } = new(
        id: "MY0001",
        title: "Do not use half types",
        messageFormat: "Do not use type '{0}'. Use float instead.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: "This project avoids half to prevent precision artifacts. "
            + "Places that need mobile optimization are reviewed individually.");
}
```

- Rule IDs use an uppercase letter prefix plus 4 digits. Choose a prefix that does not collide with the built-in prefixes `CF`, `HL`, `SL`, `UN`, `URP`, `UE`, or `TOOL`.
- Pass `helpLinkUri` as well if you have a documentation page for the rule.

### 3-2. Create the analyzer

Because this rule inspects HLSL nodes, inherit from `ShaderRuleAnalyzer`.

Register callbacks specifying which node types trigger the check.

See [ShaderLab node types](api-reference.md#shaderlab-node-types) and
[HLSL node types](api-reference.md#hlsl-node-types) for the full list of node types.

Registering on a base type triggers for all derived types.
Use `ExpressionSyntax` to visit all expressions, or `StatementSyntax` to visit all statements.

```csharp
using System.Collections.Immutable;
using Shaderlyn.CFamily.Syntax;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Semantics.Analysis;

public sealed class NoHalfAnalyzer : ShaderRuleAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [MyRules.NoHalf];

    protected override void InitializeShader(ShaderAnalysisContext context)
    {
        context.RegisterNodeAction<TypeSyntax>(c =>
        {
            if (c.Node.Name.StartsWith("half", StringComparison.Ordinal))
            {
                c.ReportDiagnostic(MyRules.NoHalf, c.Node.Name);
            }
        });
    }
}
```

### 3-3. Inspect the analysis result

If your analyzer does not behave as expected or you are unsure which node type to match, use `--inspect` to view the parsed structure.

It helps you check whether the syntax tree matches your expectations and choose the right node type to register on.

```bash
shaderlyn Assets/Shaders/Lit.shader --unity-project . --inspect tree.html
```

![Inspecting the syntax tree and inferred types](../../../editors/vscode/images/inspect.gif)

---

## 4. Write tests

Create a test project and reference `Shaderlyn.Testing` and your rule project.
The example below uses xUnit, but `ShaderRuleVerifier` simply returns diagnostics so any test framework works.

```bash
dotnet new xunit -o MyShaderRules.Tests
dotnet add MyShaderRules.Tests package Shaderlyn.Testing
dotnet add MyShaderRules.Tests reference MyShaderRules
```

```csharp
using Shaderlyn.Testing;

public sealed class NoHalfAnalyzerTests
{
    private const string Shader = """
        Shader "Test/Sample"
        {
            SubShader
            {
                Pass
                {
                    HLSLPROGRAM
                    #pragma vertex vert
                    #pragma fragment frag

                    float4 vert(float4 p : POSITION) : SV_POSITION { return p; }
                    half4 frag() : SV_Target { return 1; }
                    ENDHLSL
                }
            }
        }
        """;

    [Fact]
    public void Reports_half4()
    {
        var diagnostics = new ShaderRuleVerifier(new NoHalfAnalyzer()).Analyze(Shader);

        Assert.Equal("MY0001", Assert.Single(diagnostics).Id);
    }

    [Fact]
    public void Does_not_report_float_only()
    {
        var diagnostics = new ShaderRuleVerifier(new NoHalfAnalyzer())
            .Analyze(Shader.Replace("half4", "float4", StringComparison.Ordinal));

        Assert.True(diagnostics.IsEmpty, ShaderRuleVerifier.Describe(diagnostics));
    }
}
```

| `ShaderRuleVerifier` | What it does |
| --- | --- |
| `AddInclude(path, content)` | Supplies an `#include` file in memory without reading from disk |
| `WithOptions(options)` | Passes configuration-equivalent options such as severity overrides |
| `WithPredefinedMacros(...)` | Supplies macros predefined at the start of analysis |
| `Analyze(source, filePath)` | Runs analysis and returns diagnostics; passing a `.compute` path analyzes it as a compute shader |
| `Describe(diagnostics)` | Formats reported diagnostics for clearer test failure messages |

---

## 5. Build a CLI with your custom rules

Create a console project for your CLI and reference `Shaderlyn.Cli` and your rule project.

```bash
dotnet new console -o MyShaderRules.Cli
dotnet add MyShaderRules.Cli package Shaderlyn.Cli
dotnet add MyShaderRules.Cli reference MyShaderRules
```

`MyShaderRules.Cli.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <AssemblyName>my-shaderlyn</AssemblyName>

    <!-- Same settings as the built-in shaderlyn CLI: single binary and server GC for parallel analysis -->
    <PublishAot>true</PublishAot>
    <InvariantGlobalization>true</InvariantGlobalization>
    <ServerGarbageCollection>true</ServerGarbageCollection>
    <ConcurrentGarbageCollection>true</ConcurrentGarbageCollection>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Shaderlyn.Cli" Version="(version to use)" />
    <ProjectReference Include="..\MyShaderRules\MyShaderRules.csproj" />
  </ItemGroup>

</Project>
```

**Do not omit the server GC settings.** Analysis processes files in parallel with high allocation throughput; with the default workstation GC, collection becomes the bottleneck and adding CPU cores stops improving speed.
These settings are controlled by the executable project and are not inherited from packages.

In `Program.cs`, pass your analyzers to `Program.RunAsync`:

```csharp
using System.Collections.Immutable;
using System.Text;
using Shaderlyn.Cli;
using Shaderlyn.Core.Analysis;

// Windows default code pages can garble non-ASCII characters in diagnostic output.
// Setting OutputEncoding may fail when no console is attached; ignore and continue.
try
{
    Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
}
catch (Exception ex) when (ex is IOException or PlatformNotSupportedException)
{
}

ImmutableArray<DiagnosticAnalyzer> analyzers =
[
    .. BuiltInAnalyzers.All,      // Built-in rules
    new NoHalfAnalyzer(),         // Custom rule
];

return (int)await Shaderlyn.Cli.Program.RunAsync(args, analyzers, Console.Out, Console.Error);
```

Qualify `Shaderlyn.Cli.Program.RunAsync`. Because a top-level `Program.cs` generates its own `Program` class, writing `Program.RunAsync` alone refers to your own class.

Publish to produce a single native binary, just like the built-in CLI:

```bash
dotnet publish MyShaderRules.Cli -c Release -r win-x64 -o bin
```

Choose `-r` from `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, or `linux-arm64`.
Native AOT does not support cross-compilation, so publish on the target OS.
If you do not want AOT, remove `PublishAot` or pass `-p:PublishAot=false`.

See [CI Setup](../guide/ci-setup.md) for releasing and running your CLI in CI.

### 5-1. Run custom rules in editors

The language server bundled with the VS Code extension runs only the built-in rules.

To see diagnostics from your custom rules in editors, build a language server that includes your rules.

#### Create the server project

Create a console project referencing `Shaderlyn.LanguageServer` and your rule project:

```bash
dotnet new console -o MyShaderRules.Lsp
dotnet add MyShaderRules.Lsp package Shaderlyn.LanguageServer
dotnet add MyShaderRules.Lsp reference MyShaderRules
```

`MyShaderRules.Lsp.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <AssemblyName>my-shader-rules-lsp</AssemblyName>

    <!-- Same settings as the bundled language server -->
    <PublishAot>true</PublishAot>
    <InvariantGlobalization>true</InvariantGlobalization>
    <ServerGarbageCollection>true</ServerGarbageCollection>
    <ConcurrentGarbageCollection>true</ConcurrentGarbageCollection>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Shaderlyn.LanguageServer" Version="(version to use)" />
    <ProjectReference Include="..\MyShaderRules\MyShaderRules.csproj" />
  </ItemGroup>

</Project>
```

#### Write Program.cs

Start from the bundled server's [Program.cs](../../../src/Shaderlyn.LanguageServer.App/Program.cs) and add your rules:

```csharp
using System.Collections.Immutable;
using Shaderlyn.Cli;
using Shaderlyn.Core.Analysis;
using Shaderlyn.LanguageServer;
using Shaderlyn.LanguageServer.Protocol;

using Stream input = Console.OpenStandardInput();
using Stream output = Console.OpenStandardOutput();

using CancellationTokenSource cts = new();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

ImmutableArray<DiagnosticAnalyzer> analyzers =
[
    .. BuiltInAnalyzers.All,      // Built-in rules
    new NoHalfAnalyzer(),         // Custom rule
];

ShaderLanguageServer server = new(new LspConnection(input, output), analyzers);

try
{
    return await server.RunAsync(cts.Token).ConfigureAwait(false);
}
catch (OperationCanceledException)
{
    return 0;
}
```

#### Publish

```bash
dotnet publish MyShaderRules.Lsp -c Release -r win-x64 -o bin
```

As with the CLI, choose `-r` from `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, or `linux-arm64`.

**Always specify the project to publish.** Running `dotnet publish` without a project path in a solution folder outputs every project (including tests) into the same folder and triggers warning `NETSDK1194`.

To configure VS Code to use the published executable, see [VS Code extension README](../../../editors/vscode/README.md#using-custom-rules).

---

## 6. What to read next

- [Custom Rule Writing Guide](guide.md): inspecting ShaderLab, per-file aggregation, semantic model, external data, and rule-writing principles
- [Rule Cookbook](cookbook.md): examples close to what you want to write
- [Rule API Reference](api-reference.md): complete list of types and members
- [Troubleshooting: Custom rules](../guide/troubleshooting.md#custom-rules): when no diagnostics appear, or TOOL0001 / 0005 / 0006 is reported

---

## Related

- [Rule Cookbook](cookbook.md): working examples you can copy and adapt
- [CI Setup](../guide/ci-setup.md): releasing a CLI with custom rules and running it in CI
- [Rule API Reference](api-reference.md): complete list of types and members
- [Design Decisions: Distribution and extensibility](../internals/design-decisions.md#distribution-and-extensibility): why rules are written in C# instead of dynamically loaded DLLs
