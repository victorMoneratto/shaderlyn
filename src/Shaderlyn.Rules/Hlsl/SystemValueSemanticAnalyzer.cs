using System.Collections.Immutable;
using Shaderlyn.CFamily.Syntax;
using Shaderlyn.Core.Analysis;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Hlsl.Parsing;
using Shaderlyn.Semantics;
using Shaderlyn.Semantics.Environments;
using Shaderlyn.Semantics.Symbols;

namespace Shaderlyn.Rules;

/// <summary>
/// システム値のセマンティクス (<c>SV_Depth</c> など) が、エントリポイントのステージと向きで使用できるかを検査する (CF0302)。
/// </summary>
/// <remarks>
/// <para>
/// <b>使用できるかは表で決める。</b> 表は FXC・DXC・slangc に掛けて作った (<see cref="SystemValueSemantics"/>)。
/// 3 つのコンパイラで表が違う (slangc は頂点シェーダーの入力に SV_Position を使用できない、FXC はシェーダーモデル 6 のものを使用できない、など) ので、
/// ファイルをコンパイルするコンパイラの表を使う。表に無い組み合わせについては何も言わない。
/// </para>
/// <para>
/// <b>ステージが分かるエントリポイントだけを見る。</b>
/// ステージは <c>[shader("vertex")]</c> の属性か、環境が読んだエントリポイントのステージ
/// (Unity の <c>#pragma vertex</c>、設定ファイルの target) で決める。
/// </para>
/// <para>
/// 仮引数と戻り値に直接付いたセマンティクスと、そこで受け渡す構造体のフィールド (入れ子と基底の構造体を含む) を見る。
/// ジオメトリ・ハル・ドメイン・メッシュシェーダーは、値の受け渡しの形 (頂点の配列・パッチ・ストリーム・<c>out vertices</c> など) ごとに表を引く。
/// ハルシェーダーのパッチ定数の関数は、<c>[patchconstantfunc("…")]</c> で指定した関数の戻り値を見る。
/// </para>
/// </remarks>
internal sealed class SystemValueSemanticAnalyzer : SemanticRuleAnalyzer
{
    private static readonly ImmutableHashSet<string> GeometryInputSpecifiers = ["point", "line", "triangle", "lineadj", "triangleadj"];

    private static readonly ImmutableHashSet<string> GeometryStreams = ["PointStream", "LineStream", "TriangleStream"];

    /// <inheritdoc/>
    protected override bool AnalyzesSlang => true;

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [HlslRuleDescriptors.SystemValueSemanticNotAllowed];

    /// <inheritdoc/>
    protected override void Analyze(SyntaxTreeAnalysisContext context, ShaderCompilation compilation)
    {
        // 同じ構造体を複数のコードブロックや複数のエントリポイントで使うので、同じ位置に同じ文を重ねて報告しない。
        HashSet<(string, int, string)> reported = [];

        foreach (AnalyzedProgram program in compilation.Programs)
        {
            ImmutableArray<FunctionDeclarationSyntax> functions = [.. EntryPointAnalyzer.EnumerateFunctions(program.Tree.Root.Declarations).Where(f => f.IsDefinition)];

            foreach ((FunctionDeclarationSyntax function, HlslShaderStage stage) in EntryFunctions(program, functions))
            {
                ImmutableArray<SystemValueCompiler> compilers = CompilersOf(compilation, function, program);

                if (compilers.IsEmpty)
                {
                    continue;
                }

                Checker checker = new(context, program, stage, compilers, reported);
                checker.CheckFunction(function, functions);
            }
        }
    }

    /// <summary>ステージの分かるエントリポイントの関数を列挙する。</summary>
    /// <param name="program">コードブロック。</param>
    /// <param name="functions">コードブロックの関数の定義。</param>
    /// <returns>関数とステージ。</returns>
    internal static IEnumerable<(FunctionDeclarationSyntax Function, HlslShaderStage Stage)> EntryFunctions(
        AnalyzedProgram program,
        ImmutableArray<FunctionDeclarationSyntax> functions)
    {
        HashSet<FunctionDeclarationSyntax> seen = new(ReferenceEqualityComparer.Instance);

        foreach (FunctionDeclarationSyntax function in functions)
        {
            if (function.Attributes.FirstOrDefault(a => a.Name == "shader") is { ArgumentTokens: [{ Kind: ShaderSyntaxKind.StringLiteralToken } literal] }
                && StageOfAttribute(literal.Text.Trim('"')) is { } stage
                && seen.Add(function))
            {
                yield return (function, stage);
            }

            // [outputtopology] と out vertices などを持つ関数は、[shader("mesh")] が無くてもメッシュシェーダーである (slangc も検査する)。
            if (function.Attributes.Any(a => string.Equals(a.Name, "outputtopology", StringComparison.OrdinalIgnoreCase))
                && function.ParameterList.Any(p => p.ModifierTokens.Concat(p.Type.ModifierTokens).Any(t => t.Text is "vertices" or "indices" or "primitives")
                                                   || p.Type.Name is "OutputVertices" or "OutputIndices" or "OutputPrimitives")
                && seen.Add(function))
            {
                yield return (function, HlslShaderStage.Mesh);
            }
        }

        foreach (ShaderEntryPoint entryPoint in program.EntryPoints)
        {
            // 同じ名前の定義が複数ある (多重定義) と、どれがエントリポイントか決められない。
            if (entryPoint.Stage is { } stage
                && functions.Where(f => f.Name == entryPoint.Name).ToArray() is [var function]
                && seen.Add(function))
            {
                yield return (function, stage);
            }
        }
    }

    /// <summary><c>[shader("…")]</c> のステージの名前から、ステージを返す。レイトレーシングのステージは <see langword="null"/>。</summary>
    private static HlslShaderStage? StageOfAttribute(string name) => name switch
    {
        "vertex" => HlslShaderStage.Vertex,
        "fragment" or "pixel" => HlslShaderStage.Pixel,
        "compute" => HlslShaderStage.Compute,
        "geometry" => HlslShaderStage.Geometry,
        "hull" => HlslShaderStage.Hull,
        "domain" => HlslShaderStage.Domain,
        "mesh" => HlslShaderStage.Mesh,
        "amplification" or "task" => HlslShaderStage.Amplification,
        _ => null,
    };

    /// <summary>関数をコンパイルするコンパイラ。分からなければ空。</summary>
    internal static ImmutableArray<SystemValueCompiler> CompilersOf(ShaderCompilation compilation, FunctionDeclarationSyntax function, AnalyzedProgram program)
    {
        if (compilation.IsSlang)
        {
            return [SystemValueCompiler.Slang];
        }

        IEnumerable<HlslCompiler> compilers = CompileTargets.Reaching(compilation, function, program).Select(t => t.Dialect.Compiler).ToArray() is { Length: > 0 } reaching
            ? reaching
            : program.Tree.Hlsl().Dialects.Select(d => d.Compiler);

        return [.. compilers.Distinct().Select(c => c == HlslCompiler.Fxc ? SystemValueCompiler.Fxc : SystemValueCompiler.Dxc)];
    }

    /// <summary>1 つのエントリポイントを検査する。</summary>
    private sealed class Checker(
        SyntaxTreeAnalysisContext context,
        AnalyzedProgram program,
        HlslShaderStage stage,
        ImmutableArray<SystemValueCompiler> compilers,
        HashSet<(string, int, string)> reported)
    {
        public void CheckFunction(FunctionDeclarationSyntax function, ImmutableArray<FunctionDeclarationSyntax> functions)
        {
            foreach (ParameterSyntax parameter in function.ParameterList)
            {
                CheckParameter(parameter);
            }

            // 戻り値。ハルシェーダーの戻り値は制御点の出力。
            SystemValueShape returned = stage == HlslShaderStage.Hull ? SystemValueShape.OutControlPoint : SystemValueShape.Out;
            CheckSemantics(function.Semantics, function.NameToken, returned, function.ReturnType.Name);
            CheckStruct(function.ReturnType.Name, returned, 0);

            // ハルシェーダーのパッチ定数の関数の戻り値。
            if (stage == HlslShaderStage.Hull
                && function.Attributes.FirstOrDefault(a => a.Name == "patchconstantfunc") is { ArgumentTokens: [{ Kind: ShaderSyntaxKind.StringLiteralToken } literal] }
                && functions.Where(f => f.Name == literal.Text.Trim('"')).ToArray() is [var patchConstant])
            {
                CheckSemantics(patchConstant.Semantics, patchConstant.NameToken, SystemValueShape.OutPatchConstant, patchConstant.ReturnType.Name);
                CheckStruct(patchConstant.ReturnType.Name, SystemValueShape.OutPatchConstant, 0);
            }
        }

        private void CheckParameter(ParameterSyntax parameter)
        {
            string[] modifiers = [.. parameter.ModifierTokens.Concat(parameter.Type.ModifierTokens).Select(t => t.Text)];

            if (modifiers.Contains("uniform"))
            {
                return;
            }

            bool output = modifiers.Contains("out") || modifiers.Contains("inout");
            bool input = !modifiers.Contains("out");
            string type = parameter.Type.Name;
            string? element = parameter.Type.TemplateArguments.FirstOrDefault(t => t.Kind == ShaderSyntaxKind.IdentifierToken)?.Text;

            switch (stage)
            {
                case HlslShaderStage.Mesh when modifiers.Contains("vertices") || type == "OutputVertices":
                    CheckStruct(type == "OutputVertices" ? element : type, SystemValueShape.OutVertices, 0);
                    return;

                case HlslShaderStage.Mesh when modifiers.Contains("primitives") || type == "OutputPrimitives":
                    CheckStruct(type == "OutputPrimitives" ? element : type, SystemValueShape.OutPrimitives, 0);
                    return;

                case HlslShaderStage.Mesh when modifiers.Contains("indices") || type == "OutputIndices":
                    CheckStruct(type == "OutputIndices" ? element : type, SystemValueShape.OutIndices, 0);
                    return;

                case HlslShaderStage.Mesh or HlslShaderStage.Amplification when modifiers.Contains("payload"):
                    return;

                case HlslShaderStage.Geometry when modifiers.Any(GeometryInputSpecifiers.Contains):
                    CheckStruct(type, SystemValueShape.InArray, 0);
                    CheckSemantics(parameter.Semantics, parameter.NameToken, SystemValueShape.InArray);
                    return;

                case HlslShaderStage.Geometry when GeometryStreams.Contains(type):
                    CheckStruct(element, SystemValueShape.OutStream, 0);
                    return;

                case HlslShaderStage.Hull or HlslShaderStage.Domain when type is "InputPatch" or "OutputPatch":
                    CheckStruct(element, SystemValueShape.InPatch, 0);
                    return;

                case HlslShaderStage.Domain when input && !output && FindStruct(type) is not null:
                    // ドメインシェーダーが構造体で受け取る入力は、パッチ定数。
                    CheckStruct(type, SystemValueShape.InPatchConstant, 0);
                    return;
            }

            if (input)
            {
                CheckSemantics(parameter.Semantics, parameter.NameToken, SystemValueShape.In, parameter.IsArray ? null : type);
                CheckStruct(type, SystemValueShape.In, 0);
            }

            if (output)
            {
                CheckSemantics(parameter.Semantics, parameter.NameToken, SystemValueShape.Out, parameter.IsArray ? null : type);
                CheckStruct(type, SystemValueShape.Out, 0);
            }
        }

        /// <summary>構造体のフィールドを検査する。入れ子の構造体と基底の構造体もたどる。</summary>
        private void CheckStruct(string? name, SystemValueShape shape, int depth)
        {
            if (name is null || depth > 8 || FindStruct(name) is not { } declaration)
            {
                return;
            }

            CheckStruct(declaration.BaseTypeName, shape, depth + 1);

            foreach (VariableDeclarationSyntax field in declaration.Fields)
            {
                foreach (VariableDeclaratorSyntax declarator in field.Declarators.Select(d => d.Node).OfType<VariableDeclaratorSyntax>())
                {
                    CheckSemantics(declarator.Semantics, declarator.NameToken, shape, declarator.IsArray ? null : field.Type.Name);
                }

                CheckStruct(field.Type.Name, shape, depth + 1);
            }
        }

        private StructDeclarationSyntax? FindStruct(string name)
            => program.Structs.FirstOrDefault(s => s.Keyword.Text is "struct" or "class" && s.Name == name);

        private void CheckSemantics(ImmutableArray<SemanticSyntax> semantics, ShaderSyntaxToken name, SystemValueShape shape, string? type = null)
        {
            foreach (SemanticSyntax semantic in semantics)
            {
                if (!semantic.Name.StartsWith("SV_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                CheckDepth(semantic.Name, name, shape);

                SystemValueCompiler[] rejecting = shape == SystemValueShape.OutIndices
                    ? [.. compilers.Where(c => IsPerPrimitive(c, semantic.Name))]
                    : [.. compilers.Where(c => SystemValueSemantics.IsAllowed(c, stage, shape, semantic.Name) == false)];

                if (rejecting.Length == 0)
                {
                    CheckType(semantic.Name, name, shape, type);
                    continue;
                }

                string message = Describe(semantic.Name, shape, rejecting);
                Location location = name.GetLocation();

                if (reported.Add((location.FilePath, location.Span.Start, message)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        HlslRuleDescriptors.SystemValueSemanticNotAllowed,
                        location,
                        message,
                        string.Join(SR.Hlsl_CompilerListSeparator, rejecting.Select(NameOf))));
                }
            }
        }

        /// <summary>
        /// セマンティクスを、受け取れない型の値に付けていないかを検査する (<c>uint2 id : SV_VertexID</c>・<c>float v : SV_ViewID</c>)。
        /// </summary>
        /// <remarks>
        /// 型の表 (<see cref="SystemValueSemantics.IsTypeAllowed"/>) で、コンパイラが型の誤りにした型だけを報告する
        /// (slangc 2026.19 の E30701、DXC 1.8 の「SV_VertexID must be uint.」、FXC の X4555 など)。
        /// 表に無い型 (half・min16uint・構造体など) と、調べていないステージと形は見ない。配列の値も見ない。
        /// </remarks>
        private void CheckType(string semantic, ShaderSyntaxToken name, SystemValueShape shape, string? type)
        {
            if (type is null)
            {
                return;
            }

            SystemValueCompiler[] rejecting = [.. compilers.Where(c => SystemValueSemantics.IsTypeAllowed(c, stage, shape, semantic, type) == false)];

            if (rejecting.Length == 0)
            {
                return;
            }

            string allowed = string.Join(" / ", SystemValueSemantics.AllowedTypes(rejecting[0], stage, shape, semantic).Order(StringComparer.Ordinal));
            string message = allowed.Length > 0
                ? SR.FormatHlsl_SysVal_InvalidTypeWithAllowed(semantic, type, allowed)
                : SR.FormatHlsl_SysVal_InvalidType(semantic, type);
            Location location = name.GetLocation();

            if (reported.Add((location.FilePath, location.Span.Start, message)))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    HlslRuleDescriptors.SystemValueSemanticNotAllowed,
                    location,
                    message,
                    string.Join(SR.Hlsl_CompilerListSeparator, rejecting.Select(NameOf))));
            }
        }

        /// <summary>このエントリポイントで最初に見つけた深度の出力 (<see cref="CheckDepth"/>)。</summary>
        private string? _depth;

        /// <summary>
        /// ピクセルシェーダーの深度の出力 (<c>SV_Depth</c>・<c>SV_DepthGreaterEqual</c>・<c>SV_DepthLessEqual</c>) が 2 つ以上ないかを検査する。
        /// </summary>
        /// <remarks>
        /// DXC 1.8 は検証の誤り「Pixel Shader only allows one type of depth semantic to be declared」、slangc 2026.19 は E30705 にする。
        /// 仮引数・戻り値・構造体のフィールドをまたいで数え、添字 (<c>SV_Depth0</c>) は除く。FXC (ps_5_0) は誤りにしないので見ない。
        /// </remarks>
        private void CheckDepth(string semantic, ShaderSyntaxToken name, SystemValueShape shape)
        {
            string bare = semantic.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

            if (stage != HlslShaderStage.Pixel || shape != SystemValueShape.Out
                || !(bare.Equals("SV_Depth", StringComparison.OrdinalIgnoreCase)
                     || bare.Equals("SV_DepthGreaterEqual", StringComparison.OrdinalIgnoreCase)
                     || bare.Equals("SV_DepthLessEqual", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            if (_depth is null)
            {
                _depth = semantic;
                return;
            }

            SystemValueCompiler[] rejecting = [.. compilers.Where(c => c != SystemValueCompiler.Fxc)];

            if (rejecting.Length == 0)
            {
                return;
            }

            string message = SR.FormatHlsl_SysVal_DuplicateDepth(semantic, _depth);
            Location location = name.GetLocation();

            if (reported.Add((location.FilePath, location.Span.Start, message)))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    HlslRuleDescriptors.SystemValueSemanticNotAllowed,
                    location,
                    message,
                    string.Join(SR.Hlsl_CompilerListSeparator, rejecting.Select(NameOf))));
            }
        }

        private string Describe(string semantic, SystemValueShape shape, SystemValueCompiler[] rejecting)
        {
            if (rejecting.All(c => !SystemValueSemantics.IsKnown(c, semantic)))
            {
                return SR.FormatHlsl_SysVal_RequiresSm6(semantic);
            }

            string text = SR.FormatHlsl_SysVal_NotAllowedInStage(semantic, StageName(stage), ShapeName(shape));

            // プリミティブごとの値を頂点やインデックスの出力に書いている (slangc の E30703)。
            if (shape is SystemValueShape.OutVertices or SystemValueShape.OutIndices && rejecting.All(c => IsPerPrimitive(c, semantic)))
            {
                text = SR.FormatHlsl_SysVal_PerPrimitiveHint(text);
            }

            return text;
        }

        /// <summary>メッシュシェーダーの out primitives にだけ使用でき、out vertices には使用できない値か。</summary>
        private static bool IsPerPrimitive(SystemValueCompiler compiler, string semantic)
            => SystemValueSemantics.IsAllowed(compiler, HlslShaderStage.Mesh, SystemValueShape.OutPrimitives, semantic) == true
               && SystemValueSemantics.IsAllowed(compiler, HlslShaderStage.Mesh, SystemValueShape.OutVertices, semantic) == false;

        private static string StageName(HlslShaderStage stage) => stage switch
        {
            HlslShaderStage.Vertex => SR.Hlsl_Stage_Vertex,
            HlslShaderStage.Pixel => SR.Hlsl_Stage_Pixel,
            HlslShaderStage.Compute => SR.Hlsl_Stage_Compute,
            HlslShaderStage.Geometry => SR.Hlsl_Stage_Geometry,
            HlslShaderStage.Hull => SR.Hlsl_Stage_Hull,
            HlslShaderStage.Domain => SR.Hlsl_Stage_Domain,
            HlslShaderStage.Mesh => SR.Hlsl_Stage_Mesh,
            HlslShaderStage.Amplification => SR.Hlsl_Stage_Amplification,
            _ => stage.ToString(),
        };

        private static string ShapeName(SystemValueShape shape) => shape switch
        {
            SystemValueShape.In => SR.Hlsl_SysVal_Shape_In,
            SystemValueShape.Out => SR.Hlsl_SysVal_Shape_Out,
            SystemValueShape.InArray => SR.Hlsl_SysVal_Shape_InArray,
            SystemValueShape.OutStream => SR.Hlsl_SysVal_Shape_OutStream,
            SystemValueShape.InPatch => SR.Hlsl_SysVal_Shape_InPatch,
            SystemValueShape.OutControlPoint => SR.Hlsl_SysVal_Shape_OutControlPoint,
            SystemValueShape.OutPatchConstant => SR.Hlsl_SysVal_Shape_OutPatchConstant,
            SystemValueShape.InPatchConstant => SR.Hlsl_SysVal_Shape_InPatchConstant,
            SystemValueShape.OutVertices => SR.Hlsl_SysVal_Shape_OutVertices,
            SystemValueShape.OutPrimitives => SR.Hlsl_SysVal_Shape_OutPrimitives,
            SystemValueShape.OutIndices => SR.Hlsl_SysVal_Shape_OutIndices,
            _ => shape.ToString(),
        };

        private static string NameOf(SystemValueCompiler compiler) => compiler switch
        {
            SystemValueCompiler.Fxc => "FXC",
            SystemValueCompiler.Dxc => "DXC",
            _ => "slangc",
        };
    }
}
