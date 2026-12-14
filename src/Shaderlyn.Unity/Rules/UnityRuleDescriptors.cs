using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Unity.Rules;

/// <summary>
/// Unity の環境でだけ働くルールのうち、ShaderLab と HLSL を突き合わせるものと、<c>#pragma</c> のエントリポイントを見るものの定義。
/// </summary>
/// <remarks>
/// ID は v0.1 から変えていない。ベースライン・抑制コメント・設定の <c>rules:</c> がそのまま効く。
/// </remarks>
internal static class UnityRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";
    private const string UsageCategory = "Usage";

    /// <summary>プロパティに対応する uniform 宣言が無い。</summary>
    public static DiagnosticDescriptor MissingUniformDeclaration { get; } = new(
        id: "SL1001",
        title: () => SR.SL1001_Title,
        messageFormat: () => SR.SL1001_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1001_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1001"));

    /// <summary>マテリアル定数バッファの uniform が Properties に公開されていない。</summary>
    /// <remarks>
    /// 検査対象をマテリアル用の定数バッファに限っている。
    /// HLSL の大域変数一般を対象にすると、スクリプトから設定する大域 uniform が
    /// すべて指摘され、誤検出の山になる。
    /// </remarks>
    public static DiagnosticDescriptor UniformNotExposed { get; } = new(
        id: "SL1002",
        title: () => SR.SL1002_Title,
        messageFormat: () => SR.SL1002_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.SL1002_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1002"));

    /// <summary>プロパティの型と uniform の型が食い違っている。</summary>
    public static DiagnosticDescriptor PropertyTypeMismatch { get; } = new(
        id: "SL1003",
        title: () => SR.SL1003_Title,
        messageFormat: () => SR.SL1003_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.SL1003_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1003"));

    /// <summary>宣言されているが一度も使われていないプロパティ。</summary>
    public static DiagnosticDescriptor UnusedProperty { get; } = new(
        id: "SL1004",
        title: () => SR.SL1004_Title,
        messageFormat: () => SR.SL1004_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.SL1004_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("SL1004"));

    /// <summary>シェーダーステージの指定が無い。</summary>
    public static DiagnosticDescriptor MissingShaderStage { get; } = new(
        id: "UN0301",
        title: () => SR.UN0301_Title,
        messageFormat: () => SR.UN0301_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.UN0301_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0301"));

    /// <summary>コンパイラの指定 (<c>#pragma use_dxc</c> / <c>require</c>) が無視され、DXC に切り替わらない。</summary>
    /// <remarks>
    /// <para>Unity 2022.3〜6.6 の実測 (ShaderProbePack) による。</para>
    /// <para>
    /// コンパイラの指定の誤りは、直し方の種類で ID を分けてある。
    /// 無視される指定 (UN0201)、DX11 で使えなくなる指定 (UN0203)、バージョンで結果が変わる組み合わせ (UN0204) である。
    /// DX12 だけを対象にするプロジェクトは、UN0203 だけを無効にできる。
    /// 文はどれも「何が起きているか。何でコンパイルされるか。どう直すか。」の 3 文で書く。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor CompilerPragmaIgnored { get; } = new(
        id: "UN0201",
        title: () => SR.UN0201_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.UN0201_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0201"));

    /// <summary>コンパイラの指定で、パスが DX11 でも DXC でコンパイルされ、DX11 では使えなくなる。</summary>
    /// <remarks>Unity 2022.3〜6.6 の実測 (ShaderProbePack) による。</remarks>
    public static DiagnosticDescriptor CompilerPragmaBreaksDx11 { get; } = new(
        id: "UN0203",
        title: () => SR.UN0203_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.UN0203_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0203"));

    /// <summary>Unity のバージョンで、コンパイラが FXC と DXC に分かれる組み合わせ。</summary>
    /// <remarks>Unity 2022.3〜6.6 の実測 (ShaderProbePack) による。</remarks>
    public static DiagnosticDescriptor CompilerPragmaVersionDependent { get; } = new(
        id: "UN0204",
        title: () => SR.UN0204_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.UN0204_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0204"));

    /// <summary>コンパイラの指定について、知っておくとよいこと (非推奨の API 名など)。</summary>
    public static DiagnosticDescriptor CompilerPragmaNote { get; } = new(
        id: "UN0202",
        title: () => SR.UN0202_Title,
        messageFormat: static () => "{0}",
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.UN0202_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0202"));

    /// <summary>Unity では効かない <c>#pragma once</c>。</summary>
    /// <remarks>
    /// Unity 2022.3 / 6.3 / 6.6 の実測 (ShaderProbePack の INCLUDE/HLSL_Include_PragmaOnce) による。
    /// マニュアルには「Caching Shader Preprocessor が有効なときに使える」とあるが、
    /// <c>#include</c> でも <c>#include_with_pragmas</c> でも 2 度目の取り込みが再定義のエラーになった。
    /// </remarks>
    public static DiagnosticDescriptor PragmaOnceIgnored { get; } = new(
        id: "UN0101",
        title: () => SR.UN0101_Title,
        messageFormat: () => SR.UN0101_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.UN0101_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0101"));

    /// <summary>Unity が読めない UTF-16 で保存したファイル。</summary>
    /// <remarks>
    /// Unity 2022.3 / 6.3 / 6.6 の実測 (ShaderProbePack の ENCODING) による。UTF-16 は BOM の有無によらず読めず、
    /// <c>.shader</c> は「Parse error … expecting TOK_SHADER」、取り込んだヘッダは「Unexpected directive」や構文エラーになった。
    /// </remarks>
    public static DiagnosticDescriptor Utf16File { get; } = new(
        id: "UN0001",
        title: () => SR.UN0001_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.UN0001_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0001"));

    /// <summary>ヘッダの中の取り込みを、ヘッダからではなく解析しているシェーダーからの相対で見つけた。</summary>
    /// <remarks>
    /// Unity は、ヘッダの中の <c>#include "..."</c> がヘッダから見つからなければ、解析しているシェーダーからの相対で探し直す
    /// (Unity 6.6 で確かめた)。そのシェーダーでは通るが、別の場所のシェーダーから取り込むと見つからなくなる。
    /// </remarks>
    public static DiagnosticDescriptor IncludeResolvedFromShader { get; } = new(
        id: "UN0102",
        title: () => SR.UN0102_Title,
        messageFormat: () => SR.UN0102_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.UN0102_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0102"));
    /// <summary>キーワードの構成が <c>#error</c> に到達する。</summary>
    /// <remarks>
    /// Unity 6.6 (FXC、DX12) の実測 (ShaderProbePack の ERROR) による。<c>multi_compile</c> の構成が <c>#error</c> に到達すると、
    /// インポートがエラーになり、キーワードを有効にしていないマテリアルも含めてシェーダー全体がピンクになった。
    /// <c>shader_feature</c> では、キーワードを有効にしたマテリアルだけがピンクになった。
    /// </remarks>
    public static DiagnosticDescriptor ErrorReachedByKeywords { get; } = new(
        id: "UN0103",
        title: () => SR.UN0103_Title,
        messageFormat: () => SR.UN0103_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.UN0103_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0103"));

    /// <summary>16 ビットの型を有効にした DXC でコンパイルされる定数バッファに、half などを置いている。</summary>
    /// <remarks>
    /// <c>-enable-16bit-types</c> では <c>half</c> が <c>float16_t</c> になり、定数バッファの中で 2 バイトに詰められる。
    /// Unity は値を 32 ビットの float で書き込むので、シェーダーは別の値を読む
    /// (白 (1, 1, 1, 1) が DX12 で (0, 1.875, 0, 1.875)、Vulkan で 0)。Unity 2022.3〜6.6 で確かめた。
    /// </remarks>
    public static DiagnosticDescriptor HalfInNative16BitConstantBuffer { get; } = new(
        id: "UN0205",
        title: () => SR.UN0205_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.UN0205_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UN0205"));
}
