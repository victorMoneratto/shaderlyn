using System.Globalization;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Shaderlyn.VisualStudio;

/// <summary>
/// 設定のページ (<see cref="ShaderlynOptionsPage"/>) の値を、言語サーバーのクライアントに渡す。
/// </summary>
internal static class ShaderlynOptions
{
    /// <summary>設定が変更されたとき (OK か適用を押したとき) に起きる。</summary>
    public static event EventHandler? Changed;

    /// <summary>設定のページの値を読む。</summary>
    /// <returns>実行ファイルのパスと表示言語の設定。</returns>
    public static async Task<(string? ServerPath, string? Locale)> GetSettingsAsync()
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

        if (await AsyncServiceProvider.GlobalProvider.GetServiceAsync(typeof(SVsShell)) is not IVsShell shell)
        {
            return (null, null);
        }

        Guid guid = new(ShaderlynPackage.PackageGuid);

        if (ErrorHandler.Failed(shell.LoadPackage(ref guid, out IVsPackage loaded)) || loaded is not ShaderlynPackage package)
        {
            return (null, null);
        }

        ShaderlynOptionsPage page = (ShaderlynOptionsPage)package.GetDialogPage(typeof(ShaderlynOptionsPage));
        string? serverPath = string.IsNullOrWhiteSpace(page.ServerPath) ? null : page.ServerPath.Trim().Trim('"');
        return (serverPath, page.Locale);
    }

    /// <summary>
    /// 言語サーバーの <c>initializationOptions.locale</c> に渡す言語タグを決める。
    /// </summary>
    /// <param name="configuredLocale">オプション画面の <see cref="ShaderlynOptionsPage.Locale"/>。</param>
    /// <returns><c>en</c>・<c>ja</c>、または Visual Studio の UI カルチャ名。</returns>
    public static string ResolveLocale(string? configuredLocale)
    {
        string? trimmed = configuredLocale?.Trim();

        if (string.Equals(trimmed, "en", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        if (string.Equals(trimmed, "ja", StringComparison.OrdinalIgnoreCase))
        {
            return "ja";
        }

        return CultureInfo.CurrentUICulture.Name;
    }

    /// <summary>設定が変更されたことを知らせる。</summary>
    public static void NotifyChanged() => Changed?.Invoke(null, EventArgs.Empty);
}
