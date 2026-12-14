using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Core.Analysis;

/// <summary>
/// 解析基盤そのものが報告するルール定義。
/// </summary>
/// <remarks>
/// <c>TOOL</c> 接頭辞はツール自身の問題を表し、シェーダーコードの問題を表す
/// <c>SL</c> / <c>HL</c> / <c>URP</c> / <c>USER</c> とは区別する。
/// </remarks>
internal static class WellKnownDescriptors
{
    /// <summary>
    /// アナライザの実行中に予期しない例外が発生したことを表す。
    /// </summary>
    /// <remarks>
    /// <para>
    /// アナライザが投げた例外は捕捉してこの診断に変換し、他のアナライザの実行は継続する。
    /// 1 つのルールの不具合で解析全体が停止すると、CI が丸ごと落ちて
    /// 他の正しい指摘まで届かなくなるためである。
    /// </para>
    /// <para>
    /// 既定の重要度を警告にしているのは、この診断がシェーダーコードの問題ではなく
    /// ツール側の問題であり、利用者のビルドを止める筋合いが無いためである。
    /// ただし何も伝えずに握り潰すと不具合が発見されないので、必ず表には出す。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor AnalyzerThrew { get; } = new(
        id: "TOOL0001",
        title: () => SR.TOOL0001_Title,
        messageFormat: () => SR.TOOL0001_MessageFormat,
        category: "Tool",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.TOOL0001_Description);

    /// <summary>
    /// ファイルの読み込みに失敗したことを表す。
    /// </summary>
    public static DiagnosticDescriptor FileReadFailed { get; } = new(
        id: "TOOL0002",
        title: () => SR.TOOL0002_Title,
        messageFormat: () => SR.TOOL0002_MessageFormat,
        category: "Tool",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.TOOL0002_Description);

    /// <summary>
    /// 設定ファイルの内容に問題があることを表す。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>設定ファイルの誤りを、何も伝えずに無視してはならない。</b>
    /// キーの綴りを間違えただけで、設定したつもりのルールが効かないまま運用される。
    /// 「指摘が出ない」ことを「問題が無い」と受け取られる状態は、
    /// 静的解析の導入で最も避けたい失敗である。
    /// </para>
    /// <para>
    /// 設定ファイル自身の位置を指して報告するので、
    /// 他の指摘と同じように行番号つきで表示される。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor ConfigurationProblem { get; } = new(
        id: "TOOL0003",
        title: () => SR.TOOL0003_Title,
        messageFormat: static () => "{0}",
        category: "Tool",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.TOOL0003_Description);

    /// <summary>
    /// 取り込むヘッダが 1 つも解決できないことを表す。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Unity のヘッダは、あるものとして扱う。</b>
    /// <c>Packages/com.unity.render-pipelines.universal/...</c> を引けない状態は、
    /// 「シェーダーの誤り」ではなく「解析の前提が揃っていない」状態である。
    /// その状態で出した指摘は、ヘッダの中身を知らないまま出した指摘であり、
    /// 出ないことも当てにならない。だから続けずにエラーにする。
    /// </para>
    /// <para>
    /// <b>1 行ずつ報告しない。</b>
    /// 環境が揃っていなければパッケージ配下のヘッダは軒並み引けず、
    /// <c>CF0021</c> を 1 行ずつ並べると出力が埋まって直し方が読めなくなる。
    /// 原因は 1 つなので、ファイルごとに 1 件、直し方とともに報告する。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor IncludesUnavailable { get; } = new(
        id: "TOOL0004",
        title: () => SR.TOOL0004_Title,
        messageFormat: () => SR.TOOL0004_MessageFormat,
        category: "Tool",
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.TOOL0004_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("TOOL0004"));

    /// <summary>
    /// アナライザが、申告していないルールを報告したことを表す。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>何も伝えずに通してはならない。</b>
    /// <see cref="DiagnosticAnalyzer.SupportedDiagnostics"/> の一覧は
    /// 「設定でこのルールを無効にできるか」「<c>--list-rules</c> に出るか」を決めている。
    /// 申告漏れのルールは<b>設定ファイルから無効にできず、一覧にも出ない</b>。
    /// 利用者から見ると「消し方の分からない指摘」になる。
    /// </para>
    /// <para>
    /// <b>報告そのものは通す。</b>
    /// 指摘の中身は正しいかもしれないので、捨てると本当の問題を隠すことになる。
    /// 指摘は出したうえで、申告漏れも別に報告する。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor UndeclaredRuleReported { get; } = new(
        id: "TOOL0005",
        title: () => SR.TOOL0005_Title,
        messageFormat: () => SR.TOOL0005_MessageFormat,
        category: "Tool",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.TOOL0005_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("TOOL0005"));

    /// <summary>
    /// メッセージの書式と、渡された引数の数が食い違っていることを表す。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>書式のまま出力されるのを、何も伝えずに見過ごさない。</b>
    /// 引数が足りないと <c>string.Format</c> は失敗し、
    /// 利用者の画面には <c>'{0}' は宣言されていません</c> のような
    /// <b>穴の空いたままのメッセージ</b>が出る。
    /// 出力としては成立してしまうので、テストが無ければ気づかれない。
    /// </para>
    /// <para>
    /// 実装の誤りなので、シェーダーの問題を表す重要度は与えない。
    /// </para>
    /// </remarks>
    public static DiagnosticDescriptor MessageArgumentMismatch { get; } = new(
        id: "TOOL0006",
        title: () => SR.TOOL0006_Title,
        messageFormat: () => SR.TOOL0006_MessageFormat,
        category: "Tool",
        defaultSeverity: DiagnosticSeverity.Warning,
        description: () => SR.TOOL0006_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("TOOL0006"));
}
