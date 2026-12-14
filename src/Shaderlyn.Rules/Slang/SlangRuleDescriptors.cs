using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Rules.Slang;

/// <summary>
/// Slang にしか無いルール (SG) の定義。
/// </summary>
/// <remarks>
/// どれも slangc 2026.19 が誤りにするもので、slangc に読ませて確かめた。
/// 番号は、同じ種類の GLSL のルール (GL) にそろえる。
/// </remarks>
internal static class SlangRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";

    /// <summary>リテラルの書き方が正しくない。</summary>
    public static DiagnosticDescriptor InvalidLiteral { get; } = new(
        id: "SG0004",
        title: () => SR.SG0004_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0004_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0004"));

    /// <summary>UTF-8 として読めないバイト。</summary>
    public static DiagnosticDescriptor InvalidUtf8 { get; } = new(
        id: "SG0005",
        title: () => SR.SG0005_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0005_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0005"));

    /// <summary>その場所に書けない宣言。</summary>
    public static DiagnosticDescriptor DeclarationNotAllowed { get; } = new(
        id: "SG0101",
        title: () => SR.SG0101_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0101_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0101"));

    /// <summary>修飾子をその宣言に書けない。</summary>
    public static DiagnosticDescriptor ModifierNotAllowed { get; } = new(
        id: "SG0102",
        title: () => SR.SG0102_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0102_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0102"));

    /// <summary>レジスタの書き方が正しくないか、種類が資源の型と合わない。</summary>
    public static DiagnosticDescriptor RegisterMismatch { get; } = new(
        id: "SG0103",
        title: () => SR.SG0103_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0103_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0103"));

    /// <summary>形の合わない値どうしの演算子。</summary>
    public static DiagnosticDescriptor WrongOperandTypes { get; } = new(
        id: "SG0301",
        title: () => SR.SG0301_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0301_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0301"));

    /// <summary>書き換えられないメソッドの中で、フィールドに書き込んだ。</summary>
    public static DiagnosticDescriptor NotWritable { get; } = new(
        id: "SG0309",
        title: () => SR.SG0309_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0309_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0309"));

    /// <summary>条件がスカラーでない。</summary>
    public static DiagnosticDescriptor ScalarConditionExpected { get; } = new(
        id: "SG0311",
        title: () => SR.SG0311_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0311_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0311"));

    /// <summary>static const の初期値が定数式でない。</summary>
    public static DiagnosticDescriptor StaticConstNotConstant { get; } = new(
        id: "SG0316",
        title: () => SR.SG0316_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0316_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0316"));

    /// <summary>配列にできない型の配列。</summary>
    public static DiagnosticDescriptor ArrayOfNonAddressable { get; } = new(
        id: "SG0403",
        title: () => SR.SG0403_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0403_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0403"));

    /// <summary>資源を包めない型に資源を入れた。</summary>
    public static DiagnosticDescriptor ResourceInContainer { get; } = new(
        id: "SG0404",
        title: () => SR.SG0404_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0404_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0404"));

    /// <summary>フィールドにできない型。</summary>
    public static DiagnosticDescriptor ReferenceField { get; } = new(
        id: "SG0406",
        title: () => SR.SG0406_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0406_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0406"));

    /// <summary>テクスチャの要素にできない型。</summary>
    public static DiagnosticDescriptor InvalidTexelType { get; } = new(
        id: "SG0405",
        title: () => SR.SG0405_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0405_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0405"));

    /// <summary>[NoDiscard] の関数の戻り値を捨てた。</summary>
    public static DiagnosticDescriptor DiscardedResult { get; } = new(
        id: "SG0338",
        title: () => SR.SG0338_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0338_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0338"));

    /// <summary>取り除かれた宣言を使った。</summary>
    public static DiagnosticDescriptor RemovedDeclaration { get; } = new(
        id: "SG0341",
        title: () => SR.SG0341_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0341_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0341"));

    /// <summary>インターフェイスの適合が循環している。</summary>
    public static DiagnosticDescriptor CyclicConformance { get; } = new(
        id: "SG0342",
        title: () => SR.SG0342_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0342_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0342"));

    /// <summary>アクセスできない宣言を使った。</summary>
    public static DiagnosticDescriptor NotAccessible { get; } = new(
        id: "SG0401",
        title: () => SR.SG0401_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0401_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0401"));

    /// <summary>可視性の書き方が正しくない。</summary>
    public static DiagnosticDescriptor InvalidVisibility { get; } = new(
        id: "SG0402",
        title: () => SR.SG0402_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0402_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0402"));

    /// <summary>定数の初期値が、自分自身に依っている。</summary>
    public static DiagnosticDescriptor CyclicConstant { get; } = new(
        id: "SG0317",
        title: () => SR.SG0317_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0317_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0317"));

    /// <summary>switch と break / continue の書き方の誤り。</summary>
    public static DiagnosticDescriptor SwitchStatement { get; } = new(
        id: "SG0321",
        title: () => SR.SG0321_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0321_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0321"));

    /// <summary>属性の値が正しくない。</summary>
    public static DiagnosticDescriptor InvalidAttributeValue { get; } = new(
        id: "SG0304",
        title: () => SR.SG0304_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0304_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0304"));

    /// <summary>初期値の無い static const。</summary>
    public static DiagnosticDescriptor StaticConstWithoutInitializer { get; } = new(
        id: "SG0318",
        title: () => SR.SG0318_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0318_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0318"));

    /// <summary>その宣言に使えない型。</summary>
    public static DiagnosticDescriptor InvalidDeclarationType { get; } = new(
        id: "SG0407",
        title: () => SR.SG0407_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0407_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0407"));

    /// <summary>大きさの決まらない型の使い方の誤り。</summary>
    public static DiagnosticDescriptor UnsizedType { get; } = new(
        id: "SG0308",
        title: () => SR.SG0308_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0308_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0308"));

    /// <summary>static の関数から、static でないメンバーを使っている。</summary>
    public static DiagnosticDescriptor NonStaticMemberFromStatic { get; } = new(
        id: "SG0344",
        title: () => SR.SG0344_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0344_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0344"));

    /// <summary>throw と try の書き方の誤り。</summary>
    public static DiagnosticDescriptor ErrorHandling { get; } = new(
        id: "SG0345",
        title: () => SR.SG0345_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0345_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0345"));

    /// <summary>new を書かない class の作成。</summary>
    public static DiagnosticDescriptor ClassWithoutNew { get; } = new(
        id: "SG0346",
        title: () => SR.SG0346_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0346_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0346"));

    /// <summary>継承と override の書き方の誤り。</summary>
    public static DiagnosticDescriptor InheritanceAndOverride { get; } = new(
        id: "SG0347",
        title: () => SR.SG0347_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0347_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0347"));

    /// <summary>property と __subscript の書き方の誤り。</summary>
    public static DiagnosticDescriptor AccessorForm { get; } = new(
        id: "SG0348",
        title: () => SR.SG0348_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0348_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0348"));

    /// <summary>ジェネリックの制約を満たさない型引数。</summary>
    public static DiagnosticDescriptor ConstraintNotSatisfied { get; } = new(
        id: "SG0349",
        title: () => SR.SG0349_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0349_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0349"));

    /// <summary>微分する関数の、繰り返しの回数を決められないループと、展開できない [ForceUnroll] のループ。</summary>
    public static DiagnosticDescriptor LoopNeedsIterationCount { get; } = new(
        id: "SG0350",
        title: () => SR.SG0350_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0350_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0350"));

    /// <summary>初期化子の並びが型に合わない。</summary>
    public static DiagnosticDescriptor InitializerListMismatch { get; } = new(
        id: "SG0351",
        title: () => SR.SG0351_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0351_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0351"));

    /// <summary>コンパイル時の定数でなければならない実引数。</summary>
    public static DiagnosticDescriptor ArgumentMustBeConstant { get; } = new(
        id: "SG0352",
        title: () => SR.SG0352_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0352_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0352"));

    /// <summary>構文の誤りのあるモジュールの import。</summary>
    public static DiagnosticDescriptor ModuleHasErrors { get; } = new(
        id: "SG0353",
        title: () => SR.SG0353_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0353_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0353"));

    /// <summary>空でありうる値の並びの使い方。</summary>
    public static DiagnosticDescriptor PackMayBeEmpty { get; } = new(
        id: "SG0354",
        title: () => SR.SG0354_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0354_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0354"));

    /// <summary>ラムダ式の書き方の誤り。</summary>
    public static DiagnosticDescriptor LambdaForm { get; } = new(
        id: "SG0355",
        title: () => SR.SG0355_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0355_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0355"));

    /// <summary>アドレスを取れない値。</summary>
    public static DiagnosticDescriptor AddressNotTakable { get; } = new(
        id: "SG0356",
        title: () => SR.SG0356_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0356_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0356"));

    /// <summary>配列の大きさの式の誤り。</summary>
    public static DiagnosticDescriptor InvalidArraySize { get; } = new(
        id: "SG0357",
        title: () => SR.SG0357_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0357_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0357"));

    /// <summary>ジェネリックの仮引数の書き方の誤り。</summary>
    public static DiagnosticDescriptor GenericParameterForm { get; } = new(
        id: "SG0358",
        title: () => SR.SG0358_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0358_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0358"));

    /// <summary>インターフェイスの要件を満たしていない。</summary>
    public static DiagnosticDescriptor InterfaceRequirement { get; } = new(
        id: "SG0359",
        title: () => SR.SG0359_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0359_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0359"));

    /// <summary>自分で書いた微分の関数と no_diff の書き方の誤り。</summary>
    public static DiagnosticDescriptor CustomDerivative { get; } = new(
        id: "SG0360",
        title: () => SR.SG0360_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0360_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0360"));

    /// <summary>微分の型と [DerivativeMember] の書き方の誤り。</summary>
    public static DiagnosticDescriptor DifferentialType { get; } = new(
        id: "SG0361",
        title: () => SR.SG0361_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0361_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0361"));

    /// <summary>実験中のモジュールの import。</summary>
    public static DiagnosticDescriptor ExperimentalModule { get; } = new(
        id: "SG0362",
        title: () => SR.SG0362_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0362_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0362"));

    /// <summary>実引数から決まらないジェネリックの型引数。</summary>
    public static DiagnosticDescriptor GenericArgumentNotInferred { get; } = new(
        id: "SG0363",
        title: () => SR.SG0363_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0363_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0363"));

    /// <summary>GetAttributeAtVertex に、頂点の入力でない値を渡している。</summary>
    public static DiagnosticDescriptor AttributeAtVertexInput { get; } = new(
        id: "SG0364",
        title: () => SR.SG0364_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0364_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0364"));

    /// <summary>そのステージで使用できない機能に、エントリポイントから届く。</summary>
    public static DiagnosticDescriptor StageRestrictedFeature { get; } = new(
        id: "SG0365",
        title: () => SR.SG0365_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0365_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0365"));

    /// <summary>Slang の言語を選ぶ指令 (#language・#version) の誤りと食い違い。</summary>
    public static DiagnosticDescriptor LanguageDirective { get; } = new(
        id: "SG0366",
        title: () => SR.SG0366_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0366_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0366"));

    /// <summary>条件の中の代入。</summary>
    public static DiagnosticDescriptor AssignmentInCondition { get; } = new(
        id: "SG0343",
        title: () => SR.SG0343_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.SG0343_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SG0343"));
}
