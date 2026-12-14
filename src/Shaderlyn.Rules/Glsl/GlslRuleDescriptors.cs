using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Rules.Glsl;

/// <summary>
/// GLSL にしか無いルール (GL) の定義。
/// </summary>
/// <remarks>
/// どれも glslang 16.6.0 が誤りにするものである。glslang の検査を移して、同じ所で同じ誤りを伝える。
/// </remarks>
internal static class GlslRuleDescriptors
{
    private const string CorrectnessCategory = "Correctness";

    /// <summary>その <c>#version</c>・プロファイル・拡張・SPIR-V のバージョンでは使えない。</summary>
    /// <remarks>
    /// glslang の <c>requireExtensions</c> (「required extension not requested」)、<c>profileRequires</c> (「not supported for this version or the enabled extensions」)、
    /// <c>requireProfile</c> (「not supported with this profile」)、<c>requireSpv</c> (「requires SPIR-V 1.3」) に当たる。
    /// 文の <c>{0}</c> は、何が使えないかと、どうすれば使えるか。
    /// </remarks>
    public static DiagnosticDescriptor NotAvailable { get; } = new(
        id: "GL0001",
        title: () => SR.GL0001_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0001_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0001"));

    /// <summary>そのステージでは使えない。</summary>
    /// <remarks>glslang の <c>requireStage</c> (「not supported in this stage」) に当たる。</remarks>
    public static DiagnosticDescriptor NotAvailableInStage { get; } = new(
        id: "GL0002",
        title: () => SR.GL0002_Title,
        messageFormat: () => SR.GL0002_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0002_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0002"));

    /// <summary>GLSL のプリプロセッサの指令の誤り。</summary>
    /// <remarks>
    /// glslang の Pp.cpp の誤り (「undefined macro in expression not allowed in es profile」など) に当たる。文の <c>{0}</c> は理由。
    /// 構文の誤り (CF0001 / CF0002) と違い、解析は止めない。
    /// </remarks>
    public static DiagnosticDescriptor PreprocessorDirective { get; } = new(
        id: "GL0003",
        title: () => SR.GL0003_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0003_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0003"));

    /// <summary>修飾子をここに書けない。</summary>
    /// <remarks>glslang の <c>globalCheck</c> (「not allowed in nested scope」) などに当たる。文の <c>{0}</c> は、何をどこに書けないか。</remarks>
    public static DiagnosticDescriptor QualifierNotAllowed { get; } = new(
        id: "GL0101",
        title: () => SR.GL0101_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0101_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0101"));

    /// <summary><c>layout(…)</c> に、無い名前を書いた。</summary>
    /// <remarks>
    /// glslang の <c>setLayoutQualifier</c> の「unrecognized layout identifier」と「there is no such layout identifier for this stage taking an assigned value」に当たる。
    /// 文の <c>{0}</c> は、何がなぜ使えないか。
    /// </remarks>
    public static DiagnosticDescriptor UnknownLayoutIdentifier { get; } = new(
        id: "GL0102",
        title: () => SR.GL0102_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0102_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0102"));

    /// <summary><c>layout(…)</c> の値が正しくない。</summary>
    /// <remarks>
    /// glslang の <c>setLayoutQualifier</c> の値の検査 (「cannot be negative」「must be a power of 2」「needs a literal integer」「location is too large」など) に当たる。
    /// 文の <c>{0}</c> は、どの値がなぜ正しくないか。
    /// </remarks>
    public static DiagnosticDescriptor InvalidLayoutValue { get; } = new(
        id: "GL0103",
        title: () => SR.GL0103_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0103_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0103"));

    /// <summary><c>layout(…)</c> に要る指定が無い。</summary>
    /// <remarks>
    /// glslang の「layout(binding=X) is required」「requires an input_attachment_index layout qualifier」
    /// 「SPIR-V requires location for user input/output」「format requires readonly or writeonly memory qualifier」などに当たる。
    /// 文の <c>{0}</c> は、何に何が要るか。
    /// </remarks>
    public static DiagnosticDescriptor LayoutRequired { get; } = new(
        id: "GL0104",
        title: () => SR.GL0104_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0104_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0104"));

    /// <summary>演算子をその型の組に使えない。</summary>
    /// <remarks>glslang の「wrong operand types: no operation '+' exists that takes …」と「wrong operand type」に当たる。文の <c>{0}</c> は、どの演算子をどの型に使ったか。</remarks>
    public static DiagnosticDescriptor WrongOperandTypes { get; } = new(
        id: "GL0301",
        title: () => SR.GL0301_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0301_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0301"));

    /// <summary>組み込み関数に、実引数の型に合う形が無い。</summary>
    /// <remarks>glslang の「no matching overloaded function found」のうち、組み込み関数のものに当たる。</remarks>
    public static DiagnosticDescriptor NoMatchingBuiltin { get; } = new(
        id: "GL0302",
        title: () => SR.GL0302_Title,
        messageFormat: () => SR.GL0302_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0302_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0302"));

    /// <summary>組み込み関数の、定数でなければならない実引数に、定数でない式を渡した。</summary>
    /// <remarks>glslang の「argument must be compile-time constant」に当たる。文の <c>{0}</c> は、どの実引数か。</remarks>
    public static DiagnosticDescriptor ConstantArgumentRequired { get; } = new(
        id: "GL0303",
        title: () => SR.GL0303_Title,
        messageFormat: () => SR.GL0303_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0303_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0303"));

    /// <summary>組み込み関数の実引数の値が、使える範囲の外にある。</summary>
    /// <remarks>glslang の「value is out of range」「argument must be a power of 2」などに当たる。文の <c>{0}</c> は実引数、<c>{1}</c> は使える値。</remarks>
    public static DiagnosticDescriptor ArgumentOutOfRange { get; } = new(
        id: "GL0304",
        title: () => SR.GL0304_Title,
        messageFormat: () => SR.GL0304_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0304_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0304"));

    /// <summary>組み込み関数を、呼べない場所で呼んでいる。</summary>
    /// <remarks>
    /// glslang の <c>checkLocation</c> (「tessellation control barrier() cannot be placed within flow control」
    /// 「beginInvocationInterlockARB() must only be called once」など) に当たる。文の <c>{0}</c> は関数、<c>{1}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor CallNotAllowedHere { get; } = new(
        id: "GL0305",
        title: () => SR.GL0305_Title,
        messageFormat: () => SR.GL0305_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0305_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0305"));

    /// <summary>組み込み関数に、決まった種類の変数でなければならない実引数として、別のものを渡している。</summary>
    /// <remarks>
    /// glslang の「first argument must be an interpolant, or interpolant-array element」
    /// 「Only l-values corresponding to shader block storage or shared variables can be used with atomic memory functions」などに当たる。
    /// 文の <c>{0}</c> は関数、<c>{1}</c> は実引数の番号、<c>{2}</c> は要るもの。
    /// </remarks>
    public static DiagnosticDescriptor VariableArgumentRequired { get; } = new(
        id: "GL0306",
        title: () => SR.GL0306_Title,
        messageFormat: () => SR.GL0306_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0306_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0306"));

    /// <summary>定数の添字が、配列・ベクトル・行列の範囲の外にある。</summary>
    /// <remarks>
    /// glslang の <c>checkIndex</c> (「index out of range」「array index out of range」「vector index out of range」「matrix index out of range」) に当たる。
    /// 文の <c>{0}</c> は添字の値、<c>{1}</c> は範囲。
    /// </remarks>
    public static DiagnosticDescriptor IndexOutOfRange { get; } = new(
        id: "GL0307",
        title: () => SR.GL0307_Title,
        messageFormat: () => SR.GL0307_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0307_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0307"));

    /// <summary>大きさの決まっていない配列を、定数でない添字で引くか、<c>length()</c> で長さを求めている。</summary>
    /// <remarks>
    /// glslang の「array must be redeclared with a size before being indexed with a variable」
    /// 「array must be declared with a size before using this method」に当たる。文の <c>{0}</c> は配列、<c>{1}</c> はしたこと。
    /// </remarks>
    public static DiagnosticDescriptor UnsizedArrayUse { get; } = new(
        id: "GL0308",
        title: () => SR.GL0308_Title,
        messageFormat: () => SR.GL0308_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0308_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0308"));

    /// <summary>書き込めない値に書き込んでいる。</summary>
    /// <remarks>
    /// glslang の <c>lValueErrorCheck</c> (「l-value required」「can't modify a const」「can't modify a uniform」
    /// 「can't modify shader input」「can't modify a readonly buffer」など) に当たる。文の <c>{0}</c> は書き込む先、<c>{1}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor NotWritable { get; } = new(
        id: "GL0309",
        title: () => SR.GL0309_Title,
        messageFormat: () => SR.GL0309_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0309_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0309"));

    /// <summary>writeonly の値を読んでいる。</summary>
    /// <remarks>glslang の <c>rValueErrorCheck</c> (「can't read from writeonly object」) に当たる。文の <c>{0}</c> は変数。</remarks>
    public static DiagnosticDescriptor WriteOnlyRead { get; } = new(
        id: "GL0310",
        title: () => SR.GL0310_Title,
        messageFormat: () => SR.GL0310_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0310_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0310"));

    /// <summary>条件が bool のスカラーでない。</summary>
    /// <remarks>glslang の <c>boolCheck</c> (「boolean expression expected」) に当たる。文の <c>{0}</c> は条件の型。</remarks>
    public static DiagnosticDescriptor BooleanExpected { get; } = new(
        id: "GL0311",
        title: () => SR.GL0311_Title,
        messageFormat: () => SR.GL0311_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0311_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0311"));
    /// <summary>変数を関数として呼んでいる。</summary>
    public static DiagnosticDescriptor VariableCalled { get; } = new(
        id: "GL0312",
        title: () => SR.GL0312_Title,
        messageFormat: () => SR.GL0312_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0312_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0312"));

    /// <summary>サンプラーかイメージの実引数の修飾子が、仮引数と合わない。</summary>
    public static DiagnosticDescriptor ArgumentQualifierMismatch { get; } = new(
        id: "GL0313",
        title: () => SR.GL0313_Title,
        messageFormat: () => SR.GL0313_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0313_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0313"));

    /// <summary>スコープとセマンティクスを取るアトミックとバリアの関数で、セマンティクスの組み合わせが正しくない。</summary>
    public static DiagnosticDescriptor InvalidMemorySemantics { get; } = new(
        id: "GL0314",
        title: () => SR.GL0314_Title,
        messageFormat: () => SR.GL0314_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0314_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0314"));

    /// <summary>整数のリテラルが 32 ビットに収まらないか、8 進数に 8 と 9 を書いている。</summary>
    public static DiagnosticDescriptor LiteralOutOfRange { get; } = new(
        id: "GL0315",
        title: () => SR.GL0315_Title,
        messageFormat: () => SR.GL0315_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0315_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0315"));

    /// <summary>添字・switch の条件・case のラベルが整数のスカラーでない。</summary>
    /// <remarks>
    /// glslang の <c>integerCheck</c> (「scalar integer expression required」) と、<c>addSwitch</c> の
    /// 「condition must be a scalar integer expression」に当たる。文の <c>{0}</c> は場所、<c>{1}</c> は型。
    /// </remarks>
    public static DiagnosticDescriptor IntegerScalarRequired { get; } = new(
        id: "GL0316",
        title: () => SR.GL0316_Title,
        messageFormat: () => SR.GL0316_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0316_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0316"));

    /// <summary>定数の式でなければならない所に、定数でない式を書いた。</summary>
    /// <remarks>
    /// glslang の <c>arraySizeCheck</c> (「array size must be a constant integer expression」) と、
    /// <c>executeInitializer</c> の「global const initializers must be constant」に当たる。文の <c>{0}</c> は場所。
    /// </remarks>
    public static DiagnosticDescriptor ConstantExpressionRequired { get; } = new(
        id: "GL0317",
        title: () => SR.GL0317_Title,
        messageFormat: () => SR.GL0317_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0317_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0317"));

    /// <summary><c>const</c> の変数に初期値が無い。</summary>
    /// <remarks>glslang の <c>nonInitConstCheck</c> (「variables with qualifier 'const' must be initialized」) に当たる。文の <c>{0}</c> は変数の名前。</remarks>
    public static DiagnosticDescriptor ConstInitializerRequired { get; } = new(
        id: "GL0318",
        title: () => SR.GL0318_Title,
        messageFormat: () => SR.GL0318_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0318_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0318"));

    /// <summary>配列を作る式の実引数の数が合わない。</summary>
    /// <remarks>
    /// glslang の <c>constructorError</c> の「array constructor must have at least one argument」
    /// 「array constructor needs one argument per array element」に当たる。文の <c>{0}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor ArrayConstructorArguments { get; } = new(
        id: "GL0319",
        title: () => SR.GL0319_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0319_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0319"));

    /// <summary>利用者の関数の呼び出しに合う多重定義が 2 つ以上あり、どれを呼ぶか決まらない。</summary>
    /// <remarks>
    /// glslang の「ambiguous function signature match」(4.00 より前) と「ambiguous best function under implicit type conversion」(4.00 から) に当たる。
    /// 文の <c>{0}</c> は関数の名前、<c>{1}</c> と <c>{2}</c> は決まらない 2 つの宣言の仮引数の型。
    /// </remarks>
    public static DiagnosticDescriptor AmbiguousCall { get; } = new(
        id: "GL0320",
        title: () => SR.GL0320_Title,
        messageFormat: () => SR.GL0320_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0320_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0320"));

    /// <summary><c>switch</c> の文の組み立てか、<c>break</c> / <c>continue</c> の置き場所が正しくない。</summary>
    /// <remarks>
    /// glslang の glslang.y の <c>case_label</c> と <c>jump_statement</c> (「cannot be nested inside control flow」「break statement only allowed in switch and loops」など)、
    /// ParseHelper.cpp の <c>wrapupSwitchSubsequence</c> と <c>addSwitch</c> (「duplicated value」「last case/default label not followed by statements」など) に当たる。文の <c>{0}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor SwitchStatement { get; } = new(
        id: "GL0321",
        title: () => SR.GL0321_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0321_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0321"));

    /// <summary><c>main</c> の定義の形が正しくない。</summary>
    /// <remarks>
    /// glslang の <c>handleFunctionDefinition</c> の「function cannot take any parameter(s)」と「entry point cannot return a value」に当たる。文の <c>{0}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor MainSignature { get; } = new(
        id: "GL0322",
        title: () => SR.GL0322_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0322_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0322"));

    /// <summary>同じ形の関数の宣言どうしで、仮引数の修飾子か戻り値の型が違う。</summary>
    /// <remarks>
    /// glslang の <c>handleFunctionDeclarator</c> の「overloaded functions must have the same parameter storage qualifiers」
    /// 「… same parameter precision qualifiers」「… same return type」に当たる。文の <c>{0}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor FunctionRedeclarationMismatch { get; } = new(
        id: "GL0323",
        title: () => SR.GL0323_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0323_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0323"));

    /// <summary>型の引数が正しくない。</summary>
    /// <remarks>
    /// glslang の <c>typeParametersCheck</c> と <c>declareVariable</c> (「unexpected type parameters」「expected four type parameters」
    /// 「coopmat invalid basic type」「expected positive number of components」「type parameter must be a constant integer expression」など) に当たる。
    /// 文の <c>{0}</c> は型、<c>{1}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor InvalidTypeParameters { get; } = new(
        id: "GL0324",
        title: () => SR.GL0324_Title,
        messageFormat: () => SR.GL0324_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0324_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0324"));

    /// <summary>協調行列の使い方が正しくない。</summary>
    /// <remarks>
    /// glslang の協調行列の演算子・添字・成分・値の作成・組み込み関数の検査 (「wrong operand types」「left of '[' is not of type array」
    /// 「cannot apply to a cooperative matrix type」「Cooperative matrix constructor argument must be scalar or cooperative matrix」など) に当たる。文の <c>{0}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor CooperativeMatrixUse { get; } = new(
        id: "GL0325",
        title: () => SR.GL0325_Title,
        messageFormat: static () => "{0}",
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0325_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0325"));

    /// <summary>予約された名前を宣言している。</summary>
    /// <remarks>
    /// glslang の <c>reservedErrorCheck</c> (「identifiers starting with "gl_" are reserved」
    /// 「identifiers containing consecutive underscores ("__") are reserved, and an error if version &lt; 300」) に当たる。
    /// 文の <c>{0}</c> は名前、<c>{1}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor ReservedName { get; } = new(
        id: "GL0401",
        title: () => SR.GL0401_Title,
        messageFormat: () => SR.GL0401_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0401_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0401"));

    /// <summary>配列の大きさを書かなければならない所で、書いていない。</summary>
    /// <remarks>
    /// glslang の <c>arraySizeRequiredCheck</c> と <c>arraySizesCheck</c> (「array size required」
    /// 「only outermost dimension of an array of arrays can be implicitly sized」) に当たる。文の <c>{0}</c> は場所。
    /// </remarks>
    public static DiagnosticDescriptor ArraySizeRequired { get; } = new(
        id: "GL0402",
        title: () => SR.GL0402_Title,
        messageFormat: () => SR.GL0402_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0402_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0402"));

    /// <summary>その宣言には使えない型。</summary>
    /// <remarks>
    /// glslang の <c>samplerCheck</c> (「sampler/image types can only be used in uniform variables or function parameters」) と
    /// <c>voidErrorCheck</c> (「illegal use of type 'void'」) に当たる。文の <c>{0}</c> は名前、<c>{1}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor TypeNotAllowedHere { get; } = new(
        id: "GL0403",
        title: () => SR.GL0403_Title,
        messageFormat: () => SR.GL0403_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0403_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0403"));

    /// <summary>テッセレーションのシェーダーの入力の配列の大きさが、gl_MaxPatchVertices でない。</summary>
    /// <remarks>glslang の「tessellation input array size must be gl_MaxPatchVertices or implicitly sized」に当たる。文の <c>{0}</c> は大きさ。</remarks>
    public static DiagnosticDescriptor PatchInputSize { get; } = new(
        id: "GL0404",
        title: () => SR.GL0404_Title,
        messageFormat: () => SR.GL0404_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0404_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0404"));
    /// <summary>ES で組み込み関数を宣言し直している。</summary>
    public static DiagnosticDescriptor BuiltinRedeclared { get; } = new(
        id: "GL0405",
        title: () => SR.GL0405_Title,
        messageFormat: () => SR.GL0405_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0405_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0405"));

    /// <summary>組み込みの変数とブロックの宣言し直しが正しくない。</summary>
    /// <remarks>
    /// glslang の ParseHelper.cpp の <c>redeclareBuiltinVariable</c>・<c>redeclareBuiltinBlock</c> と <c>declareVariable</c> の誤りに当たる。文の <c>{1}</c> は理由。
    /// </remarks>
    public static DiagnosticDescriptor BuiltinVariableRedeclaration { get; } = new(
        id: "GL0406",
        title: () => SR.GL0406_Title,
        messageFormat: () => SR.GL0406_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0406_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0406"));


    /// <summary>ES で、精度を決めていない型を使っている。</summary>
    /// <remarks>glslang の <c>precisionQualifierCheck</c> (「type requires declaration of default precision qualifier」) に当たる。</remarks>
    public static DiagnosticDescriptor PrecisionRequired { get; } = new(
        id: "GL0201",
        title: () => SR.GL0201_Title,
        messageFormat: () => SR.GL0201_MessageFormat,
        category: CorrectnessCategory,
        defaultSeverity: DiagnosticSeverity.Error,
        description: () => SR.GL0201_Description,
        helpLinkUri: DocumentationLinks.ForLocalized("GL0201"));
}
