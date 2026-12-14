using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Unreal.Rules;

/// <summary>
/// Unreal Engine の環境だけのルールの定義。
/// </summary>
/// <remarks>
/// どちらも「検査していない」ことを伝えるルールである (<c>CF0101</c> と同じ考え方)。
/// 原因と直し方が Unreal に固有なので、<c>CF0101</c> から分けて別の ID にしている。
/// 分けておくと、直せないもの (<see cref="MaterialGeneratedFilesUnknown"/>) だけを設定で止められる。
/// </remarks>
internal static class UnrealRuleDescriptors
{
    private const string UsageCategory = "Usage";

    /// <summary>C++ から作れる生成ファイルが無いので、宣言の検査を行っていない。</summary>
    public static DiagnosticDescriptor GeneratedFilesMissing { get; } = new(
        id: "UE0001",
        title: () => SR.UE0001_Title,
        messageFormat: () => SR.UE0001_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.UE0001_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UE0001"));

    /// <summary>マテリアルのシェーダーが取り込む生成ファイルが無いので、宣言の検査を行っていない。</summary>
    public static DiagnosticDescriptor MaterialGeneratedFilesUnknown { get; } = new(
        id: "UE0002",
        title: () => SR.UE0002_Title,
        messageFormat: () => SR.UE0002_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.UE0002_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UE0002"));

    /// <summary>登録したシェーダーがどれも、解析するプラットフォームではコンパイルされないので、解析していない。</summary>
    public static DiagnosticDescriptor NotCompiledOnPlatform { get; } = new(
        id: "UE0003",
        title: () => SR.UE0003_Title,
        messageFormat: () => SR.UE0003_MessageFormat,
        category: UsageCategory,
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.UE0003_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("UE0003"));
}
