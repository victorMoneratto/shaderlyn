# Migrating from 0.3.0 to 0.3.1

[日本語](../../guide/migration-0.3.1.md) | English

This page summarizes what needs to be updated when upgrading from 0.3.0 to 0.3.1.
For the full list of changes, see the [CHANGELOG](../../../CHANGELOG.en.md).

## Contents

- [Migrating from 0.3.0 to 0.3.1](#migrating-from-030-to-031)
  - [Contents](#contents)
  - [Do you need to make changes?](#do-you-need-to-make-changes)
  - [Renumbered rule IDs](#renumbered-rule-ids)
  - [Migration steps](#migration-steps)
    - [Changes not handled by the script](#changes-not-handled-by-the-script)

## Do you need to make changes?

If any of the "0.3.0 ID" values in the table below appear in the following places, you must update them. **0.3.0 IDs are no longer accepted.**

- Suppression comments (such as `// shaderlyn-disable-next-line HL0310`)
- `rules:` in your configuration file
- Baseline files
- CI configurations or scripts that filter output (`text` / `json` / `sarif` / `github`) by rule ID
- Code that references built-in rule IDs, such as custom rule tests

If none of these reference the old IDs, no changes are needed.

If you run 0.3.1 without updating:

- `rules:` in your configuration file: reports `TOOL0003` (warning) on that line, and the setting is not applied
- Suppression comments and baselines: silently stop matching, causing previously suppressed diagnostics to be reported

## Renumbered rule IDs

To share the same diagnostics across C-family languages such as GLSL, rules common to C-family languages were renumbered under the new `CF` prefix.
HLSL-specific rules (`HL0003`, `HL0210`, `HL0211`, `HL0303`, `HL0304`, `HL0345`, `HL0347`, `HL0348`, `HL0349`, `HL0354`) keep their `HL` IDs unchanged (see the [Rule Reference](../rules/README.md)).

| 0.3.0 ID | 0.3.1 ID | Description |
| --- | --- | --- |
| HL0001 | [CF0001](../rules/CF0001.md) | Syntax error |
| HL0002 | [CF0002](../rules/CF0002.md) | Preprocessor error |
| HL0004 | [CF0003](../rules/CF0003.md) | Trailing tokens after `#ifdef` are ignored |
| HL0008 | [CF0004](../rules/CF0004.md) | Macro redefined with a different definition |
| HL0320 | [CF0020](../rules/CF0020.md) | Circular `#include` |
| HL0321 | [CF0021](../rules/CF0021.md) | Unresolved `#include` |
| HL0005 | [CF0101](../rules/CF0101.md) | Some checks were skipped |
| HL0006 | [CF0102](../rules/CF0102.md) | Unexplored symbol paths remain |
| HL0007 | [CF0103](../rules/CF0103.md) | Condition could not be resolved at a location |
| HL0009 | [CF0104](../rules/CF0104.md) | Configuration reaches `#error` |
| HL0330 | [CF0201](../rules/CF0201.md) | Undeclared symbol used in a condition |
| HL0331 | [CF0202](../rules/CF0202.md) | Declared symbol is unused |
| HL0332 | [CF0203](../rules/CF0203.md) | Condition is never true in any configuration |
| HL0301 | [CF0301](../rules/CF0301.md) | Entry point not found |
| HL0310 | [CF0310](../rules/CF0310.md) | Undeclared identifier |
| HL0311 | [CF0311](../rules/CF0311.md) | Called function is not defined in this configuration |
| HL0312 | [CF0312](../rules/CF0312.md) | Nonexistent member |
| HL0313 | [CF0313](../rules/CF0313.md) | Struct member does not exist in this configuration |
| HL0314 | [CF0314](../rules/CF0314.md) | Duplicate symbol declaration |
| HL0315 | [CF0315](../rules/CF0315.md) | Referenced variable is not declared in this configuration |
| HL0340 | [CF0401](../rules/CF0401.md) | Argument cannot be converted to parameter type |
| HL0341 | [CF0402](../rules/CF0402.md) | Wrong number of arguments |
| HL0342 | [CF0403](../rules/CF0403.md) | Cannot write back to `out` parameter |
| HL0343 | [CF0404](../rules/CF0404.md) | Constructor argument mismatch |
| HL0344 | [CF0405](../rules/CF0405.md) | Array argument mismatch |
| HL0346 | [CF0406](../rules/CF0406.md) | Operator cannot be applied to a struct |
| HL0350 | [CF0410](../rules/CF0410.md) | Type mismatch in assignment or initialization |
| HL0351 | [CF0411](../rules/CF0411.md) | Return value does not match return type |
| HL0352 | [CF0412](../rules/CF0412.md) | Wrong number of initializer elements |
| HL0353 | [CF0413](../rules/CF0413.md) | Components are truncated in some configurations |
| HL0360 | [CF0501](../rules/CF0501.md) | Not all code paths return a value |
| HL0370 | [CF0510](../rules/CF0510.md) | Array index out of bounds |
| HL0371 | [CF0511](../rules/CF0511.md) | Integer literal does not fit in 32 bits |

Rule numbers are grouped by the hundreds digit (`CF00xx` syntax and preprocessor, `CF01xx` analysis status, `CF02xx` condition symbols, `CF03xx` declarations and entry points, `CF04xx` calls and types, `CF05xx` control flow and values).
The last two digits do not always match the 0.3.0 ID, so check the table above. Each rule's documentation page also lists its former 0.3.0 ID at the top.

## Migration steps

You can apply the ID updates automatically with [tools/migrate/0.3.1.mjs](../../../tools/migrate/0.3.1.mjs) (runs on Node.js on any OS).
It applies the replacements in the table above to configuration files (`.yaml` / `.yml`), baseline files (`.json`), shader files (suppression comments), and custom rule source files (`.cs`).

1. Commit your project first (the script modifies files in place)
2. Run the script. It updates files under the given directory and prints the modified files (`bin`, `obj`, `.git`, `node_modules`, and `Library` directories are skipped):

   ```sh
   node path/to/0.3.1.mjs <project-directory>
   ```

3. Run analysis with 0.3.1 and verify that your config file produces no `TOOL0003` (unknown rule ID) warnings and that previously suppressed diagnostics do not reappear

### Changes not handled by the script

- **Regex severity overrides** (such as `/HL03.*/: error`). Update these manually because the set of matching IDs changed.
  The script reports the location of any regex key containing `HL`.
  Use `/CF.*/` for C-family rules and `/HL.*/` for HLSL-specific rules
- **Rule IDs inside CI configs or scripts** (such as scripts filtering output by ID). Because the script selects files by extension, it does not modify other file formats
