using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Rules.Godot;

/// <summary>
/// Godot シェーダー言語にしか無いルール (GD) の定義。
/// </summary>
/// <remarks>
/// どれも Godot 4.7.2 のシェーダーのコンパイラ (<c>servers/rendering/shader_language.cpp</c>) が誤りにするもので、Godot に読ませて確かめた。
/// 番号は、同じ種類の GLSL のルール (GL) にそろえる (演算子は GL0301 と GD0301)。
/// </remarks>
internal static class GodotRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";

    /// <summary>そのレンダラーでは使えない。</summary>
    public static DiagnosticDescriptor NotAvailableInRenderer { get; } = new(
        id: "GD0001",
        title: () => SR.GD0001_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0001_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0001"));

    /// <summary>そのステージ (シェーダーの種類・ステージ関数) では使えない。</summary>
    public static DiagnosticDescriptor NotAvailableInStage { get; } = new(
        id: "GD0002",
        title: () => SR.GD0002_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0002_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0002"));

    /// <summary>修飾子を、書けないところに書いた。</summary>
    public static DiagnosticDescriptor QualifierNotAllowed { get; } = new(
        id: "GD0101",
        title: () => SR.GD0101_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0101_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0101"));

    /// <summary>描画のモードかステンシルのモードが正しくない。</summary>
    public static DiagnosticDescriptor InvalidMode { get; } = new(
        id: "GD0102",
        title: () => SR.GD0102_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0102_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0102"));

    /// <summary>uniform のヒントか既定値が正しくない。</summary>
    public static DiagnosticDescriptor InvalidUniformHint { get; } = new(
        id: "GD0103",
        title: () => SR.GD0103_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0103_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0103"));

    /// <summary>varying が多すぎる。</summary>
    public static DiagnosticDescriptor TooManyVaryings { get; } = new(
        id: "GD0104",
        title: () => SR.GD0104_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0104_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0104"));

    /// <summary>その宣言には使えない型。</summary>
    public static DiagnosticDescriptor TypeNotAllowed { get; } = new(
        id: "GD0403",
        title: () => SR.GD0403_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0403_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0403"));

    /// <summary>out / inout の仮引数に渡せない値。</summary>
    public static DiagnosticDescriptor InvalidOutArgument { get; } = new(
        id: "GD0306",
        title: () => SR.GD0306_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0306_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0306"));

    /// <summary>添字が正しくない。</summary>
    public static DiagnosticDescriptor InvalidIndex { get; } = new(
        id: "GD0307",
        title: () => SR.GD0307_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0307_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0307"));

    /// <summary>配列の大きさが正しくない。</summary>
    public static DiagnosticDescriptor InvalidArraySize { get; } = new(
        id: "GD0308",
        title: () => SR.GD0308_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0308_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0308"));

    /// <summary>関数の名前を値として使った。</summary>
    public static DiagnosticDescriptor FunctionAsValue { get; } = new(
        id: "GD0312",
        title: () => SR.GD0312_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0312_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0312"));

    /// <summary>定数の式が要る。</summary>
    public static DiagnosticDescriptor ConstantExpressionExpected { get; } = new(
        id: "GD0317",
        title: () => SR.GD0317_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0317_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0317"));

    /// <summary>配列の大きさが合わない。</summary>
    public static DiagnosticDescriptor ArraySizeMismatch { get; } = new(
        id: "GD0319",
        title: () => SR.GD0319_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0319_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0319"));

    /// <summary>再帰。</summary>
    public static DiagnosticDescriptor Recursion { get; } = new(
        id: "GD0332",
        title: () => SR.GD0332_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0332_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0332"));

    /// <summary>整数のベクトルの 0 での割り算。</summary>
    public static DiagnosticDescriptor DivisionByZero { get; } = new(
        id: "GD0333",
        title: () => SR.GD0333_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0333_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0333"));

    /// <summary>サンプラーの仮引数に、設定の違うテクスチャを渡した。</summary>
    public static DiagnosticDescriptor SamplerArgumentMismatch { get; } = new(
        id: "GD0334",
        title: () => SR.GD0334_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0334_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0334"));

    /// <summary>書き込めない値に書き込んだ。</summary>
    public static DiagnosticDescriptor ReadOnlyTarget { get; } = new(
        id: "GD0309",
        title: () => SR.GD0309_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0309_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0309"));

    /// <summary>switch と break / continue の書き方が正しくない。</summary>
    public static DiagnosticDescriptor SwitchStatement { get; } = new(
        id: "GD0321",
        title: () => SR.GD0321_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0321_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0321"));

    /// <summary>組み込みの名前を宣言し直した。</summary>
    public static DiagnosticDescriptor BuiltinRedefinition { get; } = new(
        id: "GD0405",
        title: () => SR.GD0405_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0405_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0405"));

    /// <summary>ステージ関数の形が正しくない。</summary>
    public static DiagnosticDescriptor StageFunctionSignature { get; } = new(
        id: "GD0322",
        title: () => SR.GD0322_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0322_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0322"));

    /// <summary>演算子を使えない型の組に使った。</summary>
    public static DiagnosticDescriptor WrongOperandTypes { get; } = new(
        id: "GD0301",
        title: () => SR.GD0301_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0301_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0301"));

    /// <summary>組み込み関数と値の作成に、実引数の型に合う形が無い。</summary>
    public static DiagnosticDescriptor NoMatchingBuiltin { get; } = new(
        id: "GD0302",
        title: () => SR.GD0302_Title,
        messageFormat: () => SR.GD0302_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0302_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0302"));

    /// <summary>条件が bool ではない。</summary>
    public static DiagnosticDescriptor BooleanExpected { get; } = new(
        id: "GD0311",
        title: () => SR.GD0311_Title,
        messageFormat: () => SR.GD0311_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GD0311_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GD0311"));
}
