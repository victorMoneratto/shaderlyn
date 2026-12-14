using System.Collections.Immutable;
using Shaderlyn.CFamily.Syntax;
using Shaderlyn.Core.Analysis;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Semantics;
using Shaderlyn.Semantics.Programs;

namespace Shaderlyn.Rules.Wgsl;

/// <summary>
/// WGSL の型の書き方 (WG0324) と、宣言ごとに使える型 (WG0403) を検査する。
/// </summary>
/// <remarks>
/// <para>
/// WG0324: ベクトルの要素がスカラーでない (<c>vec2&lt;vec2f&gt;</c>)、行列の要素が浮動小数点数でない (<c>mat3x3&lt;i32&gt;</c>)、
/// 標本を取るテクスチャの要素の型が f32・i32・u32 でない、アトミックの型が整数でない、ストレージのテクスチャの形式・アクセスが無い名前、
/// <c>var</c> のアドレス空間・アクセスが無い名前、型引数を書かず実引数も無い値の作成 (<c>mat2x2()</c>)。
/// </para>
/// <para>
/// WG0403: 構造体のメンバー・配列の要素の資源の型、最後でないメンバーの大きさを決めない配列と、それを含む構造体のメンバー、
/// 局所の <c>var</c> のアトミック・ポインター・資源・大きさを決めない配列、大きさを決めない配列を含む仮引数、function・private 以外のポインターの仮引数、
/// アトミック・ポインター・資源を含む戻り値、アドレス空間を書かない数の変数、private・function・workgroup の binding_array、構造体でない binding_array の要素 (storage と uniform)、
/// var&lt;immediate&gt; の 16 ビットの型、var&lt;workgroup&gt; の初期値、作れない値 (大きさを決めない配列、override で大きさを決める配列、アトミック、それを含む構造体)。
/// </para>
/// naga 30 はどれもコンパイルの誤りにする。
/// </remarks>
internal sealed class WgslTypeAnalyzer : SemanticRuleAnalyzer
{
    private static readonly string[] AddressSpaces = ["function", "private", "workgroup", "uniform", "storage", "immediate", "handle", "task_payload", "ray_payload", "incoming_ray_payload"];

    private static readonly string[] AccessModes = ["read", "write", "read_write", "atomic"];

    /// <inheritdoc/>
    protected override bool AnalyzesWgsl => true;

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [WgslRuleDescriptors.InvalidTypeArgument, WgslRuleDescriptors.InvalidTypeForDeclaration];

    /// <inheritdoc/>
    protected override void Analyze(SyntaxTreeAnalysisContext context, ShaderCompilation compilation)
    {
        if (!compilation.IsWgsl)
        {
            return;
        }

        HashSet<(string? File, int Start, string Id)> reported = [];

        void Report(DiagnosticDescriptor descriptor, ShaderSyntaxToken? token, string message)
        {
            if (token is { IsMissing: false }
                && compilation.IsReportable(token)
                && token.GetLocation() is { } location
                && reported.Add((location.FilePath, location.Span.Start, descriptor.Id)))
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, location, message));
            }
        }

        foreach (AnalyzedProgram program in compilation.Programs)
        {
            CompilationUnitSyntax root = program.Tree.Root;
            WgslTypes types = new(root);
            HashSet<string> overrides = [.. root.Declarations.OfType<VariableDeclarationSyntax>()
                .Where(d => WgslConstants.Keyword(d) == "override").SelectMany(d => d.Variables).Select(v => v.Name)];

            foreach (DeclarationSyntax declaration in root.Declarations)
            {
                switch (declaration)
                {
                    case TypedefDeclarationSyntax { Keyword.Text: "alias", Tokens: [_, { Kind: ShaderSyntaxKind.EqualsToken }, .. var aliased] }:
                        CheckType(types, types.Parse([.. aliased]), Report);
                        break;

                    case StructDeclarationSyntax structure:
                        CheckStruct(types, structure, Report);
                        break;

                    case VariableDeclarationSyntax global:
                        CheckGlobal(types, global, Report);
                        break;

                    case FunctionDeclarationSyntax function:
                        CheckFunction(types, function, Report);
                        break;
                }
            }

            foreach (ShaderSyntaxNode node in root.DescendantNodesAndSelf())
            {
                switch (node)
                {
                    case TypeSyntax { Parent: not null } type when type.Parent is not StructDeclarationSyntax:
                        CheckType(types, types.Of(type), Report);
                        break;

                    case VariableDeclarationSyntax local when local.Parent is LocalDeclarationStatementSyntax or ForStatementSyntax:
                        CheckLocal(types, overrides, local, Report);
                        break;

                    case InvocationExpressionSyntax invocation:
                        CheckConstruction(types, overrides, invocation, Report);
                        break;
                }
            }
        }
    }

    /// <summary>型引数の決まり (WG0324) と配列の要素 (WG0403)。</summary>
    private static void CheckType(WgslTypes types, WgslTypeRef type, Action<DiagnosticDescriptor, ShaderSyntaxToken?, string> report)
    {
        ImmutableArray<WgslTypeRef> arguments = type.Arguments;

        switch (type.Name)
        {
            case "vec2" or "vec3" or "vec4" when arguments is [{ } element] && !WgslTypes.Scalars.Contains(element.Name):
                report(WgslRuleDescriptors.InvalidTypeArgument, element.First, SR.FormatWgsl_Type_VectorElementMustBeScalar(element));
                break;

            case ['m', 'a', 't', _, 'x', _] when arguments is [{ } element] && element.Name is not ("f32" or "f16" or "f64"):
                report(WgslRuleDescriptors.InvalidTypeArgument, element.First, SR.FormatWgsl_Type_MatrixElementMustBeFloat(element));
                break;

            case "atomic" when arguments is [{ } element] && element.Name is not ("i32" or "u32" or "i64" or "u64" or "f32"):
                report(WgslRuleDescriptors.InvalidTypeArgument, element.First, SR.FormatWgsl_Type_AtomicElementMustBeInt(element));
                break;

            case var name when WgslTypes.SampledTextures.Contains(name) && arguments is [{ } element] && element.Name is not ("f32" or "i32" or "u32"):
                report(WgslRuleDescriptors.InvalidTypeArgument, element.First, SR.FormatWgsl_Type_SampledTextureElementInvalid(name, element));
                break;

            case var name when name.StartsWith("texture_storage_", StringComparison.Ordinal) && arguments.Length >= 1:
                if (arguments[0] is { Tokens: [{ Kind: ShaderSyntaxKind.IdentifierToken } format] } && !WgslTypes.StorageFormats.Contains(format.Text))
                {
                    report(WgslRuleDescriptors.InvalidTypeArgument, format, SR.FormatWgsl_Type_UnknownStorageTextureFormat(format.Text));
                }

                if (arguments.Length >= 2 && arguments[1] is { Tokens: [{ Kind: ShaderSyntaxKind.IdentifierToken } access] } && !AccessModes.Contains(access.Text))
                {
                    report(WgslRuleDescriptors.InvalidTypeArgument, access, SR.FormatWgsl_Type_UnknownStorageTextureAccess(access.Text));
                }

                break;

            case "array" when arguments.Length >= 1:
            {
                WgslTypeRef element = arguments[0];

                if (!WgslTypes.IsDataType(element))
                {
                    report(WgslRuleDescriptors.InvalidTypeForDeclaration, element.First, SR.FormatWgsl_Type_ArrayElementNotAllowed(element));
                }
                else if (types.ContainsRuntimeArray(element))
                {
                    report(WgslRuleDescriptors.InvalidTypeForDeclaration, element.First, SR.FormatWgsl_Type_ArrayElementRuntimeArray(element));
                }

                break;
            }

            case "binding_array" when arguments.Length >= 1 && arguments[0].Name == "texture_external":
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, arguments[0].First, SR.Wgsl_Type_BindingArrayExternalTexture);
                break;
        }

        foreach (WgslTypeRef argument in arguments.Where(a => a.Name.Length > 0))
        {
            CheckType(types, argument, report);
        }
    }

    /// <summary>構造体のメンバーの型。</summary>
    private static void CheckStruct(WgslTypes types, StructDeclarationSyntax structure, Action<DiagnosticDescriptor, ShaderSyntaxToken?, string> report)
    {
        VariableDeclarationSyntax[] members = [.. structure.Members.OfType<VariableDeclarationSyntax>()];

        for (int i = 0; i < members.Length; i++)
        {
            WgslTypeRef type = types.Of(members[i].Type);
            ShaderSyntaxToken at = members[i].Type.NameToken;
            string name = members[i].Variables.FirstOrDefault()?.Name ?? string.Empty;

            CheckType(types, type, report);

            if (!WgslTypes.IsDataType(type))
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_StructMemberNotDataType(name, type));
            }
            else if (type.IsRuntimeArray && i != members.Length - 1)
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_RuntimeArrayMustBeLastMember(name));
            }
            else if (!type.IsRuntimeArray && types.ContainsRuntimeArray(type))
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_StructMemberContainsRuntimeArray(type, name));
            }
        }
    }

    /// <summary>関数の外の変数。</summary>
    private static void CheckGlobal(WgslTypes types, VariableDeclarationSyntax declaration, Action<DiagnosticDescriptor, ShaderSyntaxToken?, string> report)
    {
        if (WgslConstants.Keyword(declaration) != "var")
        {
            return;
        }

        ImmutableArray<ShaderSyntaxToken> modifiers = declaration.ModifierTokens;
        int keyword = modifiers.IndexOf(modifiers.Last(t => t.Text == "var"));
        ShaderSyntaxToken[] template = [.. modifiers.Skip(keyword + 1).Where(t => t.Kind == ShaderSyntaxKind.IdentifierToken)];
        string? space = template.FirstOrDefault()?.Text;
        WgslTypeRef type = types.Of(declaration.Type);
        ShaderSyntaxToken at = declaration.Type.NameToken;

        if (template.Length > 0 && !AddressSpaces.Contains(template[0].Text))
        {
            report(WgslRuleDescriptors.InvalidTypeArgument, template[0], SR.FormatWgsl_Type_UnknownAddressSpace(template[0].Text));
            return;
        }

        if (template.Length > 1 && !AccessModes.Contains(template[1].Text))
        {
            report(WgslRuleDescriptors.InvalidTypeArgument, template[1], SR.FormatWgsl_Type_UnknownVarAccess(template[1].Text));
        }

        if (space is null && declaration.Type.NameToken.Text is not ("var" or "let" or "const" or "override") && !WgslTypes.HandleTypes.Contains(type.Name))
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, at,
                SR.FormatWgsl_Type_GlobalVarRequiresAddressSpace(type));
        }

        if (space is "private" or "function" or "workgroup" && type.Name == "binding_array")
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_BindingArrayAddressSpace(space));
        }

        if (space is "storage" or "uniform" && type is { Name: "binding_array", Arguments: [{ } element, ..] } && types.MembersOf(element.Name) is null)
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, element.First, SR.FormatWgsl_Type_BindingArrayElementMustBeStruct(space, element));
        }

        if (space == "immediate" && types.ContainsScalar(type, s => s is "f16" or "i16" or "u16"))
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_Immediate16BitNotAllowed(type));
        }

        if (space is "workgroup" or "storage" or "uniform" or "immediate" && declaration.Variables.FirstOrDefault() is { Initializer: { } } declarator
            && declarator.EqualsToken is { } equals)
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, equals, SR.FormatWgsl_Type_VarInitializerNotAllowed(space));
        }

        // 大きさを決めない配列は storage にだけ置ける。
        if (space is not null and not "storage" && types.ContainsRuntimeArray(type))
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_RuntimeArrayAddressSpace(space, type));
        }
    }

    /// <summary>関数の仮引数と戻り値。</summary>
    private static void CheckFunction(WgslTypes types, FunctionDeclarationSyntax function, Action<DiagnosticDescriptor, ShaderSyntaxToken?, string> report)
    {
        foreach (ParameterSyntax parameter in function.ParameterList)
        {
            WgslTypeRef type = types.Of(parameter.Type);
            ShaderSyntaxToken at = parameter.Type.NameToken;

            if (type is { Name: "ptr", Arguments: [{ Tokens: [{ } space] }, ..] } && space.Text is not ("function" or "private"))
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_ParamPointerAddressSpace(space.Text));
            }
            else if (types.ContainsRuntimeArray(type))
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_ParamRuntimeArray(parameter.Name, type));
            }
            else if (type is { Name: "ptr", Arguments: [_, { } pointee, ..] } && types.ContainsRuntimeArray(pointee))
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_RuntimeArrayOnlyInStorage(type));
            }
        }

        // -> の後ろの型 (書かなければ void)。
        if (function.ReturnType.NameToken.IsMissing || function.ReturnType.Name == "void")
        {
            return;
        }

        WgslTypeRef result = types.Of(function.ReturnType);

        if (result.Name == "ptr" || !WgslTypes.IsDataType(result) || types.ContainsAtomic(result) || types.ContainsRuntimeArray(result))
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, function.ReturnType.NameToken, SR.FormatWgsl_Type_ReturnTypeNotAllowed(result));
        }
    }

    /// <summary>局所の var と let。</summary>
    private static void CheckLocal(WgslTypes types, HashSet<string> overrides, VariableDeclarationSyntax declaration, Action<DiagnosticDescriptor, ShaderSyntaxToken?, string> report)
    {
        string? keyword = WgslConstants.Keyword(declaration);

        if (declaration.Type.NameToken.Text is "var" or "let" or "const" or "override")
        {
            return;
        }

        WgslTypeRef type = types.Of(declaration.Type);
        ShaderSyntaxToken at = declaration.Type.NameToken;

        if (keyword == "var"
            && (type.Name is "ptr" or "binding_array" || WgslTypes.HandleTypes.Contains(type.Name) || types.ContainsAtomic(type) || types.ContainsRuntimeArray(type)))
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_LocalVarTypeNotAllowed(type));
        }

        if (keyword is "let" or "const" && OverrideSized(overrides, type))
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, at, SR.FormatWgsl_Type_CannotConstructOverrideArray(type));
        }
    }

    /// <summary>値の作成 (array&lt;u32&gt;(…)・atomic&lt;i32&gt;(0)・S()・mat2x2())。vec2() は要素が抽象的な整数の 0 になるので通す。</summary>
    private static void CheckConstruction(WgslTypes types, HashSet<string> overrides, InvocationExpressionSyntax invocation, Action<DiagnosticDescriptor, ShaderSyntaxToken?, string> report)
    {
        if (invocation.Target is not IdentifierExpressionSyntax { Identifier: { } name })
        {
            return;
        }

        int count = invocation.ArgumentExpressions.Count();

        if (!invocation.TypeArgumentTokens.IsDefaultOrEmpty && invocation.OpenAngle is { } open && invocation.CloseAngle is { } close)
        {
            WgslTypeRef type = types.Parse([name, open, .. invocation.TypeArgumentTokens, close]);
            CheckType(types, type, report);

            if (type.Name == "atomic" || types.ContainsAtomic(type))
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, name, SR.FormatWgsl_Type_CannotConstructAtomic(type));
            }
            else if (type.IsRuntimeArray)
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, name, SR.FormatWgsl_Type_CannotConstructRuntimeArray(type));
            }
            else if (OverrideSized(overrides, type))
            {
                report(WgslRuleDescriptors.InvalidTypeForDeclaration, name, SR.FormatWgsl_Type_CannotConstructOverrideArray(type));
            }

            return;
        }

        if (types.MembersOf(name.Text) is { } && (types.ContainsRuntimeArray(new WgslTypeRef(name.Text, [], [name])) || types.ContainsAtomic(new WgslTypeRef(name.Text, [], [name]))))
        {
            report(WgslRuleDescriptors.InvalidTypeForDeclaration, name, SR.FormatWgsl_Type_CannotConstructStructWithRuntimeArrayOrAtomic(name.Text));
        }
        else if (count == 0 && Semantics.Symbols.WgslTypeSystem.IsTypeGenerator(name.Text) && name.Text.StartsWith("mat", StringComparison.Ordinal))
        {
            report(WgslRuleDescriptors.InvalidTypeArgument, name, SR.FormatWgsl_Type_MatrixConstructorNeedsTypeArg(name.Text));
        }
    }

    /// <summary>大きさを override で決める配列か。</summary>
    private static bool OverrideSized(HashSet<string> overrides, WgslTypeRef type)
        => type is { Name: "array", Arguments: [_, { Tokens: [{ Kind: ShaderSyntaxKind.IdentifierToken } size] }] } && overrides.Contains(size.Text);
}
