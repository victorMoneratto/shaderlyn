# Documentation Map

[日本語](../README.md) | English

This page organizes Shaderlyn's documentation by audience. Start with the path that matches what you want to do.

## For tool users

1. [CLI usage](guide/cli-usage.md) — installation, running analysis, reading output, and options
2. [Configuration](guide/configuration.md) — `.shaderlyn.yaml` and suppression comments
3. [Environments](guide/environments.md) — Unity, plain HLSL (DXC), Unreal Engine, GLSL, Godot, Slang, WGSL, and custom engines
   - [Unity](guide/environments/unity.md) / [Plain HLSL](guide/environments/hlsl.md) / [Unreal Engine](guide/environments/unreal.md) / [GLSL](guide/environments/glsl.md) / [Godot](guide/environments/godot.md) / [Slang](guide/environments/slang.md) / [WGSL](guide/environments/wgsl.md)
4. [Rules](rules/README.md) — list of built-in rules and per-rule explanations

### Upgrading versions

- [Migrating from 0.1 to 0.2](guide/migration-0.2.md) — updating configuration files and custom rules
- [Migrating from 0.2.0 to 0.2.1](guide/migration-0.2.1.md) — updating renamed rule IDs
- [Migrating from 0.2.1 to 0.3.0](guide/migration-0.3.0.md) — updating custom rule types and namespaces
- [Migrating from 0.3.0 to 0.3.1](guide/migration-0.3.1.md) — shared C-family rule ID changes (`HL` → `CF`)

### As needed

- [CI setup](guide/ci-setup.md) — running per pull request on a GitHub Actions self-hosted runner
- [Conditional compilation](guide/conditional-compilation.md) — how `#ifdef` branches are analyzed, what to do on `CF0102` / `CF0103`, and implementation details in the appendix
- [VS Code extension](../../editors/vscode/README.md) — installation, features, and settings
- [Visual Studio extension](../../editors/visualstudio/README.md) — Visual Studio 2022 (17.14+) and 2026: installation, features, using with HLSL Tools, and settings
- [Rider plugin](../../editors/rider/README.md) — Rider 2026.3+: diagnostics, quick fixes, installation, and settings
- [Troubleshooting](guide/troubleshooting.md) — find causes and fixes by symptom

## For custom rule authors

For writing project-specific conventions as C# rules and running them in the CLI or editors.

1. [Writing custom rules (tutorial)](custom-rules/tutorial.md) — from setting up a project to running your first rule in the CLI and editors
2. [Custom rule authoring guide](custom-rules/guide.md) — inspecting ShaderLab, aggregating across files, using the semantic model, and design principles
3. [Custom rule cookbook](custom-rules/cookbook.md) — ready-to-use and adaptable examples
4. [Rule API reference](custom-rules/api-reference.md) — reference of public types and members

## For contributors

For developers modifying Shaderlyn itself.

1. [Contributing](../../CONTRIBUTING.en.md) — building, testing, and what is required when adding a rule
2. [Analysis pipeline](internals/architecture.md) — how the CLI and language server process files and produce diagnostics
3. [Design decisions](internals/design-decisions.md) — why the codebase is built this way and rejected alternatives

## Documentation layout

| Location | Contents |
| --- | --- |
| `docs/guide/` | Guides for tool users (Japanese) |
| `docs/custom-rules/` | Guides and references for custom rule authors (Japanese) |
| `docs/rules/` | Per-rule documentation (Japanese). Diagnostic help links point here, so filenames must remain the rule IDs |
| `docs/internals/` | Architecture and design notes for contributors (Japanese) |
| `docs/en/` | English translations mirroring `docs/` (`guide/`, `custom-rules/`, `rules/`, `internals/`) |
| `docs/releases/` | Bilingual release notes for GitHub Releases |
| `docs/images/` | Images shared across documentation |
