using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Rules;

/// <summary>意味解析の結果 (どこまで検査できたか) を伝えるルールの定義。</summary>
/// <remarks>
/// ここに含まれるルールは、いずれも意味解析の結果 (<c>ShaderCompilation</c>) を必要とする。
/// 意味解析が行われていない場合、これらのルールは何も報告しない。
/// 「検査した結果、問題が無かった」のではなく「検査していない」ため、
/// 何も伝えずに通すと利用者に誤解を与える。その事実は <see cref="IncompleteAnalysis"/> が報告する。
/// </remarks>
internal static class SemanticRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";
    private const string UsageCategory = "Usage";

    /// <summary>解析に必要な情報が不足し、一部の検査を実行できなかった。</summary>
    /// <remarks>
    /// 未解決の取り込みと構文エラーで対処が異なるため、具体的な原因は報告時に渡す。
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
    /// これも「検査していない」ことを利用者へ伝えるためのルールである。
    /// <c>#pragma shader_feature</c> で宣言したシンボルは C# からも切り替えられるため、
    /// 宣言されたシンボルの経路はいずれも「いつか通るコード」である。
    /// 解析はそのうち <see cref="Shaderlyn.Semantics.SemanticsOptions.MaxSymbolVariants"/> 件までを展開する。
    /// </para>
    /// <para>
    /// 展開しなかった経路のコードは一度も読まれていない。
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
    /// これも「検査していない」ことを伝えるためのルールである。
    /// <c>#if</c> が構文の単位をまたいでいると、
    /// 構成ごとに組み立てた木の対応が取れず、その箇所の出現条件が分からない。
    /// </para>
    /// <para>
    /// 出現条件を根拠にするルール (CF0311 / CF0313 / CF0401) は、
    /// 条件が分からない箇所では報告しない。
    /// 報告を見送ったことを、伝えないままにしてはならない。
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
