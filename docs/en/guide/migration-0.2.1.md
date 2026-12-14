# Migrating from 0.2.0 to 0.2.1

[日本語](../../guide/migration-0.2.1.md) | English

This page summarizes what needs to be updated when upgrading from 0.2.0 to 0.2.1.
For the full list of changes, see the [CHANGELOG](../../../CHANGELOG.en.md).

> In 0.3.1, rules shared across C-family languages were renumbered from `HL` to `CF`. The `HL` IDs on this page are from before that change.
> For the current IDs, see the mapping table in [Migrating from 0.3.0 to 0.3.1](migration-0.3.1.md).

## Contents

- [Migrating from 0.2.0 to 0.2.1](#migrating-from-020-to-021)
  - [Contents](#contents)
  - [Do you need to make changes?](#do-you-need-to-make-changes)
  - [Renamed rule IDs](#renamed-rule-ids)
    - [How to update](#how-to-update)
  - [New diagnostics](#new-diagnostics)
  - [Changed diagnostics](#changed-diagnostics)
  - [Cache](#cache)

## Do you need to make changes?

If any of the "Old ID" values in the table below appear in the following places, you must update them. The old IDs are no longer accepted:

- Suppression comments (such as `// shaderlyn-disable-next-line SL1055`)
- `rules:` in your configuration file
- Baseline files
- CI configurations or scripts that filter output (`text` / `json` / `sarif` / `github`) by rule ID

If none of these reference the old IDs, no changes are needed.

## Renamed rule IDs

Rule ID prefixes were standardized: `HL` is for checks that apply to all environments, `SL` is for ShaderLab, and `UN` is for Unity-specific behavior (shader compilers, preprocessor, and file loading). See the [Rule Reference](../rules/README.md).

| Old ID | New ID | Description |
| --- | --- | --- |
| SL0002 | [HL0005](../rules/CF0101.md) | Some checks were skipped |
| SL0003 | [HL0006](../rules/CF0102.md) | Unexplored symbol paths remain |
| SL0004 | [HL0007](../rules/CF0103.md) | Condition could not be resolved at a location |
| SL1056 | [UN0001](../rules/UN0001.md) | Unity cannot load UTF-16 files |
| SL1055 | [UN0101](../rules/UN0101.md) | `#pragma once` has no effect in Unity |
| SL1050 | [UN0201](../rules/UN0201.md) | Compiler directive is ignored |
| SL1051 | [UN0202](../rules/UN0202.md) | Notice about compiler selection directives |
| SL1053 | [UN0203](../rules/UN0203.md) | Compiler directive stops working on DX11 |
| SL1054 | [UN0204](../rules/UN0204.md) | Compiler selection changes by Unity version |
| SL1052 | [UN0205](../rules/UN0205.md) | `half` in a constant buffer in a pass with 16-bit types enabled |
| HL0302 | [UN0301](../rules/UN0301.md) | Missing shader stage directive |

In the Unreal Engine environment, when the only missing files are engine-generated files, [UE0001](../rules/UE0001.md) / [UE0002](../rules/UE0002.md) are reported instead of `SL0002`. If you previously referenced `SL0002` for this case, update it to those IDs.

### How to update

Replace the old IDs in suppression comments and configuration files. For example, in Git Bash or Linux (make sure you have a clean working tree so you can review the diff):

```bash
grep -rlE 'SL000[234]|SL105[0-6]|HL0302' Assets .shaderlyn.yaml | xargs sed -i -E \
  -e 's/SL0002/HL0005/g; s/SL0003/HL0006/g; s/SL0004/HL0007/g' \
  -e 's/HL0302/UN0301/g; s/SL1050/UN0201/g; s/SL1051/UN0202/g; s/SL1052/UN0205/g' \
  -e 's/SL1053/UN0203/g; s/SL1054/UN0204/g; s/SL1055/UN0101/g; s/SL1056/UN0001/g'
```

The easiest way to update a baseline is to regenerate it. If you want to freeze the current diagnostics with 0.2.1, re-run `--write-baseline`:

```bash
shaderlyn Assets --unity-project . --write-baseline .shaderlyn-baseline.json
```

Note that regenerating the baseline will also freeze any newly reported diagnostics listed under "New diagnostics" and "Changed diagnostics" below.
If you want to keep only the previously frozen diagnostics, replace the IDs inside the baseline file using the same substitutions above.

## New diagnostics

These rules were added in 0.2.1 and may be reported on existing shaders:

| ID | Severity | Description |
| --- | --- | --- |
| [HL0303](../rules/HL0303.md) | Warning | Entry-point function is declared inside a `cbuffer` (when compiled by FXC) |
| [HL0304](../rules/HL0304.md) | Error | Entry-point function is declared inside a `cbuffer` (when compiled by DXC) |
| [UN0002](../rules/UN0002.md) | Warning | Duplicate BOM at the start of a `.shader` file (previously an `SL0001` error in 0.2.0) |
| [UN0102](../rules/UN0102.md) | Warning | `#include` inside a header was resolved relative to the shader rather than the header (previously an `HL0321` error in 0.2.0) |
| [UE0001](../rules/UE0001.md) / [UE0002](../rules/UE0002.md) | Info | Unreal Engine: declaration checks skipped because generated files are missing (previously `SL0002` in 0.2.0) |

## Changed diagnostics

Several behaviors were updated to match Unity more accurately, so reported diagnostics may differ from 0.2.0:

- **Shared include blocks (`HLSLINCLUDE` / `CGINCLUDE`)**: All blocks of the same kind in a file are concatenated in file order and prepended to every matching code block (including blocks written after a `Pass` or in another `SubShader`). `CGINCLUDE` is not injected into `HLSLPROGRAM`, and `HLSLINCLUDE` is not injected into `CGPROGRAM`.
  False-positive undeclared identifier errors (`HL0310`) from 0.2.0 may disappear, while genuine errors from mixing `CGINCLUDE` with `HLSLPROGRAM` may now be caught
- **Multiple Passes including the same header**: When one `Pass` declared a keyword and another did not, and both included the same header, 0.2.0 could report false `HL0310` / `HL0360` diagnostics. These are no longer reported
- **`#include` inside headers**: If a header cannot be found relative to the including header, Shaderlyn now falls back to resolving it relative to the `.shader` file (with a `UN0102` warning). Some `HL0321` errors from 0.2.0 may disappear
- **Leading non-breaking space (`U+00A0`) in `.shader` files**: Unity treats this as a syntax error, so Shaderlyn now reports `SL0001` (0.2.0 missed it)
- **Unity 6.3.26f1 and later Editors**: Built-in headers (such as `UnityCG.cginc`) are now loaded from `Editor/Data/Resources/CGIncludes`.
  `CGPROGRAM` shaders that previously failed with `TOOL0004` in 0.2.0 are now analyzed, which may surface additional diagnostics
- **Diagnostics inside included headers**: An include-origin trace line is now appended below the message. Scripts that parse text output should account for the extra line (use `--include-trace none` to omit it)

## Cache

The cache format (`--cache`) changed. Existing 0.2.0 caches are ignored, all files are re-analyzed, and the cache is rewritten in the new format automatically. You do not need to delete it manually.
