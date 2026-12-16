# Shaderlyn for Zed

English | [日本語](README.ja.md)

Zed extension that connects Unity ShaderLab, HLSL, GLSL, Godot, Slang, and WGSL files to `shaderlyn-lsp`.

## What it provides

- **ShaderLab syntax support** for `.shader` files (with HLSL and GLSL block injections)
- **HLSL include and compute syntax support** for `.cginc`, `.hlslinc`, `.hlsli`, `.compute`, `.usf`, and `.ush` files (without conflicting with Zed's HLSL extension for `.hlsl`)
- **Language server integration** for `ShaderLab`, `HLSL`, `HLSL Include`, `GLSL`, `Godot Shader`, `Slang`, and `WGSL`:
  - Diagnostics and quick fixes
  - Hover documentation and signature help
  - Completion
  - Cross-file Go to Definition, references, and rename (including `#include` targets and ShaderLab properties)
- **English diagnostics and hover by default** (`"locale": "en"`), overridable per workspace or user in Zed `settings.json`

## Installation (Dev Extension)

1. Build `shaderlyn-lsp` (or download a release binary):

   ```pwsh
   dotnet publish src/Shaderlyn.LanguageServer.App/Shaderlyn.LanguageServer.App.csproj -c Release -r win-x64 -o artifacts/lsp-win-x64
   ```

2. Either put `shaderlyn-lsp` on your `PATH`, or point Zed directly at the executable in your Zed `settings.json`:

   ```json
   {
     "lsp": {
       "shaderlyn": {
         "binary": {
           "path": "C:/path/to/shaderlyn-lsp.exe"
         }
       }
     }
   }
   ```

3. In Zed, open the Command Palette, run **zed: install dev extension**, and select the `editors/zed` folder.

## Changing the language server locale

By default, the extension passes `{"locale": "en"}` in `initializationOptions` so diagnostics, hover popups, and documentation links appear in English. To switch to Japanese, add the following to Zed's `settings.json`:

```json
{
  "lsp": {
    "shaderlyn": {
      "initialization_options": {
        "locale": "ja"
      }
    }
  }
}
```
