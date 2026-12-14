using System.Collections.Frozen;
using Shaderlyn.CFamily.Syntax;

namespace Shaderlyn.LanguageServer;

/// <summary>
/// セマンティクスとレジスタ指定の説明。
/// </summary>
/// <remarks>
/// <para>
/// <b>セマンティクスは名前が意味そのものである。</b>
/// <c>SV_Target</c> と <c>SV_Position</c> は綴りが似ているだけで役割がまったく違い、
/// 取り違えても Unity は多くの場合エラーを出さない。
/// 何が入ってくるのか、どこへ出るのかを、その場で読めるようにする。
/// </para>
/// <para>
/// <b>知らない名前を「間違い」と言わない。</b>
/// セマンティクスはプラットフォームごとに増え、
/// <c>TEXCOORD7</c> のように番号が付くものも多い。
/// 知らない名前は、知らないと言うにとどめる。
/// </para>
/// </remarks>
internal static partial class HoverBuilder
{
    /// <summary>
    /// 番号を除いた名前で引ける説明。
    /// </summary>
    /// <remarks>
    /// <c>TEXCOORD0</c> と <c>TEXCOORD7</c> を別々に並べても、説明の中身は変わらない。
    /// 末尾の数字を落とした名前で引く。
    /// </remarks>
    private static readonly FrozenDictionary<string, Func<string>> SemanticDescriptions =
        new Dictionary<string, Func<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["SV_POSITION"] = static () => SR.Semantic_SvPosition,
            ["POSITION"] = static () => SR.Semantic_Position,
            ["NORMAL"] = static () => SR.Semantic_Normal,
            ["TANGENT"] = static () => SR.Semantic_Tangent,
            ["TEXCOORD"] = static () => SR.Semantic_Texcoord,
            ["COLOR"] = static () => SR.Semantic_Color,
            ["SV_TARGET"] = static () => SR.Semantic_SvTarget,
            ["SV_DEPTH"] = static () => SR.Semantic_SvDepth,
            ["SV_VERTEXID"] = static () => SR.Semantic_SvVertexId,
            ["SV_INSTANCEID"] = static () => SR.Semantic_SvInstanceId,
            ["SV_PRIMITIVEID"] = static () => SR.Semantic_SvPrimitiveId,
            ["SV_ISFRONTFACE"] = static () => SR.Semantic_SvIsFrontFace,
            ["SV_DISPATCHTHREADID"] = static () => SR.Semantic_SvDispatchThreadId,
            ["SV_GROUPTHREADID"] = static () => SR.Semantic_SvGroupThreadId,
            ["SV_GROUPID"] = static () => SR.Semantic_SvGroupId,
            ["SV_GROUPINDEX"] = static () => SR.Semantic_SvGroupIndex,
            ["BLENDWEIGHT"] = static () => SR.Semantic_BlendWeight,
            ["BLENDINDICES"] = static () => SR.Semantic_BlendIndices,
            ["PSIZE"] = static () => SR.Semantic_Psize,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>レジスタ指定などの名前と、その説明。</summary>
    private static readonly FrozenDictionary<string, Func<string>> BindingDescriptions =
        new Dictionary<string, Func<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["register"] = static () => SR.Binding_Register,
            ["packoffset"] = static () => SR.Binding_PackOffset,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// セマクティクスまたはレジスタ指定を説明する。
    /// </summary>
    /// <param name="semantic">対象の修飾。</param>
    /// <returns>説明。</returns>
    private static HoverResult DescribeSemantic(SemanticSyntax semantic)
    {
        string name = semantic.Name;
        string signature = semantic.HasArguments
            ? $"{name}({string.Join(string.Empty, semantic.ArgumentTokens.Select(t => t.Text))})"
            : name;

        string body = semantic.HasArguments && BindingDescriptions.TryGetValue(name, out Func<string>? binding)
            ? binding()
            : DescribeSemanticName(name);

        return new HoverResult($"```hlsl\n: {signature}\n```\n\n{body}", semantic.NameToken.Span);
    }

    /// <summary>
    /// セマンティクスの名前を説明する。
    /// </summary>
    /// <param name="name">セマンティクスの名前。</param>
    /// <returns>説明。</returns>
    /// <remarks>
    /// 末尾の番号を落として引く。番号は何番目かを表すだけで、役割は変わらない。
    /// </remarks>
    private static string DescribeSemanticName(string name)
    {
        string stem = name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

        // 全部が数字だった場合に空文字で引かない。
        if (stem.Length > 0 && SemanticDescriptions.TryGetValue(stem, out Func<string>? described))
        {
            return described();
        }

        return SemanticDescriptions.TryGetValue(name, out Func<string>? exact)
            ? exact()
            : SR.Semantic_Unknown;
    }
}
