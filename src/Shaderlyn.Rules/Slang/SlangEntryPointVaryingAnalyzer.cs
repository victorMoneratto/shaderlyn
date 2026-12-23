using System.Collections.Immutable;
using Shaderlyn.CFamily.Syntax;
using Shaderlyn.Core.Analysis;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Semantics;
using Shaderlyn.Semantics.Environments;

namespace Shaderlyn.Rules.Slang;

/// <summary>Slang のエントリポイントの入力と出力 (仮引数と戻り値) に、受け渡せない型を使用していないかを検査する (SG0407)。</summary>
/// <remarks>
/// slangc 2026.19 の E38050 のうち、宣言から判断できるものを対象とする。
/// 違反した型が構造体メンバーでも、受け渡す仮引数や関数に報告する。
/// <c>uniform</c> 引数は除き、ステージは <see cref="SystemValueSemanticAnalyzer.EntryFunctions"/> で特定する。
/// </remarks>
internal sealed class SlangEntryPointVaryingAnalyzer : SemanticRuleAnalyzer
{
    private static readonly ImmutableHashSet<string> NeverVarying = ["DifferentialPair", "DifferentialPtrPair", "Atomic"];

    private static readonly ImmutableHashSet<string> Cooperative = ["CoopVec", "CoopMat"];

    private static readonly ImmutableHashSet<string> MeshOutputs = ["OutputVertices", "OutputIndices", "OutputPrimitives"];

    private static readonly ImmutableHashSet<string> Streams = ["PointStream", "LineStream", "TriangleStream"];

    /// <inheritdoc/>
    protected override bool AnalyzesSlang => true;

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [SlangRuleDescriptors.InvalidDeclarationType];

    /// <inheritdoc/>
    protected override void Analyze(SyntaxTreeAnalysisContext context, ShaderCompilation compilation)
    {
        if (!compilation.IsSlang)
        {
            return;
        }

        foreach (AnalyzedProgram program in compilation.Programs)
        {
            ImmutableArray<FunctionDeclarationSyntax> functions = [.. EntryPointAnalyzer.EnumerateFunctions(program.Tree.Root.Declarations).Where(f => f.IsDefinition)];

            foreach ((FunctionDeclarationSyntax function, HlslShaderStage stage) in SystemValueSemanticAnalyzer.EntryFunctions(program, functions))
            {
                foreach (ParameterSyntax parameter in function.ParameterList)
                {
                    if (parameter.ModifierTokens.Concat(parameter.Type.ModifierTokens).Any(t => t.Text == "uniform"))
                    {
                        continue;
                    }

                    if (Problem(program, parameter.Type, stage, 0) is { } problem)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(SlangRuleDescriptors.InvalidDeclarationType, parameter.NameToken.GetLocation(),
                            SR.FormatSlang_EntryVarying_Param(parameter.Name, problem)));
                    }
                }

                if (Problem(program, function.ReturnType, stage, 0) is { } returned)
                {
                    context.ReportDiagnostic(Diagnostic.Create(SlangRuleDescriptors.InvalidDeclarationType, function.NameToken.GetLocation(),
                        SR.FormatSlang_EntryVarying_Return(function.Name, returned)));
                }
            }
        }
    }

    /// <summary>入力と出力に受け渡せない型なら、その説明を返す。</summary>
    /// <param name="program">コードブロック。</param>
    /// <param name="type">型。</param>
    /// <param name="stage">ステージ。</param>
    /// <param name="depth">構造体の入れ子の深さ。</param>
    /// <returns>「型 X は…」で始まる説明。受け渡せれば <see langword="null"/>。</returns>
    private static string? Problem(AnalyzedProgram program, TypeSyntax type, HlslShaderStage stage, int depth)
    {
        string name = type.NameToken.Text;

        if (NeverVarying.Contains(name))
        {
            return SR.FormatSlang_EntryVarying_NeverVarying(name);
        }

        if (Cooperative.Contains(name) && stage is HlslShaderStage.Vertex or HlslShaderStage.Pixel)
        {
            return SR.FormatSlang_EntryVarying_NoVertexOrPixel(name);
        }

        if (MeshOutputs.Contains(name) && stage != HlslShaderStage.Mesh)
        {
            return SR.FormatSlang_EntryVarying_MeshOnly(name);
        }

        if (Streams.Contains(name) && stage != HlslShaderStage.Geometry)
        {
            return SR.FormatSlang_EntryVarying_GeometryOnly(name);
        }

        if (name == "OutputIndices"
            && type.TemplateArguments.FirstOrDefault() is { Kind: ShaderSyntaxKind.IdentifierToken } element
            && type.TemplateArguments.Length > 1 && type.TemplateArguments[1].Text == ","
            && element.Text is not ("uint" or "uint2" or "uint3"))
        {
            return SR.FormatSlang_EntryVarying_OutputIndicesElement(element.Text);
        }

        if (name == "matrix"
            && type.TemplateArguments is [_, { Text: "," }, { Kind: ShaderSyntaxKind.NumericLiteralToken } rows, { Text: "," }, { Kind: ShaderSyntaxKind.NumericLiteralToken } columns]
            && (OutOfRange(rows.Text) || OutOfRange(columns.Text)))
        {
            return SR.FormatSlang_EntryVarying_MatrixDims(rows.Text, columns.Text);
        }

        if (depth > 8 || program.Structs.FirstOrDefault(s => s.Keyword.Text == "struct" && s.Name == name) is not { } declaration)
        {
            return null;
        }

        foreach (VariableDeclarationSyntax field in declaration.Fields)
        {
            if (field.HasModifier("static") || Problem(program, field.Type, stage, depth + 1) is not { } inner)
            {
                continue;
            }

            string fieldName = field.Variables.FirstOrDefault()?.Name ?? "?";
            return SR.FormatSlang_EntryVarying_StructField(name, fieldName, inner);
        }

        return null;
    }

    private static bool OutOfRange(string text) => !int.TryParse(text, out int value) || value is < 1 or > 4;
}
