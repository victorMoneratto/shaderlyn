# CLI Usage

[日本語](../../guide/cli-usage.md) | English

This guide covers installing and running the `shaderlyn` command, reading its output, and using its CLI options.

It covers usage that is common across all environments. For environment-specific settings such as specifying a Unity project or an Unreal Engine directory, see [Using Shaderlyn by Environment](environments.md).

Configuration reference: [configuration.md](configuration.md)

---

## Table of contents

1. [Installation](#1-installation)
2. [Basic usage](#2-basic-usage)
3. [Reading the output](#3-reading-the-output)
4. [Exit codes](#4-exit-codes)
5. [Analysis settings](#5-analysis-settings)
6. [Baseline](#6-baseline)
7. [Cache](#7-cache)
8. [Applying fixes](#8-applying-fixes)
9. [Inspecting analysis](#9-inspecting-analysis)
10. [Option reference](#10-option-reference)

---

## 1. Installation

### Option A: Use a prebuilt binary

Download and extract the archive for your platform from the [releases page](https://github.com/OmojiP/shaderlyn/releases).

| Platform              | Archive                        |
| --------------------- | ------------------------------ |
| Windows (x64)         | `shaderlyn-win-x64.zip`        |
| Windows (arm64)       | `shaderlyn-win-arm64.zip`      |
| macOS (Apple Silicon) | `shaderlyn-osx-arm64.tar.gz`   |
| macOS (Intel)         | `shaderlyn-osx-x64.tar.gz`     |
| Linux (x64)           | `shaderlyn-linux-x64.tar.gz`   |
| Linux (arm64)         | `shaderlyn-linux-arm64.tar.gz` |

Prebuilt binaries run only the built-in rules.

To run your own custom rules, create a custom CLI project that references the `Shaderlyn.Cli` NuGet package. You do not need to clone this repository ([Writing Custom Rules](../custom-rules/tutorial.md#5-build-a-cli-with-your-custom-rules)).

### Option B: Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

Clone the repository:

```bash
git clone https://github.com/OmojiP/shaderlyn.git
cd shaderlyn
```

Run with `dotnet run`:

```bash
dotnet build --configuration Release
dotnet run --project src/Shaderlyn.Cli.App -- <args>
```

To build a single self-contained executable:

```bash
dotnet publish src/Shaderlyn.Cli.App/Shaderlyn.Cli.App.csproj \
  --configuration Release --runtime win-x64 --output ./bin
```

Set `--runtime` to one of `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, or `linux-arm64`.

### Add to PATH

To invoke the tool as `shaderlyn` from anywhere, add the folder containing the executable to your `PATH`.

### Verify

```bash
shaderlyn --version
```

---

## 2. Basic usage

Pass one or more files or folders to analyze:

```bash
# Single file
shaderlyn Shaders/Lit.shader

# All shaders under a folder
shaderlyn Shaders

# Multiple paths
shaderlyn Shaders Packages/com.mycompany.shaders
```

Which files are discovered in a folder depends on the active environment: `.shader` / `.compute` for Unity, `.hlsl` for plain HLSL, `.usf` for Unreal Engine, `.vert` / `.frag` and related extensions for GLSL, and so on ([Choosing an environment](environments.md#choosing-an-environment)). Choose the environment with `environment` in `.shaderlyn.yaml` or `--environment` on the command line; if neither is specified, Unity is used by default.

Header files meant to be included (such as Unity `.hlsl` / `.cginc`, plain HLSL `.hlsli`, or Unreal `.ush`) are often incomplete fragments on their own, so they are not picked up automatically when you pass a folder. Instead, they are checked in the context of the shaders that `#include` them, and diagnostics are reported at the location in the header. If multiple shaders include the same header and produce the same diagnostic, it is deduplicated into a single report.

---

## 3. Reading the output

```
Assets/Shaders/Lit.shader(24:18): warning SL1021: Invalid value 'Sideways' for 'Cull'. Allowed values: Back, Front, Off
 24 |             Cull Sideways
    |                  ^^^^^^^^
```

| Part                               | Meaning                                                |
| ---------------------------------- | ------------------------------------------------------ |
| `Assets/Shaders/Lit.shader(24:18)` | File path, line, and column (both 1-based)             |
| `warning`                          | Severity                                               |
| `SL1021`                           | Rule ID                                                |
| Following message                  | Description of the problem                             |
| Bottom 2 lines                     | Source line and underline showing the diagnostic range |

Note: In `text` format, resolved absolute paths are printed (shortened above for readability). Most terminals and editors recognize this format as a clickable file location and jump straight to the line. If you need relative paths, use a format such as `--format json` together with `--base-path`.

### Severities

| Severity  | Meaning                                                                  |
| --------- | ------------------------------------------------------------------------ |
| `error`   | Almost certainly broken, including shaders that will fail to compile     |
| `warning` | Likely to behave differently from what you intended                      |
| `info`    | Informational notice; whether to fix it depends on your design           |

### Rule details

Each rule ID corresponds directly to its documentation file:

`docs/en/rules/XXX.md`

Run `--list-rules` to list all implemented rules.

### Output formats

Switch formats with `--format`. Add `-o` / `--output` to write the output to a file.

| Format   | Purpose                                                              |
| -------- | -------------------------------------------------------------------- |
| `text`   | Human-readable output (default), with source lines and underlines    |
| `github` | For GitHub Actions; emits inline annotations on pull requests        |
| `sarif`  | For uploading to GitHub Code Scanning                                |
| `json`   | For custom aggregation or passing results to other tools             |

#### `--format text`

```
D:\...\Shader.shader(68:17): error CF0310: 'a' is not declared when !_A && _C.
 68 |                 a = 5;
    |                 ^

Analyzed 1 file: 1 error, 0 warnings, 0 infos
```

#### `--format github`

```
::error file=D%3A\...\Shader.shader,line=68,col=17,endLine=68,endColumn=18,title=CF0310%3A Undeclared identifier::CF0310: 'a' is not declared when !_A && _C.
Analyzed 1 file: 1 error, 0 warnings, 0 infos
```

#### `--format sarif`

```json
{
  "$schema": "https://raw.githubusercontent.com/oasis-tcs/sarif-spec/master/Schemata/sarif-schema-2.1.0.json",
  "version": "2.1.0",
  "runs": [
    {
      "tool": {
        ...
      },
      "results": [
        {
          "ruleId": "CF0310",
          "level": "error",
          "message": {
            "text": "'a' is not declared when !_A && _C."
          },
          "locations": [
            {
              "physicalLocation": {
                "artifactLocation": {
                  "uri": "D:\...\Shader.shader"
                },
                "region": {
                  "startLine": 68,
                  "startColumn": 17,
                  "endLine": 68,
                  "endColumn": 18
                }
              }
            }
          ],
          "partialFingerprints": {
            "shaderlyn/v1": "..."
          }
        }
      ]
    }
  ]
}
```

#### `--format json`

```json
{
  "summary": {
    "analyzedFiles": 1,
    "errors": 1,
    "warnings": 0,
    "infos": 0
  },
  "diagnostics": [
    {
      "id": "CF0310",
      "severity": "error",
      "category": "Correctness",
      "title": "Undeclared identifier",
      "message": "'a' is not declared when !_A && _C.",
      "file": "D:\...\Shader.shader",
      "line": 68,
      "column": 17,
      "endLine": 68,
      "endColumn": 18,
      "fingerprint": "...",
      "helpUri": "https://github.com/OmojiP/shaderlyn/blob/main/docs/en/rules/CF0310.md"
    }
  ]
}
```

#### `--output`

```bash
shaderlyn Shaders --format json --output result.json
```

When generating SARIF from a folder outside the repository root, pass the repository root to `--base-path`. If paths remain absolute, GitHub cannot map them to repository files and nothing will show up after upload.

```bash
shaderlyn /path/to/repo/Assets --format sarif --output result.sarif \
  --base-path /path/to/repo
```

---

## 4. Exit codes

| Code | Meaning                                            |
| ---- | -------------------------------------------------- |
| `0`  | No diagnostics at or above the threshold           |
| `1`  | One or more diagnostics at or above the threshold  |
| `2`  | Tool execution failed                              |

The threshold between exit codes `0` and `1` is set with `--error-on` (default: `warning`).

```bash
# Fail only on errors (warnings are still printed, but exit code is 0)
shaderlyn Shaders --error-on error

# Fail on info-level diagnostics as well
shaderlyn Shaders --error-on info
```

You can filter which diagnostics are printed with `--min-severity`. Filtering output does not change the exit code (`--error-on` still evaluates all diagnostics, including filtered ones). To set different display thresholds per output format, use [`report: min-severity`](configuration.md#report) in the configuration file.

```bash
# Display only errors (exit code is still 1 if warnings exist)
shaderlyn Shaders --min-severity error
```

### Tracing header diagnostics (`--include-trace`)

Diagnostics inside shared headers (such as `.hlsl`) are reported at their location in the header, annotated with the include chain showing which shader, Pass, and `#include` directives led there. When the same diagnostic is reported through multiple shaders or Passes, it is collapsed into a single entry with all include paths attached.

```
Assets/Shaders/Lib/Inner.hlsl(1:36): error CF0310: 'undefinedTint' is not declared anywhere.
    Included from: Assets/Shaders/A.shader(11:22) Pass "Forward" → Assets/Shaders/Common.hlsl(1:10)
    3 more include paths (use --include-trace all to show all).
```

| Value             | Output                                 |
| ----------------- | -------------------------------------- |
| `first` (default) | The first include path and a count of the rest |
| `all`             | All include paths                      |
| `none`            | Do not show include paths              |

- Unnamed Passes are displayed as `HLSLPROGRAM (line 18)`, and compute shaders as `kernel CSMain`.
- Unless set to `none`, `json` writes all paths to `includedFrom`, and `sarif` writes them to `relatedLocations`. Because `github` annotations only support a single location, the trace is appended to the message body.
- In VS Code (via the language server), the including shader's `#include` line appears as a related location that you can jump to.
- You can also configure this in `.shaderlyn.yaml` with [`report: include-trace`](configuration.md#report). The command-line flag takes precedence.

---

## 5. Analysis settings

These settings apply to all environments. Environment-specific settings (such as Unity project / Unity Editor paths or Unreal Engine directories) are documented under [Using Shaderlyn by Environment](environments.md).

### Choosing an environment

Usually you set `environment` in `.shaderlyn.yaml`. Passing `--environment` on the command line overrides the configuration file ([Choosing an environment](environments.md#choosing-an-environment)).

```bash
shaderlyn Shaders --environment hlsl
```

### Additional `#include` search paths

If headers live outside the locations resolved automatically by the environment (such as Unity project/packages or Unreal virtual paths), pass `--include-path`. You can specify it multiple times. In the configuration file, use `include-paths`.

```bash
shaderlyn Shaders --include-path ../SharedShaderLibrary
```

### Allowed `#include` scope

Shaderlyn only reads `#include` targets within the following locations:

- Analysis targets passed on the command line
- The folder containing the configuration file
- Paths passed via `--include-path`
- Locations configured by the environment (such as `--unity-project`, its `Assets`, and bundled headers under `--unity-editor` for Unity; `unreal: engine`, `project`, and `virtual-paths` for Unreal)

If an `#include` points outside this allowed scope, Shaderlyn does not read the file and notes in [CF0021](../rules/CF0021.md) that the file is outside the allowed include scope. If the include is intentional, add the folder with `--include-path`.

### Predefined macros

Use `--define` to define macros for all analyzed shaders. You can pass it multiple times. In the configuration file, use `defines`.

```bash
shaderlyn Shaders --define PLATFORM_PC=1
```

### Symbol variant expansion limit

Code split by `#ifdef` is analyzed across both branches. Branches written in a way that cannot coexist in a single syntax tree are expanded and analyzed separately with each symbol enabled. This expansion count has a cap (default: `8`); symbols beyond the limit remain unexpanded and are reported as `CF0102`.

Change the limit with `--max-symbol-variants`:

```bash
shaderlyn Shaders --max-symbol-variants 16
```

Analysis time grows proportionally to the number of expanded symbols.

For how this works internally, see [Conditional Compilation](conditional-compilation.md).

### Configuration file

Instead of repeating options on every invocation, put them in `.shaderlyn.yaml` at the root of your repository. For each analyzed file, the CLI walks up parent folders and uses the nearest `.shaderlyn.yaml`.

- Use `--config <path>` to specify a configuration file explicitly.
- Use `--no-config` to disable searching for configuration files.

See [Configuration](configuration.md) for full details.

---

## 6. Baseline

In an existing project, you can record current diagnostics in a baseline file so that only newly introduced issues are reported.

```bash
# Record current diagnostics
shaderlyn Shaders --write-baseline .shaderlyn-baseline.json
Recorded 143 diagnostics to baseline: .shaderlyn-baseline.json

# Run analysis against the recorded baseline
shaderlyn Shaders --baseline .shaderlyn-baseline.json
```

- Diagnostics are matched using a fingerprint computed from the normalized contents of the offending line.
- If the baseline file cannot be read, the CLI exits with code `2`.
- File paths are stored relative to the baseline file.

---

## 7. Cache

Pass `--cache` to save results from the previous run. Unchanged files are skipped, making subsequent runs much faster.

```bash
shaderlyn Shaders --cache .shaderlyn-cache.json
```

- Because the cache stores absolute paths, add it to `.gitignore`.
- If the cache path is not writable (no permission, points to a directory, missing drive, device name like `NUL`, etc.), the reason is printed to stderr before analysis starts. Analysis continues normally and the exit code is unchanged (the cache is simply not saved).

```
Cannot write cache (C:/Windows/System32/cache.json): Access denied. Continuing analysis without saving cache.
```

> Pass `--timings` to print a breakdown of time spent in parsing, expansion, and rules to stderr.

---

## 8. Applying fixes

When a diagnostic has a single unambiguous fix, the rule attaches a fix (shown as a quick fix in editors). Use `--fix` to apply those fixes to files in bulk.

```bash
# Preview fixes as a diff without modifying files
shaderlyn Shaders --fix-dry-run

# Apply fixes, then re-analyze the modified files and report remaining diagnostics
shaderlyn Shaders --fix

# Restrict fixes to specific rules (comma-separated or repeated flags)
shaderlyn Shaders --fix --fix-rule SG0102,GD0101
```

```diff
--- a/Shaders/a.slang
+++ b/Shaders/a.slang
@@ -1,2 +1,2 @@
-const float k = 1.0;
+static const float k = 1.0;
 float f() { return k; }
```

The total number of applied fixes and per-rule breakdown are printed to stderr (stdout is reserved for the report or diff).

```
Applied 3 fixes (2 files; GD0101: 1, SG0102: 2)
```

- Only fixes marked as preferred by the rule are applied by default. Non-preferred fixes are applied only if you explicitly name the rule with `--fix-rule` and there is only a single candidate fix (for example, `SL1003` type fixes, which are not preferred because expressions using the variable may also need changes). Diagnostics with two or more fix candidates are never auto-applied; choose one via editor quick fixes.
- Only target files passed for analysis are modified. Included headers (including packages and Unity bundled headers) are not modified unless you also pass them as analysis targets.
- Original BOM, encoding, and line endings are preserved.
- If two fixes touch the same span, only the first one is applied; running `--fix` again may apply the rest.
- Diagnostics suppressed by a baseline or a suppression comment are not modified.
- A file is not modified if it changed on disk after analysis or contains bytes that cannot be decoded as UTF-8.
- `--fix-dry-run` exits with `1` if any fixes would be applied, and `0` otherwise. You can use this in CI to catch unapplied fixes.
- `--fix` exits according to the diagnostics remaining after fixing (respecting `--error-on`).
- Cannot be combined with `--write-baseline`, `--inspect`, or `--env`.

`--format json` and `--format sarif` include available fixes on diagnostics that have them (`fixes` in both JSON and SARIF). Line and column numbers are 1-based, and pure insertions have equal start and end positions.

```json
"fixes": [
  {
    "title": "Add static",
    "preferred": true,
    "edits": [
      { "line": 1, "column": 1, "endLine": 1, "endColumn": 1, "text": "static " }
    ]
  }
]
```

---

## 9. Inspecting analysis

### Checking the analysis environment (`--env`)

When expected diagnostics do not appear, first check whether headers are being resolved properly. Passing `--env` prints the resolved environment without running analysis. Below is an example for Unity; the sections shown vary by environment (for example, virtual path mappings for Unreal Engine).

```bash
shaderlyn Assets --unity-project . --env

Shaderlyn {version} analysis environment (analysis not run)

■ Analysis targets
  D:\...\Assets\ (folder)
  Shaders found: 1 (.shader / .compute)

■ Configuration file (.shaderlyn.yaml)
  Search started at: D:\...\Assets\ (walking up parent folders)
  Not found. Analyzing with default settings.
  Environment: Unity (default)
  Profile: urp (default)

■ Unity project
  --unity-project: F:\src\ShaderAnalyzerTest\
  Assets: present
  Packages: present
  Library\PackageCache: present
  ProjectSettings\ProjectVersion.txt: present

■ Unity Editor
  Data folder: C:\Program Files\Unity\Hub\Editor\6000.0.60f1\Editor\Data
  Resolution: ...
  CGIncludes: present
  Searched install root: C:\Program Files\Unity\Hub\Editor
  Installed versions: 6000.0.60f1

■ Shader compiler
  Unity version: 6000.3.0f1 (Unity 2023.2-6.3 rules, from Unity project)
  Graphics APIs: dx12, dx11 (from Unity project)
  Shader Compiler Backend: FXC (default)
  Default is FXC. Passes using #pragma use_dxc, DXC-requiring #pragma require,
  or configurations like UNITY_DEVICE_SUPPORTS_NATIVE_16BIT use DXC (HLSL 2018).
  DXC passes cannot be used on DX11.

■ #include search order
  1. Relative to the file containing #include
  2. /.../
  3. /.../
  4. Packages/<name>/... from package locations: /.../
  5. For #include inside headers, relative to the shader being analyzed if not found above

■ Package resolution
  ...

■ #include directives in target files (direct only; #if conditions are not evaluated)
  Resolved: 1 / 1

■ Predefined macros (values used during expansion)
  A=1
  B=2
  C=3
```

| Section                  | Contents                                                                                                 |
| ------------------------ | -------------------------------------------------------------------------------------------------------- |
| Analysis targets         | Paths passed and count of discovered shaders                                                             |
| Configuration file       | Search starting folder, matched `.shaderlyn.yaml`, any config errors, and active profile                 |
| Unity project            | Presence of `Library/PackageCache`, etc. If omitted, shows any Unity project detected above the target   |
| Unity Editor             | Data folder used and how it was selected (exact match with `ProjectVersion.txt` or fallback)             |
| Shader compiler          | Unity version and rule group, target graphics APIs, Shader Compiler Backend, and where each came from (`unity:` config, Unity project, or default). If version is unknown, version-dependent checks report results for all applicable versions |
| `#include` search order  | Exact order used during analysis; missing folders are marked with a warning symbol                       |
| Package resolution       | Resolved locations for `Packages/` references in target files and dependencies in `manifest.json`        |
| `#include` directives    | Count of resolved includes and any unresolved include lines                                              |
| Predefined macros        | Macro definitions used during preprocessing                                                              |

### Saving analysis internals to HTML (`--inspect`)

If you are unsure why a diagnostic was or was not reported, use `--inspect` to dump the analysis internals into a standalone HTML file. It has no external dependencies, so you can attach and share it directly.

```bash
shaderlyn Assets/Shaders/Lit.shader --unity-project . --inspect inspect.html
```

| Tab                   | Contents                                                         |
| --------------------- | ---------------------------------------------------------------- |
| ShaderLab syntax tree | How the ShaderLab structure was parsed                           |
| HLSL                  | How embedded HLSL code was parsed (declarations in this file)    |
| uniform               | Recognized uniform declarations and types                        |
| Expression types      | Inferred type for each expression                                |
| Macros                | Macros defined during preprocessing                              |
| Properties            | Recognized ShaderLab properties                                  |
| Tokens                | Token stream before macro expansion                              |
| include               | Resolved and unresolved headers                                  |
| Diagnostics           | Diagnostics reported for the file                                |

---

## 10. Option reference

```
shaderlyn <paths...> [options]
```

### General

| Option                    | Description                                                                                                                                                                    |
| ------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `--format <format>`       | Output format: `text` (default) / `json` / `sarif` / `github`                                                                                                                  |
| `--error-on <severity>`   | Return exit code `1` for diagnostics at or above this severity: `info` / `warning` (default) / `error`                                                                         |
| `--min-severity <severity>` | Print only diagnostics at or above this severity: `info` (default) / `warning` / `error`. Exit code still evaluates all diagnostics using `--error-on`. Overrides `report: min-severity` in config |
| `--include-trace <scope>` | Attach include chains to header diagnostics: `first` (default) / `all` / `none` ([Section 4](#tracing-header-diagnostics---include-trace))                                      |
| `-o`, `--output <path>`   | Output file path. Writes to stdout if omitted                                                                                                                                  |
| `--base-path <path>`      | Base directory for relativizing output paths. Defaults to the current working directory                                                                                        |
| `--annotate`              | Also emit GitHub annotations to stdout alongside the primary output                                                                                                            |
| `--fix`                   | Write available fixes to files, then re-analyze and report remaining diagnostics ([Section 8](#8-applying-fixes))                                                              |
| `--fix-dry-run`           | Print fixes as a diff without modifying files. Exits with `1` if fixes are available                                                                                           |
| `--fix-rule <ID[,ID...]>` | Restrict fixes to specific rule IDs. Can be specified multiple times                                                                                                           |
| `--timings`               | Print timing breakdown (parsing, expansion, rules) to stderr                                                                                                                   |
| `--env`                   | Show environment, configuration file, and include resolution (packages for Unity, virtual paths for Unreal) without running analysis ([Section 9](#9-inspecting-analysis))     |
| `--inspect <path>`        | Save analysis internals to a standalone HTML file ([Section 9](#9-inspecting-analysis))                                                                                        |
| `--list-rules`            | List all implemented rules                                                                                                                                                     |
| `--version`               | Print version                                                                                                                                                                  |
| `-h`, `--help`            | Print help                                                                                                                                                                     |

### Analysis settings

| Option                       | Description                                                                                                                                                                |
| ---------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `--environment <name>`       | Target environment: `unity` (default) / `hlsl` / `unreal` / `glsl` / `godot` / `slang` / `wgsl`. Overrides `environment` in config ([Environments](environments.md))       |
| `--include-path <path>`      | Additional `#include` search path. Can be specified multiple times. Only explicitly allowed locations can be read ([Section 5](#additional-include-search-paths))          |
| `--define <NAME[=VALUE]>`    | Predefined macro. Can be specified multiple times                                                                                                                          |
| `--max-symbol-variants <n>`  | Maximum number of symbols to expand individually during analysis (default: `8`). `0` disables expansion                                                                    |

### Unity environment

| Option                         | Description                                                                                                                                                                    |
| ------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `--unity-project <path>`       | Unity project root. Used to resolve package headers ([Unity](environments/unity.md#specifying-the-project))                                                                    |
| `--unity-editor <path>`        | Unity Editor data folder. Auto-detected if omitted ([Unity](environments/unity.md#unity-editor-location))                                                                      |
| `--profile <name>`             | Render pipeline: `urp` (default) / `brp` / `hdrp` ([Unity](environments/unity.md#render-pipeline))                                                                             |
| `--unity-generate <folder>`    | Without running analysis, export required headers and license notices from `Library` and Unity Editor to `<folder>`. Point `unity: generated` here to use them ([Unity](environments/unity.md#analyzing-on-a-machine-without-library-or-unity-editor)) |
| `--yes`                        | Answer "yes" automatically to `--unity-generate` confirmation prompts. Use in non-interactive environments such as CI                                                          |

Passing `--unity-project`, `--unity-editor`, or `--profile` in any non-Unity environment is an error.

### Unreal Engine environment

| Option                         | Description                                                                                                                                                                    |
| ------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `--unreal-generate <folder>`   | Without running analysis, generate build-time uniform buffer declarations and similar files from C++ under `unreal: engine` / `project` into `<folder>`. Point `unreal: generated` here to use them ([Unreal Engine](environments/unreal.md#generating-files-from-c)) |

### Configuration and baseline

| Option                    | Description                                                                        |
| ------------------------- | ---------------------------------------------------------------------------------- |
| `--config <path>`         | Configuration file path. If omitted, searches parent folders for `.shaderlyn.yaml` |
| `--no-config`             | Do not search for a configuration file                                             |
| `--baseline <path>`       | Exclude diagnostics already recorded in the baseline file                          |
| `--write-baseline <path>` | Save current diagnostics as a baseline file                                        |
| `--cache <path>`          | Analysis result cache file. Skips unchanged files                                  |

---

## Related

- [Configuration](configuration.md)
- [Implemented rules](../rules/README.md) / [Rule documentation](../rules/)
- [Writing Custom Rules](../custom-rules/tutorial.md)
- [Troubleshooting](troubleshooting.md)
