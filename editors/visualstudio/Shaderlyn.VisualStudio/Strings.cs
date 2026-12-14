using System.ComponentModel;
using System.Globalization;

namespace Shaderlyn.VisualStudio;

/// <summary>
/// Visual Studio 拡張の画面・メッセージの文字列を、Visual Studio の表示言語に合わせて返す。
/// </summary>
internal static class Strings
{
    public const string CategoryLanguageServer = nameof(CategoryLanguageServer);
    public const string ServerPathDisplayName = nameof(ServerPathDisplayName);
    public const string ServerPathDescription = nameof(ServerPathDescription);
    public const string LocaleDisplayName = nameof(LocaleDisplayName);
    public const string LocaleDescription = nameof(LocaleDescription);

    private static bool IsJapanese =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ja", StringComparison.OrdinalIgnoreCase);

    /// <summary>キーに対応する文字列を返す。</summary>
    /// <param name="key">文字列のキー。</param>
    /// <returns>現在の表示言語に合わせた文字列。</returns>
    public static string Get(string key) => key switch
    {
        CategoryLanguageServer => Select("Language server", "言語サーバー"),
        ServerPathDisplayName => Select("Executable", "実行ファイル"),
        ServerPathDescription => Select(
            "Path to the language server executable (shaderlyn-lsp.exe). When empty, the bundled executable is used. Changing this restarts the language server.",
            "起動する言語サーバー (shaderlyn-lsp.exe) のパス。空の場合は、拡張機能に同梱したものを使います。変更すると言語サーバーを起動し直します。"),
        LocaleDisplayName => Select("Language", "表示言語"),
        LocaleDescription => Select(
            "Display language for language server diagnostics and messages (auto, en, or ja). When set to auto, follows the Visual Studio UI language. Changing this restarts the language server.",
            "言語サーバーの診断やメッセージの表示言語 (auto / en / ja)。auto の場合は Visual Studio の表示言語に合わせます。変更すると言語サーバーを起動し直します。"),
        _ => key,
    };

    /// <summary>設定の言語サーバーが見つからなかったときの警告メッセージ。</summary>
    /// <param name="server">見つからなかった実行ファイルのパス。</param>
    /// <returns>表示するメッセージ。</returns>
    public static string MissingConfiguredServer(string server) => Select(
        $"The configured language server was not found, so the bundled one will be used.\n\n{server}\n\n"
        + "Check \"Executable\" under Tools > Options > Shaderlyn.",
        $"設定の言語サーバーが見つからないため、拡張機能に同梱したものを使います。\n\n{server}\n\n"
        + "ツール > オプション > Shaderlyn の「実行ファイル」を確認してください。");

    private static string Select(string english, string japanese) => IsJapanese ? japanese : english;
}

/// <summary>表示言語に応じたカテゴリ名を返す属性。</summary>
internal sealed class LocalizedCategoryAttribute(string key) : CategoryAttribute(key)
{
    /// <inheritdoc/>
    protected override string GetLocalizedString(string value) => Strings.Get(value);
}

/// <summary>表示言語に応じた表示名を返す属性。</summary>
internal sealed class LocalizedDisplayNameAttribute(string key) : DisplayNameAttribute
{
    /// <inheritdoc/>
    public override string DisplayName => Strings.Get(key);
}

/// <summary>表示言語に応じた説明を返す属性。</summary>
internal sealed class LocalizedDescriptionAttribute(string key) : DescriptionAttribute
{
    /// <inheritdoc/>
    public override string Description => Strings.Get(key);
}
