using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.CFamily;

/// <summary>
/// HLSL の字句解析・プリプロセス・構文解析が報告するルール定義。
/// </summary>
internal static class ShaderDescriptors
{
    /// <summary>構文エラー。</summary>
    public static DiagnosticDescriptor SyntaxError { get; } = new(
        id: "CF0001",
        title: () => SR.CF0001_Title,
        messageFormat: static () => "{0}",
        category: "Syntax",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0001_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0001"));

    /// <summary>そのバージョンで使えない予約語 (GLSL の「Reserved word.」)。</summary>
    /// <remarks>
    /// <see cref="SyntaxError"/> と同じ CF0001 として報告する。glslang は予約語を報告した後もキーワードとして読み進めるので、
    /// 構文木は壊れていない。宣言が無いことを根拠にする検査を止めない (ShaderCompilation.BreaksAnalysis)。
    /// </remarks>
    public static DiagnosticDescriptor ReservedWord { get; } = new(
        id: "CF0001",
        title: () => SR.CF0001_Title,
        messageFormat: static () => "{0}",
        category: "Syntax",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0001_ReservedWord_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0001"));

    /// <summary>構文木を壊さない構文の誤り (GLSL の、仮引数の既定値など)。</summary>
    /// <remarks>
    /// <see cref="SyntaxError"/> と同じ CF0001 として報告する。<see cref="ReservedWord"/> と同じく、構文としては読めていて、
    /// glslang も報告した後に読み進めるものに使う。宣言が無いことを根拠にする検査を止めない (ShaderCompilation.BreaksAnalysis)。
    /// </remarks>
    public static DiagnosticDescriptor RecoverableSyntaxError { get; } = new(
        id: "CF0001",
        title: () => SR.CF0001_Title,
        messageFormat: static () => "{0}",
        category: "Syntax",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0001_Recoverable_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0001"));

    /// <summary>プリプロセッサ指令の誤り。</summary>
    public static DiagnosticDescriptor PreprocessorError { get; } = new(
        id: "CF0002",
        title: () => SR.CF0002_Title,
        messageFormat: static () => "{0}",
        category: "Syntax",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0002_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0002"));

    /// <summary>この解析ツールが解釈できない宣言。</summary>
    /// <remarks>
    /// <para>
    /// <b>HLSL の <c>class</c> と <c>interface</c> は、この解析ツールが持っていない概念である。</b>
    /// 型の評価器が持つのは <c>ShaderTypeClass</c> の粗い分類と、
    /// 構造体のフィールド名から型名への対応だけである。
    /// 「インターフェイスが要求するメソッド一式」も「クラスが実装したメソッド一式」も
    /// どこにも作られないため、両者を突き合わせる検査 (HLSL の X3108 / X3126) は行えない。
    /// </para>
    /// <para>
    /// <b>何も伝えずに変数宣言として取り込んでいたほうが危険だった。</b>
    /// <c>interface IBase { ... };</c> は
    /// 「<c>interface</c> 型の変数 <c>IBase</c>」として解析され、
    /// 波括弧の中身は <c>sampler_state { ... }</c> を読み飛ばす経路
    /// (<c>ParseDeclaratorRest</c>) が丸ごと捨てていた。
    /// 診断は 1 件も出ず、中にあるメソッドもフィールドも存在しないものとして扱われる。
    /// 指摘が出ないことを「問題が無い」と受け取られてはならない。
    /// </para>
    /// <para>
    /// <b>この診断はブロックの解析結果そのものを信用できないものにする。</b>
    /// <c>ShaderCompilation.HasCompleteDependencies</c> は
    /// ブロックの診断が空であることを条件にしているため、
    /// 「無いこと」を根拠とするルールはこのブロックでは何も報告しなくなり、
    /// 見送ったことは <c>CF0101</c> が伝える。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor UnsupportedDeclaration { get; } = new(
        id: "HL0003",
        title: () => SR.HL0003_Title,
        messageFormat: () => SR.HL0003_MessageFormat,
        category: "Syntax",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.HL0003_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("HL0003"));

    /// <summary><c>#ifdef</c> / <c>#ifndef</c> の名前の後ろに記述がある。</summary>
    /// <remarks>
    /// <para>
    /// <b>名前の後ろは、何も伝えられずに捨てられる。</b>
    /// <c>#ifdef A0 || A1</c> は <c>#ifdef A0</c> と同じ意味になり、<c>A1</c> はどこにも効かない。
    /// コンパイルは通るので、書いた本人は「A0 か A1 のとき」のつもりのまま気づけない。
    /// </para>
    /// <para>
    /// 捨てた名前は、条件で参照したものとして数えない。見られていない以上、
    /// <c>CF0202</c> (宣言したシンボルが条件に現れない) はそのまま正しい。
    /// ただし <c>CF0202</c> はシンボルの宣言を指すので、原因の行が分からない。
    /// この診断は書いた行そのものを指す。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor ExtraTokensAfterConditionName { get; } = new(
        id: "CF0003",
        title: () => SR.CF0003_Title,
        messageFormat: () => SR.CF0003_MessageFormat,
        category: "Correctness",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.CF0003_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0003"));

    /// <summary>マクロを中身を変えて定義し直している。</summary>
    /// <remarks>
    /// <b>コンパイラは警告にするだけで、後の定義を使ってコンパイルを続ける。</b>
    /// DXC は <c>-Wmacro-redefined</c>、FXC は X1519 の警告である。
    /// 以前はプリプロセッサ指令の誤り (CF0002、エラー) として報告し、そのブロックの検査を止めていた。
    /// </remarks>
    public static DiagnosticDescriptor MacroRedefinition { get; } = new(
        id: "CF0004",
        title: () => SR.CF0004_Title,
        messageFormat: static () => "{0}",
        category: "Correctness",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.CF0004_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0004"));

    /// <summary>include の循環参照。</summary>
    public static DiagnosticDescriptor CircularInclude { get; } = new(
        id: "CF0020",
        title: () => SR.CF0020_Title,
        messageFormat: () => SR.CF0020_MessageFormat,
        category: "Correctness",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0020_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0020"));

    /// <summary>宣言されていないシンボルを条件に使っている。</summary>
    /// <remarks>
    /// <b>その分岐は決して有効にならない。</b>
    /// シンボルはシェーダー自身が <c>#pragma shader_feature</c> などで
    /// 宣言して初めてマテリアルから切り替えられる。
    /// 綴りを 1 文字誤っただけで、その機能が丸ごと入らないまま出荷されうる。
    /// </remarks>
    public static DiagnosticDescriptor UndeclaredSymbol { get; } = new(
        id: "CF0201",
        title: () => SR.CF0201_Title,
        messageFormat: () => SR.CF0201_MessageFormat,
        category: "Correctness",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.CF0201_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0201"));

    /// <summary>宣言したシンボルがどこでも使われていない。</summary>
    /// <remarks>
    /// シンボルは 1 つ増えるごとにバリアントの数を倍にする。
    /// 使っていない宣言はビルド時間とメモリをそのぶん消費する。
    /// </remarks>
    public static DiagnosticDescriptor UnusedSymbol { get; } = new(
        id: "CF0202",
        title: () => SR.CF0202_Title,
        messageFormat: () => SR.CF0202_MessageFormat,
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.CF0202_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0202"));

    /// <summary>どの構成でも成り立たない条件を書いている。</summary>
    /// <remarks>
    /// <para>
    /// <b>Unity は有効なシンボルを値 1 のマクロとして定義する。</b>
    /// <c>#if _A == 2</c> は <c>_A</c> を有効にしても無効にしても成り立たず、その分岐は決してコンパイルに含まれない。
    /// 同じ <c>#pragma</c> 行のシンボルを両方求める条件も、実在する構成では成り立たない。
    /// </para>
    /// <para>
    /// 書いた側は通るつもりでいることが多いので、警告ではなく情報として知らせる。
    /// 意図して無効にしている分岐なら、そのまま抑制すればよい。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor NeverTrueCondition { get; } = new(
        id: "CF0203",
        title: () => SR.CF0203_Title,
        messageFormat: () => SR.CF0203_MessageFormat,
        category: "Correctness",
        defaultSeverity: DiagnosticSeverity.Info,
        description: () => SR.CF0203_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0203"));

    /// <summary>include を解決できなかった。</summary>
    /// <remarks>
    /// <para>
    /// <b>取り込めないヘッダがあるなら、それは誤りである。</b>
    /// 解決できないヘッダの中身は、そこで定義されるマクロも型も宣言も分からない。
    /// その状態で出す指摘は、根拠が欠けたまま出す指摘である。
    /// かつては警告にして解析を続けていたが、
    /// 「Unity のヘッダが引けないまま精度だけが落ちた結果」を
    /// 利用者が信じてしまう形になっていた。
    /// </para>
    /// <para>
    /// <b>1 件も解決できないときは、原因はパスではなく環境である。</b>
    /// その場合はこの診断を 1 行ずつ並べるのではなく、
    /// <c>TOOL0004</c> がファイルごとに 1 件だけ、直し方とともに報告する。
    /// </para>
    /// <para>
    /// <c>PreprocessorOptions.ReportUnresolvedIncludes</c> は、
    /// プリプロセッサ単体を試すときに全件を見るための入口として残してある。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor UnresolvedInclude { get; } = new(
        id: "CF0021",
        title: () => SR.CF0021_Title,
        messageFormat: () => SR.CF0021_MessageFormat,
        category: "Correctness",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.CF0021_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("CF0021"));
}
