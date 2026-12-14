using System.Collections.Frozen;
using System.Collections.Immutable;
using Shaderlyn.CFamily.Preprocessing;
using Shaderlyn.CFamily.Syntax;
using Shaderlyn.Semantics;
using Shaderlyn.Unity;

namespace Shaderlyn.LanguageServer;

/// <summary>
/// <c>#pragma</c> の説明。
/// </summary>
/// <remarks>
/// <para>
/// <b><c>#pragma</c> は 1 語で挙動が大きく変わるのに、名前から中身が読めない。</b>
/// <c>shader_feature</c> と <c>multi_compile</c> は並べて書かれるが、
/// 前者はビルドで使われていないバリアントが取り除かれ、実行時に有効にしても何も起きない。
/// Unity はこの取り違えをエラーにしないため、その場で読めるようにする。
/// </para>
/// <para>
/// <b>知らない名前を「間違い」と言わない。</b>
/// <c>#pragma</c> は Unity のバージョンやプラットフォームごとに増える。
/// 知らない名前は、知らないと言うにとどめる。
/// </para>
/// <para>
/// 指令の行は構文木に残らないため、展開前のトークン列から探す。
/// </para>
/// </remarks>
internal static partial class HoverBuilder
{
    /// <summary>名前がそのまま決まっている <c>#pragma</c> と、その説明。</summary>
    internal static readonly FrozenDictionary<string, Func<string>> PragmaDescriptions =
        new Dictionary<string, Func<string>>(StringComparer.Ordinal)
        {
            ["vertex"] = static () => SR.Pragma_Vertex,
            ["fragment"] = static () => SR.Pragma_Fragment,
            ["geometry"] = static () => SR.Pragma_Geometry,
            ["hull"] = static () => SR.Pragma_Hull,
            ["domain"] = static () => SR.Pragma_Domain,
            ["kernel"] = static () => SR.Pragma_Kernel,
            ["surface"] = static () => SR.Pragma_Surface,
            ["target"] = static () => SR.Pragma_Target,
            ["require"] = static () => SR.Pragma_Require,
            ["only_renderers"] = static () => SR.Pragma_OnlyRenderers,
            ["exclude_renderers"] = static () => SR.Pragma_ExcludeRenderers,
            ["skip_variants"] = static () => SR.Pragma_SkipVariants,
            ["instancing_options"] = static () => SR.Pragma_InstancingOptions,
            ["hardware_tier_variants"] = static () => SR.Pragma_HardwareTierVariants,
            ["editor_sync_compilation"] = static () => SR.Pragma_EditorSyncCompilation,
            ["enable_d3d11_debug_symbols"] = static () => SR.Pragma_EnableD3d11DebugSymbols,
            ["use_dxc"] = static () => SR.Pragma_UseDxc,
            ["once"] = static () => SR.Pragma_Once,
            ["never_use_dxc"] = static () => SR.Pragma_NeverUseDxc,
            ["multi_compile_fog"] = static () => SR.Pragma_MultiCompileFog,
            ["multi_compile_instancing"] = static () => SR.Pragma_MultiCompileInstancing,
            ["multi_compile_fwdbase"] = static () => SR.Pragma_MultiCompileFwdbase,
            ["multi_compile_fwdadd"] = static () => SR.Pragma_MultiCompileFwdadd,
            ["multi_compile_fwdadd_fullshadows"] = static () => SR.Pragma_MultiCompileFwdaddFullshadows,
            ["multi_compile_shadowcaster"] = static () => SR.Pragma_MultiCompileShadowcaster,
            ["multi_compile_prepassfinal"] = static () => SR.Pragma_MultiCompilePrepassfinal,
            ["multi_compile_particles"] = static () => SR.Pragma_MultiCompileParticles,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// シンボルを宣言する <c>#pragma</c> の名前の先頭と、その説明。
    /// </summary>
    /// <remarks>
    /// <c>_local</c> や <c>_fragment</c> が後ろに付いた形は、ここに付け足して説明する。
    /// 組み合わせをすべて並べても、説明の中身は変わらない。
    /// </remarks>
    internal static readonly (string Prefix, Func<string> Description)[] KeywordPragmaDescriptions =
    [
        ("shader_feature", static () => SR.Pragma_ShaderFeature),
        ("multi_compile", static () => SR.Pragma_MultiCompile),
        ("dynamic_branch", static () => SR.Pragma_DynamicBranch),
    ];

    /// <summary>段階を限る接尾辞と、その段階の名前。</summary>
    internal static readonly FrozenDictionary<string, Func<string>> PragmaStageSuffixes =
        new Dictionary<string, Func<string>>(StringComparer.Ordinal)
        {
            ["_vertex"] = static () => SR.ShaderStage_Vertex,
            ["_fragment"] = static () => SR.ShaderStage_Fragment,
            ["_hull"] = static () => SR.ShaderStage_Hull,
            ["_domain"] = static () => SR.ShaderStage_Domain,
            ["_geometry"] = static () => SR.ShaderStage_Geometry,
            ["_raytracing"] = static () => SR.ShaderStage_Raytracing,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>エントリポイントを指定する <c>#pragma</c> と、その段階の名前。</summary>
    internal static readonly FrozenDictionary<string, Func<string>> EntryPointPragmas =
        new Dictionary<string, Func<string>>(StringComparer.Ordinal)
        {
            ["vertex"] = static () => SR.ShaderStage_Vertex,
            ["fragment"] = static () => SR.ShaderStage_Fragment,
            ["geometry"] = static () => SR.ShaderStage_Geometry,
            ["hull"] = static () => SR.ShaderStage_Hull,
            ["domain"] = static () => SR.ShaderStage_Domain,
            ["surface"] = static () => SR.ShaderStage_Surface,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// <c>#pragma</c> について答える。
    /// </summary>
    /// <param name="compilation">対象シェーダーのセマンティックモデル。</param>
    /// <param name="offset">カーソルのオフセット。</param>
    /// <returns>説明。<c>#pragma</c> の上に無い場合は <see langword="null"/>。</returns>
    private static HoverResult? BuildForPragma(ShaderCompilation compilation, int offset)
    {
        // #pragma の説明は Unity の書き方の説明である。ほかの環境では #pragma を読まない。
        if (compilation.GetUnity() is null)
        {
            return null;
        }

        ImmutableArray<ShaderSyntaxToken> tokens = compilation.CodeTokens;

        for (int i = 0; i + 2 < tokens.Length; i++)
        {
            if (tokens[i].Kind != ShaderSyntaxKind.HashToken
                || !tokens[i].IsAtLineStart
                || tokens[i + 1].Kind != ShaderSyntaxKind.IdentifierToken
                || tokens[i + 1].Text != "pragma"
                || tokens[i + 1].IsAtLineStart
                || tokens[i + 2].Kind != ShaderSyntaxKind.IdentifierToken
                || tokens[i + 2].IsAtLineStart)
            {
                continue;
            }

            // 行の終わりまでが引数である。
            int end = i + 3;
            while (end < tokens.Length
                   && !tokens[end].IsAtLineStart
                   && tokens[end].Kind != ShaderSyntaxKind.EndOfFileToken)
            {
                end++;
            }

            if (offset < tokens[i].Span.Start || offset > tokens[end - 1].Span.End)
            {
                i = end - 1;
                continue;
            }

            ShaderSyntaxToken name = tokens[i + 2];
            ImmutableArray<ShaderSyntaxToken> arguments = tokens[(i + 3)..end];

            if (Touches(tokens[i + 1], offset) || Touches(name, offset))
            {
                return DescribePragma(name, arguments);
            }

            for (int j = 0; j < arguments.Length; j++)
            {
                if (arguments[j].Kind == ShaderSyntaxKind.IdentifierToken && Touches(arguments[j], offset))
                {
                    return DescribePragmaArgument(name.Text, j, arguments[j]);
                }
            }

            return null;
        }

        return null;
    }

    /// <summary><c>#pragma</c> の名前を説明する。</summary>
    /// <param name="name">名前のトークン。</param>
    /// <param name="arguments">名前に続く引数のトークン。</param>
    /// <returns>説明。</returns>
    private static HoverResult DescribePragma(ShaderSyntaxToken name, ImmutableArray<ShaderSyntaxToken> arguments)
    {
        string line = Shorten(string.Join(" ", ["#pragma", name.Text, .. arguments.Select(a => a.Text)]));

        string body = PragmaDescriptions.TryGetValue(name.Text, out Func<string>? described)
            ? described()
            : DescribeKeywordPragma(name.Text)
              ?? SR.Pragma_Unknown;

        return new HoverResult($"```hlsl\n{line}\n```\n\n{body}", name.Span);
    }

    /// <summary>
    /// シンボルを宣言する <c>#pragma</c> を、接尾辞まで含めて説明する。
    /// </summary>
    /// <param name="name"><c>#pragma</c> の名前。</param>
    /// <returns>説明。シンボルを宣言する形でない場合は <see langword="null"/>。</returns>
    /// <remarks>
    /// <c>multi_compile_fog</c> のように、接尾辞として読めない形は説明しない。
    /// 名前が決まっているものは <see cref="PragmaDescriptions"/> で先に引いている。
    /// </remarks>
    internal static string? DescribeKeywordPragma(string name)
    {
        foreach ((string prefix, Func<string> description) in KeywordPragmaDescriptions)
        {
            if (!name.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            string rest = name[prefix.Length..];
            bool isLocal = rest.StartsWith("_local", StringComparison.Ordinal);

            if (isLocal)
            {
                rest = rest["_local".Length..];
            }

            Func<string>? stage = null;

            if (rest.Length > 0 && !PragmaStageSuffixes.TryGetValue(rest, out stage))
            {
                return null;
            }

            string local = isLocal
                ? "\n\n" + SR.Pragma_LocalSuffixNote
                : string.Empty;

            string stageNote = stage is null
                ? string.Empty
                : "\n\n" + SR.FormatPragma_StageSuffixNote(name[^rest.Length..], stage());

            return description() + local + stageNote;
        }

        return null;
    }

    /// <summary><c>#pragma</c> の引数を説明する。</summary>
    /// <param name="pragma"><c>#pragma</c> の名前。</param>
    /// <param name="index">何番目の引数か (0 始まり)。</param>
    /// <param name="argument">引数のトークン。</param>
    /// <returns>説明。説明することが無い場合は <see langword="null"/>。</returns>
    private static HoverResult? DescribePragmaArgument(string pragma, int index, ShaderSyntaxToken argument)
    {
        string? body = pragma switch
        {
            _ when ShaderSymbols.IsDeclaringPragmaName(pragma) => ShaderSymbols.IsNoSymbol(argument.Text)
                ? SR.PragmaArg_NoSymbolPlaceholder
                : SR.FormatPragmaArg_DeclaredSymbol(pragma),

            "kernel" => index == 0
                ? SR.PragmaArg_ComputeKernelFunction
                : SR.PragmaArg_ComputeKernelMacro,

            "surface" => index switch
            {
                0 => SR.PragmaArg_SurfaceFunction,
                1 => SR.FormatPragmaArg_SurfaceLightingModel(argument.Text),
                _ => null,
            },

            _ when index == 0 && EntryPointPragmas.TryGetValue(pragma, out Func<string>? stage)
                => SR.FormatPragmaArg_EntryPointFunction(stage()),

            _ => null,
        };

        return body is null
            ? null
            : new HoverResult($"```hlsl\n{argument.Text}\n```\n\n{body}", argument.Span);
    }
}
