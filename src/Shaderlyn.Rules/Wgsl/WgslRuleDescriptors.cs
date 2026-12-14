using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Rules.Wgsl;

/// <summary>
/// WGSL にしか無いルール (WG) の定義。
/// </summary>
/// <remarks>
/// どれも naga 30 (wgpu の WGSL のコンパイラ) が誤りにするもので、naga に読ませて確かめた。
/// 番号は、同じ種類の GLSL のルール (GL) にそろえる (拡張は GL0001 と WG0001)。
/// </remarks>
internal static class WgslRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";

    /// <summary>enable していない拡張の機能を使った。</summary>
    public static DiagnosticDescriptor ExtensionNotEnabled { get; } = new(
        id: "WG0001",
        title: () => SR.WG0001_Title,
        messageFormat: () => SR.WG0001_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0001_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0001"));

    /// <summary>書き込めない値に書き込んだ。</summary>
    public static DiagnosticDescriptor NotWritable { get; } = new(
        id: "WG0309",
        title: () => SR.WG0309_Title,
        messageFormat: () => SR.WG0309_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0309_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0309"));

    /// <summary>存在しない拡張の名前。</summary>
    public static DiagnosticDescriptor UnknownExtension { get; } = new(
        id: "WG0003",
        title: () => SR.WG0003_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0003_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0003"));

    /// <summary>そのステージでは使えない。</summary>
    public static DiagnosticDescriptor NotAvailableInStage { get; } = new(
        id: "WG0002",
        title: () => SR.WG0002_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0002_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0002"));

    /// <summary>エントリポイントの形が正しくない。</summary>
    public static DiagnosticDescriptor InvalidEntryPoint { get; } = new(
        id: "WG0322",
        title: () => SR.WG0322_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0322_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0322"));

    /// <summary>属性をその場所に書けない。</summary>
    public static DiagnosticDescriptor AttributeNotAllowed { get; } = new(
        id: "WG0101",
        title: () => SR.WG0101_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0101_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0101"));

    /// <summary>@must_use の関数の戻り値を使っていない。</summary>
    public static DiagnosticDescriptor UnusedMustUseResult { get; } = new(
        id: "WG0338",
        title: () => SR.WG0338_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0338_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0338"));

    /// <summary>メモリの配置の指定が正しくない。</summary>
    public static DiagnosticDescriptor InvalidLayout { get; } = new(
        id: "WG0103",
        title: () => SR.WG0103_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0103_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0103"));

    /// <summary>型が大きすぎる。</summary>
    public static DiagnosticDescriptor TypeTooLarge { get; } = new(
        id: "WG0339",
        title: () => SR.WG0339_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0339_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0339"));

    /// <summary>演算子を使えない型の組。</summary>
    public static DiagnosticDescriptor OperatorNotApplicable { get; } = new(
        id: "WG0301",
        title: () => SR.WG0301_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0301_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0301"));

    /// <summary>組み込み関数と値の作成に、実引数の型に合う形が無い。</summary>
    public static DiagnosticDescriptor NoMatchingBuiltin { get; } = new(
        id: "WG0302",
        title: () => SR.WG0302_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0302_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0302"));

    /// <summary>定数式でなければならない実引数に、実行時の値を渡した。</summary>
    public static DiagnosticDescriptor ConstantArgumentRequired { get; } = new(
        id: "WG0303",
        title: () => SR.WG0303_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0303_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0303"));

    /// <summary>添字が範囲の外か、整数でない。</summary>
    public static DiagnosticDescriptor IndexOutOfRange { get; } = new(
        id: "WG0307",
        title: () => SR.WG0307_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0307_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0307"));

    /// <summary>配列の大きさが正しくない。</summary>
    public static DiagnosticDescriptor InvalidArraySize { get; } = new(
        id: "WG0308",
        title: () => SR.WG0308_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0308_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0308"));

    /// <summary>条件が bool でない。</summary>
    public static DiagnosticDescriptor ConditionNotBool { get; } = new(
        id: "WG0311",
        title: () => SR.WG0311_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0311_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0311"));

    /// <summary>数が型に収まらない。</summary>
    public static DiagnosticDescriptor ValueOutOfRange { get; } = new(
        id: "WG0315",
        title: () => SR.WG0315_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0315_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0315"));

    /// <summary>定数式が要るところに、実行時の値を書いた。</summary>
    public static DiagnosticDescriptor ConstantExpressionRequired { get; } = new(
        id: "WG0317",
        title: () => SR.WG0317_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0317_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0317"));

    /// <summary>関数が自分自身を呼ぶ。</summary>
    public static DiagnosticDescriptor RecursiveCall { get; } = new(
        id: "WG0332",
        title: () => SR.WG0332_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0332_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0332"));

    /// <summary>シフトの量か、定数の演算の結果が型の範囲を超えた。</summary>
    public static DiagnosticDescriptor ArithmeticOverflow { get; } = new(
        id: "WG0336",
        title: () => SR.WG0336_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0336_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0336"));

    /// <summary>const_assert の条件が偽。</summary>
    public static DiagnosticDescriptor ConstAssertFailed { get; } = new(
        id: "WG0337",
        title: () => SR.WG0337_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0337_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0337"));

    /// <summary>型引数が正しくない。</summary>
    public static DiagnosticDescriptor InvalidTypeArgument { get; } = new(
        id: "WG0324",
        title: () => SR.WG0324_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0324_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0324"));

    /// <summary>その宣言には使えない型。</summary>
    public static DiagnosticDescriptor InvalidTypeForDeclaration { get; } = new(
        id: "WG0403",
        title: () => SR.WG0403_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0403_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0403"));

    /// <summary>アドレスを取れない値の <c>&amp;</c> を取った。</summary>
    public static DiagnosticDescriptor NotAddressable { get; } = new(
        id: "WG0330",
        title: () => SR.WG0330_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.WG0330_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("WG0330"));
}
