using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Rules;

namespace Shaderlyn.Unity.Rules;

/// <summary>
/// ShaderLab 単体で検査できるルールの定義。
/// </summary>
/// <remarks>
/// HLSL 側の情報を必要とするルール (プロパティと uniform の対応など) はここには含まれない。
/// それらは意味解析層が入る M3 以降で追加する。
/// </remarks>
internal static class ShaderLabRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";
    private const string NamingCategory = "Naming";
    private const string UsageCategory = "Usage";

    /// <summary>タグ名のスペルミス。</summary>
    /// <remarks>
    /// <b>未知のタグ名それ自体は報告しない。</b>
    /// タグの名前空間は開かれており、レンダーパイプラインや地形システムなどが
    /// 独自のタグを自由に追加するためである。
    /// 既知のタグに十分近い名前だけを、スペルミスの疑いとして報告する。
    /// </remarks>
    public static DiagnosticDescriptor UnknownTag { get; } = new(
        id: "SL1010",
        title: () => SR.SL1010_Title,
        messageFormat: () => SR.SL1010_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1010_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1010"));

    /// <summary>Pass 名の重複。</summary>
    public static DiagnosticDescriptor DuplicatePassName { get; } = new(
        id: "SL1041",
        title: () => SR.SL1041_Title,
        messageFormat: () => SR.SL1041_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1041_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1041"));

    /// <summary>
    /// タグの値にスペルミスの可能性がある。
    /// </summary>
    /// <remarks>
    /// <b>未知の値それ自体は報告しない。</b>
    /// <c>RenderType</c> のようにプロジェクトが自由な値を付けられるタグがあり、
    /// 一覧に無いことを根拠にすると正しいシェーダーを誤りとして指摘することになる。
    /// 既知の値に十分近いものだけを、スペルミスの疑いとして報告する。
    /// 判定の考え方は <see cref="UnknownTag"/> と同じである。
    /// </remarks>
    public static DiagnosticDescriptor MisspelledTagValue { get; } = new(
        id: "SL1012",
        title: () => SR.SL1012_Title,
        messageFormat: () => SR.SL1012_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1012_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1012"));

    /// <summary>タグの値が不正。</summary>
    public static DiagnosticDescriptor InvalidTagValue { get; } = new(
        id: "SL1011",
        title: () => SR.SL1011_Title,
        messageFormat: () => SR.SL1011_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1011_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1011"));

    /// <summary>半透明描画と深度書き込みの矛盾。</summary>
    public static DiagnosticDescriptor TransparentWithZWrite { get; } = new(
        id: "SL1020",
        title: () => SR.SL1020_Title,
        messageFormat: () => SR.SL1020_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1020_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1020"));

    /// <summary>レンダーステートの値が不正。</summary>
    public static DiagnosticDescriptor InvalidRenderStateValue { get; } = new(
        id: "SL1021",
        title: () => SR.SL1021_Title,
        messageFormat: () => SR.SL1021_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1021_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1021"));

    /// <summary>プロパティ名の命名規約違反。</summary>
    /// <remarks>
    /// アンダースコア始まりのみを検査し、それ以降の綴り方 (PascalCase など) は検査しない。
    /// 適切な綴り方はプロジェクトごとに異なるため、
    /// 設定ファイルで宣言できるユーザー定義ルール (M4) の領分としている。
    /// </remarks>
    public static DiagnosticDescriptor PropertyNamingConvention { get; } = new(
        id: "SL1030",
        title: () => SR.SL1030_Title,
        messageFormat: () => SR.SL1030_MessageFormat,
        category: NamingCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.SL1030_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1030"));

    /// <summary>プロパティ属性の引数が不正。</summary>
    /// <remarks>
    /// 未知の属性名は報告しない。属性は <c>MaterialPropertyDrawer</c> を継承することで
    /// プロジェクトごとに追加できるため、未知であること自体は誤りではない。
    /// </remarks>
    public static DiagnosticDescriptor InvalidAttributeArguments { get; } = new(
        id: "SL1031",
        title: () => SR.SL1031_Title,
        messageFormat: () => SR.SL1031_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1031_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1031"));

    /// <summary>ファイルの先頭に BOM が重なっている。</summary>
    /// <remarks>
    /// Unity 6.6 は BOM (U+FEFF) が 2 つ重なった .shader を読める (2026-10-16 に確かめた)。
    /// ゼロ幅スペースやノーブレークスペースは読めないので、それらは構文エラー (SL0001) にする。
    /// </remarks>
    public static DiagnosticDescriptor DuplicatedByteOrderMark { get; } = new(
        id: "UN0002",
        title: () => SR.UN0002_Title,
        messageFormat: () => SR.UN0002_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.UN0002_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0002"));

    /// <summary>解析の対象外のコードブロックがある。</summary>
    /// <remarks>
    /// <b>読んでいないことを伝えるためのルールである。</b>
    /// 何も報告しないと、検査して問題が無かったのと区別が付かない。
    /// </remarks>
    public static DiagnosticDescriptor UnanalyzedBlock { get; } = new(
        id: "SL0005",
        title: () => SR.SL0005_Title,
        messageFormat: () => SR.SL0005_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.SL0005_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL0005"));

    /// <summary>シェーダー名の構造が不正。</summary>
    public static DiagnosticDescriptor InvalidShaderName { get; } = new(
        id: "SL1040",
        title: () => SR.SL1040_Title,
        messageFormat: () => SR.SL1040_MessageFormat,
        category: NamingCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1040_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1040"));
}
