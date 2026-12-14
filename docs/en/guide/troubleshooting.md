# Troubleshooting

[日本語](../../guide/troubleshooting.md) | English

Use this page to diagnose common symptoms when running Shaderlyn. Sections are organized by CLI diagnostics, execution and output, configuration files, CI, the VS Code extension, and custom rules.

## Table of contents

- [Diagnostics](#diagnostics)
- [Execution and output](#execution-and-output)
- [Configuration file](#configuration-file)
- [CI](#ci)
- [VS Code extension](#vs-code-extension)
- [Custom rules](#custom-rules)

---

## Diagnostics

### CF0101 appears on every file

Either `--unity-project` points to the wrong path, or some headers cannot be resolved ([Unity: Specifying the project](environments/unity.md#specifying-the-project)). If no headers can be resolved at all, a `TOOL0004` error is reported alongside `CF0101`, with the cause and fix in the `TOOL0004` message.

Re-run the same command with `--env` added to inspect the resolved Unity Editor, package locations, and unresolved `#include` directives without running analysis ([CLI Usage: Section 9](cli-usage.md#9-inspecting-analysis)).

### UE0001 / UE0002 appear on every file in Unreal

This is not a configuration error. `/Engine/Generated/...` files (such as uniform buffer declarations) are generated at build time, so their contents are unavailable by default. Shaderlyn disables only checks that rely on missing declarations (`CF0301`, `CF0310`, etc.), while continuing to run type checks and other rules.

Both diagnostics disappear once you generate those files with `--unreal-generate` and configure `unreal: generated` ([Generating files from C++](environments/unreal.md#generating-files-from-c)).

- [UE0001](../rules/UE0001.md) indicates missing generated declarations such as uniform buffers.
- [UE0002](../rules/UE0002.md) indicates `Material.ush` / `VertexFactory.ush` included by material shaders.

If non-generated files such as `/Engine/Private/Common.ush` cannot be resolved, Shaderlyn reports `TOOL0004` or `CF0021`. Check `unreal: engine` in `.shaderlyn.yaml`, and run with `--env` to inspect virtual path mappings.

### CF0101 appears only on specific files

If the second line of the diagnostic says that the file's HLSL could not be parsed, the file contains a syntax error. Look for `CF0001` or `CF0002` reported on the offending line in the same file; once you fix it, property-to-HLSL checks will run normally.

### Expected diagnostics are missing, or a diagnostic's cause is unclear

Dump the analysis internals to HTML with `--inspect` ([CLI Usage: Section 9](cli-usage.md#9-inspecting-analysis)). If a type-based rule reports nothing, open the Expression types tab and check whether the expression's inferred type is blank. If a rule is missing declaration or include data, check the uniform and include tabs.

Use `--env` to verify whether headers are being loaded.

### When diagnostics in included headers are reported

User-authored included headers (such as shared `.hlsl` files) are checked in the context of the shaders that include them, and diagnostics are reported at the location inside the header. Unity and external package headers (files under the project's `Library` folder or bundled with the Unity Editor) are not reported.

If diagnostics in your own header are not appearing, make sure the header is not located under `Library`. Everything under `Library` in the `--unity-project` directory is treated as external.

Header diagnostics include an include trace showing which shader, Pass, and `#include` chain pulled the header in. Because different shaders including the same header may define different keywords or macros before the `#include`, diagnostics can differ per includer. Pass `--include-trace all` to print all include chains ([Tracing header diagnostics](cli-usage.md#tracing-header-diagnostics---include-trace)).

### UN0102 fires on an `#include` inside a header even though Unity compiles it

The relative path inside the header was written relative to the including shader rather than relative to the header itself. Unity falls back to searching relative to the shader when lookup relative to the header fails, so it compiles for that shader, but breaks if included from a shader in another folder. Update the path to be relative to the header as suggested in the message ([UN0102](../rules/UN0102.md)).

### Only Unity bundled headers like `UnityCG.cginc` fail with CF0021

Shaderlyn could not find the Unity Editor installation. If Unity Hub installs editors to a non-default location, automatic detection will miss it. Set `--unity-editor` (or `unity: editor` in `.shaderlyn.yaml`) to the Editor data folder (`.../Editor/Data`). Check the "Unity Editor" section in `--env` to see which folder is being used.

### Many SL1001 diagnostics appear

If a custom `ShaderGUI` reads a property only to toggle shader keywords, the shader itself never reads the property value, triggering `SL1001`. If your project uses this pattern widely, lower the rule's severity or freeze existing occurrences with a baseline ([CLI Usage: Section 6](cli-usage.md#6-baseline)).

```yaml
rules:
  SL1001: info
```

### CF0102 appears

This is an informational notice saying that not all symbol paths were checked; it is not an error in your shader.

Because symbols declared with `#pragma shader_feature` can be toggled from materials or C#, every branch is reachable code. Shaderlyn expands symbols referenced by the shader's conditions one at a time, up to a default limit of `8`.

```bash
shaderlyn Assets/Shaders --unity-project . --max-symbol-variants 16
```

Analysis time grows proportionally to the number of expanded symbols.

If a declared symbol is never actually used, `CF0202` points to that `#pragma`. Removing unused symbol declarations reduces the number of variants that need expansion. See [Conditional Compilation](conditional-compilation.md) for details.

---

## Execution and output

### Exit code is 2

Tool execution failed (invalid arguments, unreadable input file, unreadable baseline file, unknown environment name, passing Unity-only flags like `--unity-project` in a non-Unity environment, etc.). Check stderr for the exact reason. See [CLI Usage: Section 4](cli-usage.md#4-exit-codes) for exit code meanings.

### Nothing shows up on GitHub after uploading SARIF

If paths inside the SARIF file remain absolute, GitHub cannot map them to files in the repository. Pass the repository root to `--base-path` ([CLI Usage: Output formats](cli-usage.md#output-formats)).

### Analysis is slow

- Pass `--cache` to skip files unchanged since the previous run ([CLI Usage: Section 7](cli-usage.md#7-cache)).
- Pass `--timings` to print time spent in parsing, expansion, and rules to stderr.
- Narrow the target path to `Assets` (or your shader folder). Passing the Unity project root also scans package shaders ([CLI Usage: Section 2](cli-usage.md#2-basic-usage)).

---

## Configuration file

### Settings in `.shaderlyn.yaml` are not taking effect

Check whether a `TOOL0003` warning is being emitted; misspelled keys are reported there ([Configuration: Configuration error reporting](configuration.md#configuration-error-reporting)).

Run with `--env` to confirm whether your `.shaderlyn.yaml` was discovered. You can also specify it explicitly with `--config <path>`.

---

## CI

### TOOL0004 occurs only in CI

The runner does not have `Library/PackageCache`, so package headers cannot be resolved. See [CI Setup](ci-setup.md) for using `--unity-generate` on GitHub-hosted runners or setting up a self-hosted runner with `Library`.

### Cache is not being used

Check stderr for cache read/write warnings. When a cache cannot be written, the message explains why (missing permissions, path points to a directory, etc.). Make sure the cache file is stored outside the workspace folder, because `actions/checkout` deletes untracked files inside the workspace on every run ([CI Setup: Section 5](ci-setup.md#5-using-the-cache-on-a-self-hosted-runner)).

---

## VS Code extension

### HLSL diagnostics disappear while typing

Checks that inspect HLSL run when a file is opened or saved. While you are typing, only standalone ShaderLab checks run, so HLSL diagnostics clear temporarily and return when you save.

### Hover or completion does not appear in a specific location

Open the **Shaderlyn** channel in the Output panel. If an internal error occurred in the language server, the failure and exception details are logged there. Please attach this log when reporting a bug.

### Using a custom-rules language server

For building the server, see [Writing Custom Rules: Run custom rules in editors](../custom-rules/tutorial.md#5-1-run-custom-rules-in-editors). For configuring VS Code to use it, see [VS Code extension README: Using custom rules](../../../editors/vscode/README.md#using-custom-rules).

| Symptom | Cause |
| --- | --- |
| Changed settings or republished the server, but custom rule diagnostics do not appear | The VS Code window was not reloaded. The extension keeps using the server started at activation |
| `dotnet publish` fails with "cannot overwrite file" or "file in use by another process" | VS Code is currently running the server binary. Close the window before publishing, or publish to a different folder |
| "Language server not found" message appears | The file configured in `serverPath` does not exist. Leaving `serverPath` empty falls back to the bundled binary, but an explicit invalid path does not |
| Zero diagnostics appear, or analysis stalls | Check that none of your rules write to stdout. Set `shaderlyn.trace.server` to `"verbose"` to inspect protocol traffic in the **Shaderlyn** Output panel |
| Built-in rules disappeared too | `.. BuiltInAnalyzers.All` is missing from your analyzer list |
| Fails in CI, but does not appear while editing | The CLI and language server are given different analyzer lists. Pass the same list to both |

---

## Custom rules

### Custom rule reports no diagnostics

1. Is the diagnostic included in `SupportedDiagnostics`? Rules omitted from `SupportedDiagnostics` may cause the entire analyzer to be skipped.
2. Did you pass an HLSL syntax node type to `RegisterNodeAction`? `RegisterNodeAction` only walks the ShaderLab tree. Use `ShaderRuleAnalyzer` to inspect HLSL ([Writing Custom Rules: Section 3](../custom-rules/tutorial.md#3-write-the-rule)).
3. Is the semantic model `null`? It may not be constructed if `--unity-project` was not supplied.
4. Run `--inspect` and inspect the syntax tree to verify nodes of the expected type are present.

### TOOL0005 appears

A reported diagnostic ID was not declared in `SupportedDiagnostics`. See [TOOL0005](../rules/TOOL0005.md).

### TOOL0006 appears

The number of format placeholders in the diagnostic message does not match the number of arguments passed. See [TOOL0006](../rules/TOOL0006.md).

### TOOL0001 appears

A rule threw an unhandled exception. Overall analysis continues, but that rule is aborted for the current file. The exception details are included in the diagnostic message. Common causes include accessing `IsMissing` tokens or `null` child nodes without checking first.

---

## Related

- [CLI Usage](cli-usage.md)
- [Configuration](configuration.md)
- [CI Setup](ci-setup.md)
- [VS Code extension](../../../editors/vscode/README.md)
- [Writing Custom Rules](../custom-rules/tutorial.md)
