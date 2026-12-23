using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.CFamily;

/// <summary>HLSL の字句解析・プリプロセス・構文解析が報告するルール定義。</summary>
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
    /// 構文木は壊れていない。宣言が存在しないことを根拠にする検査を止めない (ShaderCompilation.BreaksAnalysis)。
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
    /// glslang も報告した後に読み進めるものに使う。宣言が存在しないことを根拠にする検査を止めない (ShaderCompilation.BreaksAnalysis)。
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

    /// <summary>対象環境で使用できない構文の診断 (HL0003)。</summary>
    /// <remarks>
    /// 構文の解析が不完全なブロックでは、宣言が存在しないことを根拠とする診断を抑止する。
    /// 解析を省略したことは CF0101 が伝える。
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
    /// 名前の後ろは、何も伝えられずに捨てられる。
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
    /// コンパイラは警告にするだけで、後の定義を使ってコンパイルを続ける。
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
    /// その分岐は決して有効にならない。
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
    /// <remarks>シンボルは 1 つ増えるごとにバリアントの数を倍にする。使っていない宣言はビルド時間とメモリをそのぶん消費する。</remarks>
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
    /// Unity は有効なシンボルを値 1 のマクロとして定義する。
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
    /// 一件も解決できない場合は、環境設定を見直せるように TOOL0004 をファイルごとに報告する。
    /// 前処理単体で全件を確認する場合は <c>PreprocessorOptions.ReportUnresolvedIncludes</c> を使用する。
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
