using System.Collections.Immutable;
using System.Globalization;
using Shaderlyn.CFamily.Syntax;
using Shaderlyn.Core.Analysis;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Semantics;
using Shaderlyn.Semantics.Programs;

namespace Shaderlyn.Rules.Glsl;

/// <summary>GLSL の配列コンストラクターの引数と利用条件を検査する (GL0319 / GL0001)。</summary>
/// <remarks>
/// glslang 16.6.0 の <c>handleConstructorCall</c> と <c>constructorError</c> に基づく。
/// バージョン・拡張の要件はプロファイルで異なる。
/// 実引数の数とサイズを照合するのは一次元の整数リテラル指定に限る。
/// </remarks>
internal sealed class GlslArrayConstructorAnalyzer : SemanticRuleAnalyzer
{
    /// <inheritdoc/>
    protected override bool AnalyzesGlsl => true;

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [GlslRuleDescriptors.ArrayConstructorArguments, GlslRuleDescriptors.NotAvailable];

    /// <inheritdoc/>
    protected override void Analyze(SyntaxTreeAnalysisContext context, ShaderCompilation compilation)
    {
        if (!compilation.IsGlsl)
        {
            return;
        }

        HashSet<(string? File, int Start, string Message)> reported = [];
        Dictionary<AnalyzedProgram, GlslRequirements?> requirements = [];

        foreach ((ShaderSyntaxNode node, AnalyzedProgram program) in compilation.EnumerateRuleNodes())
        {
            if (node is not InvocationExpressionSyntax { Target: ArrayTypeExpressionSyntax arrayType } constructor)
            {
                continue;
            }

            if (!requirements.TryGetValue(program, out GlslRequirements? requirement))
            {
                requirement = requirements[program] = GlslRequirements.Create(context, compilation, program, reported);
            }

            if (requirement is null)
            {
                continue;
            }

            requirement.ArrayObjectCheck(arrayType.ElementType.Identifier, "arrayed constructor");

            int count = constructor.ArgumentExpressions.Count();

            if (count == 0)
            {
                requirement.Report(GlslRuleDescriptors.ArrayConstructorArguments, constructor.CloseParen, SR.GlslA_ArrayCtor_AtLeastOneArg);
            }
            else if (arrayType.ArrayRanks is [{ Kind: ShaderSyntaxKind.OpenBracketToken }, { Kind: ShaderSyntaxKind.NumericLiteralToken } size, { Kind: ShaderSyntaxKind.CloseBracketToken }]
                     && int.TryParse(size.Text.TrimEnd('u', 'U'), NumberStyles.None, CultureInfo.InvariantCulture, out int length)
                     && length != count)
            {
                requirement.Report(
                    GlslRuleDescriptors.ArrayConstructorArguments,
                    constructor.CloseParen,
                    SR.FormatGlslA_ArrayCtor_ArgCountMismatch(arrayType.ElementType.Name, length, count));
            }
        }
    }
}
