# Shaderlyn

Custom rule library for [Shaderlyn](https://github.com/OmojiP/shaderlyn), a static analyzer for Unity, plain HLSL (DXC), Unreal Engine, GLSL, Godot, Slang, and WGSL shaders.

Write project-specific conventions as C# rules and build a CLI or language server that runs them alongside the built-in rules.
If you only want to run Shaderlyn as an analysis tool, you do not need these NuGet packages. Download the prebuilt executables from the [releases page](https://github.com/OmojiP/shaderlyn/releases) instead.

| Package | Purpose |
| --- | --- |
| `Shaderlyn.Semantics` | Write rules: `ShaderRuleAnalyzer` and the semantic model |
| `Shaderlyn.Unity` | Write rules inspecting Unity-specific info: `Properties`, `Pass`, and render pipeline profiles (`compilation.GetUnity()`) |
| `Shaderlyn.Unreal` | Use the Unreal Engine environment in a custom host: virtual path resolution (`UnrealVirtualPathResolver`) and options (`UnrealOptions`) |
| `Shaderlyn.Testing` | Test rules: `ShaderRuleVerifier` |
| `Shaderlyn.Cli` | Build a CLI including custom rules: `Program.RunAsync` |
| `Shaderlyn.LanguageServer` | Build a language server including custom rules: `ShaderLanguageServer` |

Other packages (such as `Shaderlyn.Core`) are pulled in transitively by the packages above.

- [Writing custom rules (tutorial)](https://github.com/OmojiP/shaderlyn/blob/main/docs/en/custom-rules/tutorial.md)
- [Custom rule cookbook](https://github.com/OmojiP/shaderlyn/blob/main/docs/en/custom-rules/cookbook.md)
- [Rule API reference](https://github.com/OmojiP/shaderlyn/blob/main/docs/en/custom-rules/api-reference.md)
