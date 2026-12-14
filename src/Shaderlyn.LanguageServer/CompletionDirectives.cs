using System.Collections.Immutable;
using Shaderlyn.CFamily.Preprocessing;
using Shaderlyn.CFamily.Syntax;
using Shaderlyn.Core.Syntax;
using Shaderlyn.Semantics;
using Shaderlyn.Unity;

namespace Shaderlyn.LanguageServer;

/// <summary>
/// 指令の行の補完。
/// </summary>
/// <remarks>
/// <b>指令の行で書けるのは、指令の名前・<c>#pragma</c> の名前・条件のシンボルとマクロだけである。</b>
/// ここで組み込み関数や型を出すと、書けない名前を選ばせることになる。
/// </remarks>
internal static partial class CompletionBuilder
{
    /// <summary>LSP の CompletionItemKind (定数)。シンボルとマクロに使う。</summary>
    private const int KindConstant = 21;

    /// <summary>指令の名前と、その説明。</summary>
    private static readonly (string Name, Func<string> Description)[] Directives =
    [
        ("define", static () => SR.Directive_Define),
        ("undef", static () => SR.Directive_Undef),
        ("include", static () => SR.Directive_Include),
        ("if", static () => SR.Directive_If),
        ("ifdef", static () => SR.Directive_Ifdef),
        ("ifndef", static () => SR.Directive_Ifndef),
        ("elif", static () => SR.Directive_Elif),
        ("else", static () => SR.Directive_Else),
        ("endif", static () => SR.Directive_Endif),
        ("pragma", static () => SR.Directive_Pragma),
        ("error", static () => SR.Directive_Error),
        ("line", static () => SR.Directive_Line),
    ];

    /// <summary>GLSL にだけある指令の名前と、その説明。</summary>
    private static readonly (string Name, Func<string> Description)[] GlslDirectives =
    [
        ("version", static () => SR.Directive_Version),
        ("extension", static () => SR.Directive_Extension),
    ];

    /// <summary>指令の名前を候補にする。</summary>
    /// <param name="glsl">GLSL のファイルか。<c>#version</c> と <c>#extension</c> を足し、<c>#pragma</c> の説明を GLSL のものにする。</param>
    /// <returns>候補。</returns>
    private static ImmutableArray<CompletionItem> BuildDirectives(bool glsl)
        =>
        [
            .. Directives.Select(d => new CompletionItem(
                d.Name, KindKeyword, SR.CompletionDetail_Directive, glsl && d.Name == "pragma" ? SR.Directive_PragmaGlsl : d.Description())),
            .. glsl ? GlslDirectives.Select(d => new CompletionItem(d.Name, KindKeyword, SR.CompletionDetail_Directive, d.Description())) : [],
        ];

    /// <summary><c>#pragma</c> の名前を候補にする。</summary>
    /// <returns>候補。</returns>
    /// <remarks>
    /// シンボルを宣言する <c>#pragma</c> は、<c>_local</c> と段階の接尾辞を付けた形も並べる。
    /// 説明はホバーと同じもの (<see cref="HoverBuilder.PragmaDescriptions"/>) を使う。
    /// </remarks>
    private static ImmutableArray<CompletionItem> BuildPragmas()
    {
        Dictionary<string, CompletionItem> items = new(StringComparer.Ordinal);

        foreach ((string name, Func<string> description) in HoverBuilder.PragmaDescriptions)
        {
            items.TryAdd(name, new CompletionItem(name, KindKeyword, "#pragma", description()));
        }

        foreach ((string prefix, _) in HoverBuilder.KeywordPragmaDescriptions)
        {
            foreach (string local in (string[])["", "_local"])
            {
                foreach (string stage in HoverBuilder.PragmaStageSuffixes.Keys.Prepend(""))
                {
                    string name = prefix + local + stage;
                    items.TryAdd(name, new CompletionItem(name, KindKeyword, "#pragma", HoverBuilder.DescribeKeywordPragma(name)));
                }
            }
        }

        return [.. items.Values.OrderBy(i => i.Label, StringComparer.Ordinal)];
    }

    /// <summary><c>#pragma vertex</c> などに続ける関数の名前を候補にする。</summary>
    /// <param name="compilation">対象シェーダーのセマンティックモデル。</param>
    /// <returns>このファイルに書いた関数。</returns>
    private static ImmutableArray<CompletionItem> BuildEntryPoints(ShaderCompilation compilation)
    {
        Dictionary<string, CompletionItem> items = new(StringComparer.Ordinal);

        foreach (AnalyzedProgram program in compilation.Programs)
        {
            foreach (DeclarationSyntax declaration in program.Tree.Root.Declarations)
            {
                if (declaration is FunctionDeclarationSyntax function && compilation.IsWrittenHere(function))
                {
                    items.TryAdd(function.Name, new CompletionItem(function.Name, KindFunction, DescribeSignature(function)));
                }
            }
        }

        return [.. items.Values.OrderBy(i => i.Label, StringComparer.Ordinal)];
    }

    /// <summary>条件に書ける名前を候補にする。</summary>
    /// <param name="compilation">対象シェーダーのセマンティックモデル。</param>
    /// <param name="includeDefined"><c>defined</c> も出すなら <see langword="true"/> (<c>#if</c> / <c>#elif</c>)。</param>
    /// <returns>
    /// このファイルが <c>#pragma</c> で宣言したシンボル、条件で参照している名前、
    /// 定義されているマクロの順に重複を除いたもの。
    /// </returns>
    private static ImmutableArray<CompletionItem> BuildConditionNames(ShaderCompilation compilation, bool includeDefined)
    {
        Dictionary<string, CompletionItem> items = new(StringComparer.Ordinal);

        if (includeDefined)
        {
            items["defined"] = new CompletionItem("defined", KindKeyword, SR.CompletionDetail_Operator, SR.Directive_DefinedOperator);
        }

        // 宣言したばかりで、まだどの条件でも使っていないシンボルも書ける。
        foreach (AnalyzedProgram program in compilation.Programs)
        {
            foreach (string symbol in program.Variants.Symbols)
            {
                // 値を持つシンボルは原子 (QUALITY==2) ではなく名前を書く。
                string label = VariantValues.TryParseAtom(symbol, out string? name, out _) ? name : symbol;
                items.TryAdd(label, new CompletionItem(label, KindConstant, SR.CompletionDetail_ShaderSymbol));
            }
        }

        foreach (ConditionSymbol symbol in ConditionSymbols.Collect(compilation))
        {
            items.TryAdd(symbol.Variable ?? symbol.Name, new CompletionItem(
                symbol.Variable ?? symbol.Name,
                KindConstant,
                symbol.Declared ? SR.CompletionDetail_ShaderSymbol : SR.CompletionDetail_ConditionReferencedName));
        }

        AddMacros(compilation, items);

        return [.. items.Values.OrderBy(i => i.Label, StringComparer.Ordinal)];
    }

    /// <summary>定義されているマクロの名前を候補にする。</summary>
    /// <param name="compilation">対象シェーダーのセマンティックモデル。</param>
    /// <returns>候補。</returns>
    private static ImmutableArray<CompletionItem> BuildMacroNames(ShaderCompilation compilation)
    {
        Dictionary<string, CompletionItem> items = new(StringComparer.Ordinal);
        AddMacros(compilation, items);
        return [.. items.Values.OrderBy(i => i.Label, StringComparer.Ordinal)];
    }

    /// <summary>展開の終わりに定義されているマクロを足す。</summary>
    /// <param name="compilation">対象シェーダーのセマンティックモデル。</param>
    /// <param name="items">足す先。先に入っている名前は残す。</param>
    /// <remarks>
    /// 取り込んだヘッダのマクロも含める。<c>#ifdef UNITY_REVERSED_Z</c> のように、ヘッダのマクロで分けるのは普通の書き方である。
    /// </remarks>
    private static void AddMacros(ShaderCompilation compilation, Dictionary<string, CompletionItem> items)
    {
        foreach (AnalyzedProgram program in compilation.Programs)
        {
            foreach (string name in program.Tree.PreprocessResult.Macros.Keys)
            {
                items.TryAdd(name, new CompletionItem(name, KindConstant, SR.CompletionDetail_Macro));
            }
        }
    }
}
