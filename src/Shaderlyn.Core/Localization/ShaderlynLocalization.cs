namespace Shaderlyn.Core.Localization;

/// <summary>
/// 現在の非同期コンテキストまたはプロセス全体の表示言語を管理する。
/// </summary>
/// <remarks>
/// Native AOT と <c>InvariantGlobalization</c> 環境でもリフレクションやサテライトアセンブリに
/// 依存せず言語を切り替えられるよう、<see cref="AsyncLocal{T}"/> とプロセス既定値の二段で保持する。
/// </remarks>
public static class ShaderlynLocalization
{
    /// <summary>表示言語を指定する環境変数の名前。</summary>
    public const string EnvironmentVariableName = "SHADERLYN_LANG";

    private static readonly AsyncLocal<ShaderlynLanguage?> AmbientLanguage = new();
    private static int _defaultLanguage = (int)ShaderlynLanguage.Japanese;

    /// <summary>
    /// 非同期コンテキストで上書きされていないときに使う既定の表示言語。
    /// </summary>
    public static ShaderlynLanguage DefaultLanguage
    {
        get => (ShaderlynLanguage)Volatile.Read(ref _defaultLanguage);
        set => Volatile.Write(ref _defaultLanguage, (int)value);
    }

    /// <summary>
    /// 現在の呼び出し文脈で有効な表示言語。
    /// </summary>
    public static ShaderlynLanguage CurrentLanguage => AmbientLanguage.Value ?? DefaultLanguage;

    /// <summary>
    /// スコープの間だけ現在の非同期コンテキストの表示言語を切り替える。
    /// </summary>
    /// <param name="language">適用する言語。</param>
    /// <returns>破棄すると元の言語へ戻すスコープ。</returns>
    public static IDisposable Use(ShaderlynLanguage language)
    {
        ShaderlynLanguage? previous = AmbientLanguage.Value;
        AmbientLanguage.Value = language;
        return new LanguageScope(previous);
    }

    /// <summary>
    /// 言語タグ (<c>ja</c>、<c>ja-JP</c>、<c>en</c>、<c>en-US</c> など) を解析する。
    /// </summary>
    /// <param name="value">解析する文字列。</param>
    /// <param name="language">解析できた言語。</param>
    /// <returns>対応している言語なら <see langword="true"/>。</returns>
    public static bool TryParseLanguage(string? value, out ShaderlynLanguage language)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            language = default;
            return false;
        }

        string trimmed = value.Trim();
        int encodingIndex = trimmed.IndexOf('.', StringComparison.Ordinal);
        if (encodingIndex >= 0)
        {
            trimmed = trimmed[..encodingIndex];
        }

        int modifierIndex = trimmed.IndexOf('@', StringComparison.Ordinal);
        if (modifierIndex >= 0)
        {
            trimmed = trimmed[..modifierIndex];
        }

        int separatorIndex = trimmed.IndexOfAny(['-', '_']);
        string primary = separatorIndex >= 0 ? trimmed[..separatorIndex] : trimmed;

        if (primary.Equals("ja", StringComparison.OrdinalIgnoreCase)
            || primary.Equals("jp", StringComparison.OrdinalIgnoreCase)
            || primary.Equals("japanese", StringComparison.OrdinalIgnoreCase))
        {
            language = ShaderlynLanguage.Japanese;
            return true;
        }

        if (primary.Equals("en", StringComparison.OrdinalIgnoreCase)
            || primary.Equals("english", StringComparison.OrdinalIgnoreCase))
        {
            language = ShaderlynLanguage.English;
            return true;
        }

        language = default;
        return false;
    }

    /// <summary>
    /// 環境変数 <see cref="EnvironmentVariableName"/> から表示言語を読み取る。
    /// </summary>
    /// <returns>設定があり認識できればその言語。無ければ <see langword="null"/>。</returns>
    public static ShaderlynLanguage? FromEnvironment()
    {
        string? value = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        return TryParseLanguage(value, out ShaderlynLanguage language) ? language : null;
    }

    private sealed class LanguageScope(ShaderlynLanguage? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            AmbientLanguage.Value = previous;
        }
    }
}
