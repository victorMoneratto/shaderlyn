# Shaderlyn for Zed

[English](README.md) | 日本語

Unity ShaderLab・HLSL・GLSL・Godot・Slang・WGSL を `shaderlyn-lsp` に接続する Zed 拡張です。

## 主な機能

- `.shader` ファイル向けの **ShaderLab 構文ハイライト** (HLSL / GLSL ブロックのインジェクションに対応)
- `.cginc` / `.hlslinc` / `.hlsli` / `.compute` / `.usf` / `.ush` 向けの **HLSL 構文ハイライト** (Zed の HLSL 拡張が担当する `.hlsl` とは競合しません)
- `ShaderLab` / `HLSL` / `HLSL Include` / `GLSL` / `Godot Shader` / `Slang` / `WGSL` での **LSP 連携**:
  - 診断とクイックフィックス
  - ホバーとシグネチャヘルプ
  - 補完
  - ファイルをまたいだ定義へ移動・参照検索・名前変更 (`#include` 先や ShaderLab プロパティを含む)

## インストール (開発用拡張)

1. `shaderlyn-lsp` をビルド (またはリリースバイナリを取得) します。

   ```pwsh
   dotnet publish src/Shaderlyn.LanguageServer.App/Shaderlyn.LanguageServer.App.csproj -c Release -r win-x64 -o artifacts/lsp-win-x64
   ```

2. `shaderlyn-lsp` に `PATH` を通すか、Zed の `settings.json` で実行ファイルのパスを指定します。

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

3. Zed のコマンドパレットで **zed: install dev extension** を実行し、`editors/zed` フォルダを選択します。

## 表示言語の切り替え

既定では `initializationOptions` に `{"locale": "en"}` を渡して英語で表示します。日本語に切り替えるには Zed の `settings.json` に次を追加してください。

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
