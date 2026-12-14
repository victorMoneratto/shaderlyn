using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Rules;

/// <summary>
/// 意味解析の結果 (どこまで検査できたか) を伝えるルールの定義。
/// </summary>
/// <remarks>
/// ここに含まれるルールは、いずれも意味解析の結果 (<c>ShaderCompilation</c>) を必要とする。
/// 意味解析が行われていない場合、これらのルールは<b>何も報告しない</b>。
/// 「検査した結果、問題が無かった」のではなく「検査していない」ため、
/// 何も伝えずに通すと利用者に誤解を与える。その事実は <see cref="IncompleteAnalysis"/> が報告する。
/// </remarks>
internal static class SemanticRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";
    private const string UsageCategory = "Usage";

    /// <summary>依存関係を解決できず、対応検査を実行していない。</summary>
    /// <remarks>
    /// <para>
    /// <b>これは「検査していない」ことを利用者へ伝えるためのルールである。</b>
    /// 検査していないことを伝えないリンタは、
    /// 「指摘が無い＝問題が無い」という誤った安心を与える。
    /// 検査が素通りしていることに気づけないまま CI が緑になり続けるのは、
    /// 誤検出よりも高くつく失敗である。
    /// </para>
    /// <para>
    /// <b>原因を決め打ちしたメッセージにしてはならない。</b>
    /// 多いのは <c>--unity-project</c> の指定漏れだが、
    /// シェーダー自身の構文エラーで検査を見送ることもある。
    /// 後者に「依存関係を解決できないため」と言うと、
    /// 利用者は既に指定してあるオプションを疑って時間を溶かす。
    /// 具体的な原因は報告の際にメッセージへ埋め込む。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor IncompleteAnalysis { get; } = new(
        id: "CF0101",
        title: () => SR.CF0101_Title,
        messageFormat: () => SR.CF0101_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.CF0101_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0101"));

    /// <summary>シンボルの経路を調べきれていない。</summary>
    /// <remarks>
    /// <para>
    /// <b>これも「検査していない」ことを利用者へ伝えるためのルールである。</b>
    /// <c>#pragma shader_feature</c> で宣言したシンボルは C# からも切り替えられるため、
    /// 宣言されたシンボルの経路はいずれも「いつか通るコード」である。
    /// 解析はそのうち <see cref="Shaderlyn.Semantics.SemanticsOptions.MaxSymbolVariants"/> 件までを展開する。
    /// </para>
    /// <para>
    /// 展開しなかった経路のコードは<b>一度も読まれていない</b>。
    /// そこにある構文エラーも、そこでしか使われていないプロパティも見えていない。
    /// 何も伝えずに一部だけ調べると、調べていない箇所を「問題なし」と受け取られる。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor UnexploredSymbols { get; } = new(
        id: "CF0102",
        title: () => SR.CF0102_Title,
        messageFormat: () => SR.CF0102_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.CF0102_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0102"));

    /// <summary>展開が #error に到達した構成。その構成はコンパイルされない。</summary>
    public static DiagnosticDescriptor ErrorConfiguration { get; } = new(
        id: "CF0104",
        title: () => SR.CF0104_Title,
        messageFormat: () => SR.CF0104_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.CF0104_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0104"));

    /// <summary>条件を追えなかった箇所がある。</summary>
    /// <remarks>
    /// <para>
    /// <b>これも「検査していない」ことを伝えるためのルールである。</b>
    /// <c>#if</c> が構文の単位をまたいでいると、
    /// 構成ごとに組み立てた木の対応が取れず、その箇所の出現条件が分からない。
    /// </para>
    /// <para>
    /// 出現条件を根拠にするルール (CF0311 / CF0313 / CF0401) は、
    /// 条件が分からない箇所では報告しない。
    /// <b>報告を見送ったことを、伝えないままにしてはならない。</b>
    /// 指摘が出ないことを「問題が無い」と受け取られる。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor UnresolvedCondition { get; } = new(
        id: "CF0103",
        title: () => SR.CF0103_Title,
        messageFormat: () => SR.CF0103_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.CF0103_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0103"));
}
