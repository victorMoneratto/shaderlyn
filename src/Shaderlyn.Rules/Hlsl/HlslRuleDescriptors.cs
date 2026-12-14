using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Rules;

/// <summary>
/// HLSL のコードを対象にするルールの定義。
/// </summary>
/// <remarks>
/// 字句解析・プリプロセス・構文解析が報告するもの (CF0001 / CF0002 / CF0020 / CF0021) は
/// <c>Shaderlyn.Hlsl</c> 側にある。ここにあるのはアナライザが報告するものだけである。
/// </remarks>
internal static class HlslRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";

    /// <summary>構造体内でセマンティクスが重複している。</summary>
    /// <remarks>
    /// 構造体の中でしか検査しない。
    /// 別々の構造体が同じセマンティクスを使うのは正常であり、
    /// 頂点入力と頂点出力で同じ <c>TEXCOORD0</c> を使うのはむしろ普通である。
    /// </remarks>
    public static DiagnosticDescriptor DuplicateSemantic { get; } = new(
        id: "HL0210",
        title: () => SR.HL0210_Title,
        messageFormat: () => SR.HL0210_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.HL0210_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0210"));

    /// <summary>環境が指定したエントリポイントが存在しない。</summary>
    /// <remarks>
    /// 文の <c>{0}</c> は指定した場所 (<see cref="Semantics.Environments.ShaderEntryPoint.Origin"/>)。
    /// Unity なら <c>#pragma vertex</c> になり、v0.1 までと同じ文になる。
    /// </remarks>
    public static DiagnosticDescriptor EntryPointNotFound { get; } = new(
        id: "CF0301",
        title: () => SR.CF0301_Title,
        messageFormat: () => SR.CF0301_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0301_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0301"));

    /// <summary>システム値のセマンティクスを、そのステージの入力または出力に使用できない。</summary>
    /// <remarks>
    /// 使用できるかは、FXC・DXC・slangc に掛けて作った表 (<c>SystemValueSemantics.g.txt</c>) で決める。
    /// 文の <c>{0}</c> は誤りの説明、<c>{1}</c> は誤りにするコンパイラ。
    /// </remarks>
    public static DiagnosticDescriptor SystemValueSemanticNotAllowed { get; } = new(
        id: "CF0302",
        title: () => SR.CF0302_Title,
        messageFormat: () => SR.CF0302_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0302_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0302"));

    /// <summary>メッシュシェーダーのエントリポイントに、必要な属性か出力が欠けている。</summary>
    /// <remarks>
    /// <c>[outputtopology]</c> が無いことと、<c>out vertices</c> などが大きさを書いた配列でないことは DXC 1.8 と slangc 2026.19 がエラーにする。
    /// 頂点とインデックスの出力が無いことは slangc だけがエラーにする。文の <c>{0}</c> は誤りの説明、<c>{1}</c> は誤りにするコンパイラ。
    /// </remarks>
    public static DiagnosticDescriptor MeshShaderSignature { get; } = new(
        id: "CF0303",
        title: () => SR.CF0303_Title,
        messageFormat: () => SR.CF0303_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0303_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0303"));

    /// <summary>cbuffer の中の関数をエントリポイントにしていて、FXC でコンパイルされる。</summary>
    /// <remarks>
    /// FXC は cbuffer の中の関数をエントリポイントにできる。DXC はできない (HL0304)。
    /// Unity 6.6 と、スタンドアロンの FXC / DXC 1.8 で確かめた (2026-10-16)。
    /// </remarks>
    public static DiagnosticDescriptor EntryPointInConstantBuffer { get; } = new(
        id: "HL0303",
        title: () => SR.HL0303_Title,
        messageFormat: () => SR.HL0303_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.HL0303_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0303"));

    /// <summary>cbuffer の中の関数をエントリポイントにしていて、DXC でコンパイルされる。</summary>
    public static DiagnosticDescriptor EntryPointInConstantBufferWithDxc { get; } = new(
        id: "HL0304",
        title: () => SR.HL0304_Title,
        messageFormat: () => SR.HL0304_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0304_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0304"));

    /// <summary>GetAttributeAtVertex に、補間しない頂点の入力でない値を渡している。</summary>
    public static DiagnosticDescriptor AttributeAtVertexInput { get; } = new(
        id: "HL0355",
        title: () => SR.HL0355_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0355_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0355"));

    /// <summary>そのステージで使用できない機能に、エントリポイントから届く。</summary>
    public static DiagnosticDescriptor StageRestrictedFeature { get; } = new(
        id: "HL0356",
        title: () => SR.HL0356_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0356_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0356"));

    /// <summary>呼んでいる関数の定義が、その構成には存在しない。</summary>
    /// <remarks>
    /// <b>「定義があるか」ではなく「その構成に定義があるか」を見る。</b>
    /// 定義が <c>#ifdef</c> の中にあると、宣言だけを見れば揃っているように見え、
    /// シンボルを 1 つずつ有効にした木を見ても、どれかには必ず定義がある。
    /// 食い違うのは「呼ぶ側の条件」と「定義がある条件」の組み合わせであり、
    /// これは出現条件を見なければ判定できない。
    /// </remarks>
    public static DiagnosticDescriptor FunctionDefinitionNotFound { get; } = new(
        id: "CF0311",
        title: () => SR.CF0311_Title,
        messageFormat: () => SR.CF0311_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0311_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0311"));

    /// <summary>使っている変数の宣言が、その構成には存在しない。</summary>
    /// <remarks>
    /// <b>関数についての <see cref="FunctionDefinitionNotFound"/> と同じことを、グローバル変数について言う。</b>
    /// 宣言が <c>#ifdef</c> の中にだけあると、名前はどこかの構成で宣言されているので、
    /// 「宣言されていない識別子」にはならない。
    /// </remarks>
    public static DiagnosticDescriptor VariableDeclarationNotPresent { get; } = new(
        id: "CF0315",
        title: () => SR.CF0315_Title,
        messageFormat: () => SR.CF0315_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0315_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0315"));

    /// <summary>既定値のある仮引数の後ろに、既定値の無い仮引数がある。</summary>
    /// <remarks>FXC (X3044)・DXC 1.8・slangc 2026.19 (E30704) がエラーにする。</remarks>
    public static DiagnosticDescriptor MissingDefaultValue { get; } = new(
        id: "CF0316",
        title: () => SR.CF0316_Title,
        messageFormat: () => SR.CF0316_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0316_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0316"));

    /// <summary>参照している構造体のメンバーが、その構成には存在しない。</summary>
    /// <remarks>
    /// <b>メンバーが「あるか」ではなく「その構成にあるか」を見る。</b>
    /// <c>#ifdef</c> で囲まれたメンバーは、条件を外れた場所からは参照できない。
    /// 1 本の木にはメンバーも参照も両方あるので、
    /// 出現条件を見なければ食い違いに気づけない。
    /// </remarks>
    public static DiagnosticDescriptor StructMemberNotPresent { get; } = new(
        id: "CF0313",
        title: () => SR.CF0313_Title,
        messageFormat: () => SR.CF0313_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0313_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0313"));

    /// <summary>実引数を仮引数の型へ変換できない。</summary>
    /// <remarks>
    /// <b>成分が増える向きの変換だけを見る。</b>
    /// HLSL は成分を減らす変換 (<c>float3</c> → <c>float2</c>) を警告付きで許すが、
    /// 増やす変換は許さない。スカラーからの複製は別で、これは許される。
    /// 確実に誤りと言えるのは増える向きだけである。
    /// </remarks>
    public static DiagnosticDescriptor ArgumentNotConvertible { get; } = new(
        id: "CF0401",
        title: () => SR.CF0401_Title,
        messageFormat: () => SR.CF0401_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0401_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0401"));

    /// <summary>引数の個数が、その構成に存在するどの宣言とも合わない。</summary>
    /// <remarks>
    /// 個数が合う宣言が 1 つも無いということは、その呼び出しは解決できない。
    /// 定義そのものが無い場合 (CF0311) とは区別する。名前はあるが形が合っていない。
    /// </remarks>
    public static DiagnosticDescriptor ArgumentCountMismatch { get; } = new(
        id: "CF0402",
        title: () => SR.CF0402_Title,
        messageFormat: () => SR.CF0402_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0402_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0402"));

    /// <summary>参照しているメンバーが存在しない。</summary>
    /// <remarks>
    /// <b>存在しないことを言い切れる場合だけ報告する。</b>
    /// 対象がこのシェーダー自身が書いた構造体か、成分の数が分かる数値型のときに限る。
    /// 取り込んだヘッダの構造体やテクスチャのメソッドには踏み込まない。
    /// </remarks>
    public static DiagnosticDescriptor MemberNotFound { get; } = new(
        id: "CF0312",
        title: () => SR.CF0312_Title,
        messageFormat: () => SR.CF0312_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0312_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0312"));

    /// <summary><c>out</c> の引数に、書き戻せない式を渡している。</summary>
    /// <remarks>
    /// <c>out</c> / <c>inout</c> は呼び出し側の変数へ書き戻す。
    /// リテラルや関数の戻り値には書き戻す先が無い。
    /// </remarks>
    public static DiagnosticDescriptor ArgumentNotAssignable { get; } = new(
        id: "CF0403",
        title: () => SR.CF0403_Title,
        messageFormat: () => SR.CF0403_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0403_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0403"));

    /// <summary>代入や初期化で、値を代入先の型へ変換できない。</summary>
    /// <remarks>
    /// 判定は引数の受け渡し (CF0401) と同じである。
    /// 成分が増える向きだけを誤りとする。
    /// </remarks>
    public static DiagnosticDescriptor ValueNotConvertible { get; } = new(
        id: "CF0410",
        title: () => SR.CF0410_Title,

        // {2} は「どの構成でそうなるか」の注記。構成によらず型が決まる場合は空になる。
        messageFormat: () => SR.CF0410_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0410_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0410"));

    /// <summary><c>return</c> の値が関数の戻り値の型と合わない。</summary>
    public static DiagnosticDescriptor ReturnNotConvertible { get; } = new(
        id: "CF0411",
        title: () => SR.CF0411_Title,

        // {3} は「どの構成でそうなるか」の注記。構成によらず型が決まる場合は空になる。
        messageFormat: () => SR.CF0411_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0411_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0411"));

    /// <summary>構成によっては、渡すときに成分が落ちる。</summary>
    /// <remarks>
    /// <para>
    /// <b>条件ごとに違う型で宣言した名前だけを見る。</b>
    /// 成分を減らす変換そのものは HLSL が警告付きで通すものであり、
    /// 意図して書く場面も多い。どこでも報告すると、意図した切り捨てに埋もれて読まれなくなる。
    /// </para>
    /// <para>
    /// 条件ごとに宣言を書き分けた場合は事情が違う。
    /// 書いた本人は両方の構成を意識しているのに、
    /// 片方の構成でだけ値が黙って落ちる形になっている。
    /// 「どちらの構成でも同じように動く」という思い込みは、
    /// その構成でのみ現れる不具合として後から出てくる。
    /// </para>
    /// <para>
    /// 通るコードなので警告にとどめる。エラーにすると、
    /// 意図して切り捨てている構成を持つシェーダーがビルドできなくなる。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor ConditionalTruncation { get; } = new(
        id: "CF0413",
        title: () => SR.CF0413_Title,
        messageFormat: () => SR.CF0413_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.CF0413_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0413"));

    /// <summary>値を返さずに関数を抜ける経路がある。</summary>
    /// <remarks>
    /// <b>「抜けない経路がある」ことを言い切れる場合だけ報告する。</b>
    /// 知らない形の文は「抜ける」に倒して数える。
    /// そうしないと、実際には必ず返している関数を誤って指摘することになる。
    /// </remarks>
    public static DiagnosticDescriptor MissingReturn { get; } = new(
        id: "CF0501",
        title: () => SR.CF0501_Title,
        messageFormat: () => SR.CF0501_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0501_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0501"));

    /// <summary>波括弧による初期化の要素の個数が合わない。</summary>
    public static DiagnosticDescriptor InitializerCountMismatch { get; } = new(
        id: "CF0412",
        title: () => SR.CF0412_Title,
        messageFormat: () => SR.CF0412_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0412_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0412"));

    /// <summary>宣言されていない識別子を使っている。</summary>
    /// <remarks>
    /// <b>宣言をすべて把握できているときだけ働く。</b>
    /// 取り込めなかったヘッダがあると、そこにある宣言が見えないまま
    /// 「宣言されていない」と言うことになる。
    /// </remarks>
    public static DiagnosticDescriptor UndeclaredIdentifier { get; } = new(
        id: "CF0310",
        title: () => SR.CF0310_Title,
        messageFormat: () => SR.CF0310_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0310_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0310"));

    /// <summary>同じ名前を 2 回宣言している。</summary>
    /// <remarks>
    /// <para>
    /// <b>同時に成り立たない条件で分けて宣言している形は報告しない。</b>
    /// <c>#ifdef</c> の両方の分岐に同じ名前を書くのは普通の書き方であり、
    /// 1 本の木に並べたからといって二重宣言ではない。
    /// 2 つの出現条件を掛け合わせて、成り立つ構成があるときだけ報告する。
    /// </para>
    /// <para>
    /// <b>関数は形まで見る。</b>
    /// HLSL は多重定義を許すので、名前が同じでも仮引数の型が違えば誤りではない。
    /// 宣言だけ (プロトタイプ) を先に書く形も正しい。
    /// 同じ形の実装が 2 つあるときだけ報告する。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor Redeclaration { get; } = new(
        id: "CF0314",
        title: () => SR.CF0314_Title,
        messageFormat: () => SR.CF0314_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0314_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0314"));

    /// <summary>数値型コンストラクタの引数の個数が合わない。</summary>
    /// <remarks>
    /// <c>float3(1, 2)</c> のように、成分の数と書いた値の数が合わない形。
    /// 1 つだけ渡す形はスカラーの複製と切り捨てが許されるので別に扱う。
    /// </remarks>
    public static DiagnosticDescriptor ConstructorArgumentMismatch { get; } = new(
        id: "CF0404",
        title: () => SR.CF0404_Title,
        messageFormat: () => SR.CF0404_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0404_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0404"));

    /// <summary>同じレジスタを 2 つ以上の宣言が使っている。</summary>
    /// <remarks>
    /// レジスタの種類 (<c>b</c> / <c>t</c> / <c>s</c> / <c>u</c>) ごとに別の空間である。
    /// <c>b0</c> と <c>t0</c> は衝突しない。
    /// </remarks>
    public static DiagnosticDescriptor DuplicateRegister { get; } = new(
        id: "HL0211",
        title: () => SR.HL0211_Title,
        messageFormat: () => SR.HL0211_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0211_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0211"));

    /// <summary>配列の添字が範囲を超えている。</summary>
    /// <remarks>
    /// 添字も長さも数字で書かれている場合だけ判定する。
    /// 変数の添字は実行時に決まるので、ここでは何も言えない。
    /// </remarks>
    public static DiagnosticDescriptor ArrayIndexOutOfBounds { get; } = new(
        id: "CF0510",
        title: () => SR.CF0510_Title,
        messageFormat: () => SR.CF0510_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0510_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0510"));

    /// <summary>整数のリテラルが 32 ビットに収まらない。</summary>
    /// <remarks>
    /// <b>字句解析ツールは値を検査しない。</b>
    /// リテラルとして読めることだけを保証し、範囲の検査はここへ委ねている。
    /// </remarks>
    public static DiagnosticDescriptor LiteralTruncated { get; } = new(
        id: "CF0511",
        title: () => SR.CF0511_Title,
        messageFormat: () => SR.CF0511_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.CF0511_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0511"));

    /// <summary>配列の仮引数に、形の合わない実引数を渡している。</summary>
    /// <remarks>
    /// 配列は要素の型と長さの両方が一致していなければならない。
    /// 成分を減らす変換も、長さの違う配列の受け渡しも許されない。
    /// </remarks>
    public static DiagnosticDescriptor ArrayArgumentMismatch { get; } = new(
        id: "CF0405",
        title: () => SR.CF0405_Title,
        messageFormat: () => SR.CF0405_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0405_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0405"));

    /// <summary>template の型引数を、実引数から 1 つに決められない (HLSL 2021)。</summary>
    /// <remarks>
    /// 同じ型引数に当たる実引数の型は完全に一致しなければならない。
    /// 接尾辞の無い数 (<c>1.0</c>) は <c>float</c> とは別の型として推論される。DXC で確かめた。
    /// </remarks>
    public static DiagnosticDescriptor TemplateArgumentConflict { get; } = new(
        id: "HL0345",
        title: () => SR.HL0345_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0345_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0345"));

    /// <summary>構造体の値に、使えない演算子を使っている。または多重定義できない演算子を定義している。</summary>
    /// <remarks>
    /// 演算子は数値型の値にしか使えない。HLSL 2021 では、構造体の中で定義した演算子だけが構造体の左辺に使える。
    /// 条件演算子は構造体を選べない。<c>++</c> / <c>--</c> / 複合代入 / <c>&lt;&lt;</c> / <c>&gt;&gt;</c> は多重定義できない。
    /// どれも DXC で確かめた。
    /// </remarks>
    public static DiagnosticDescriptor StructOperatorNotAvailable { get; } = new(
        id: "CF0406",
        title: () => SR.CF0406_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0406_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0406"));

    /// <summary><c>for</c> の初期化で宣言した変数を、ループの外で使っている (HLSL 2021 へ移せない)。</summary>
    /// <remarks>FXC と DXC 2021 より前は通るが、DXC 2021 はエラーにする。手元の FXC / DXC 1.8 で確かめた。</remarks>
    public static DiagnosticDescriptor LoopVariableOutsideLoop { get; } = new(
        id: "HL0354",
        title: () => SR.HL0354_Title,
        messageFormat: () => SR.HL0354_MessageFormat,
        category: "Portability",
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.HL0354_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0354"));

    /// <summary>HLSL 2021 で、ベクトルや行列に <c>&amp;&amp;</c> / <c>||</c> / <c>?:</c> を使っている。</summary>
    /// <remarks>HLSL 2021 ではこれらが短絡評価になり、スカラーにしか使えない。DXC 1.8 で確かめた。</remarks>
    public static DiagnosticDescriptor VectorLogicalOperator { get; } = new(
        id: "HL0349",
        title: () => SR.HL0349_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0349_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0349"));

    /// <summary>構造体の値を増減している (FXC では何もしない)。</summary>
    /// <remarks>
    /// FXC は構造体自身への <c>++</c> / <c>--</c> をエラーにせず、何もしないコードにする。
    /// DXC はどの版でもエラーにする (CF0406)。手元の FXC と、Unity 2022.3〜6.6 の FXC で確かめた。
    /// </remarks>
    public static DiagnosticDescriptor StructIncrementIgnored { get; } = new(
        id: "HL0348",
        title: () => SR.HL0348_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.HL0348_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0348"));

    /// <summary>enum の値を、変換できない型との間でやり取りしている。または使えない演算子を使っている (HLSL 2021)。</summary>
    /// <remarks>
    /// enum の型へ入れられるのは同じ enum の値だけである。<c>enum class</c> の値は数へ暗黙に変換されず、
    /// <c>==</c> / <c>!=</c> (同じ enum どうし) のほかに演算子を使えない。DXC で確かめた。
    /// </remarks>
    public static DiagnosticDescriptor EnumValueMismatch { get; } = new(
        id: "HL0347",
        title: () => SR.HL0347_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0347_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0347"));
}
