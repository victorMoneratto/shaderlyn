using System.Collections.Immutable;
using Shaderlyn.Core.IO;
using Shaderlyn.Configuration.Yaml;
using Shaderlyn.Core.Analysis;
using Shaderlyn.Core.Diagnostics;

namespace Shaderlyn.Configuration;

/// <summary><c>.shaderlyn.yaml</c> を読み込む。</summary>
/// <remarks>
/// <para>
/// 知らないキーは誤りとして報告する。
/// 綴りを間違えたキーを、何も伝えずに無視すると、
/// 設定したつもりのルールが効かないまま運用されることになる。
/// これは静的解析の導入で最も避けたい失敗である。
/// </para>
/// <para>
/// 一方で、問題があっても読み込み自体は失敗させない。
/// 読めた範囲を返し、問題は <see cref="ShaderlynConfiguration.Problems"/> で報告する。
/// </para>
/// </remarks>
internal static class ConfigurationLoader
{
    /// <summary>最上位で認識するキー。</summary>
    /// <remarks> <c>profile</c> は v0.1 の書き方である。今は <c>unity:</c> の節に書く。節の外も、警告を出して読む。</remarks>
    private static readonly string[] KnownRootKeys =
    [
        "version", "environment", "unity", "unreal", "hlsl", "glsl", "godot", "slang", "profile", "include-paths", "defines", "symbols", "units", "rules", "report",
    ];

    /// <summary><c>report:</c> の節で認識するキー。</summary>
    private static readonly string[] KnownReportKeys = ["min-severity", "include-trace"];

    /// <summary><c>report: min-severity</c> に形式ごとに書くときの、形式の名前。</summary>
    private static readonly string[] KnownReportFormats = ["text", "json", "sarif", "github"];

    /// <summary><c>unity:</c> の節で認識するキー。</summary>
    private static readonly string[] KnownUnityKeys = ["profile", "project", "editor", "generated", "version", "graphics-apis", "platforms", "shader-compiler-backend"];

    /// <summary><c>unity: platforms</c> で受け付ける名前。</summary>
    private static readonly string[] KnownPlatforms = ["windows", "macos", "android", "ios"];

    /// <summary><c>unity: graphics-apis</c> で受け付ける名前。</summary>
    private static readonly string[] KnownGraphicsApis = ["dx11", "dx12", "vulkan", "metal", "gles3", "glcore"];

    /// <summary><c>unreal:</c> の節で認識するキー。</summary>
    private static readonly string[] KnownUnrealKeys = ["engine", "project", "generated", "virtual-paths", "permutations"];

    /// <summary><c>hlsl:</c> の節で認識するキー。</summary>
    private static readonly string[] KnownHlslKeys = ["compiler", "version", "enable-16bit-types"];

    /// <summary><c>glsl:</c> の節で認識するキー。</summary>
    private static readonly string[] KnownGlslKeys = ["compiler", "target", "spirv", "auto-map-locations", "auto-map-bindings"];

    /// <summary><c>glsl: target</c> に書ける値 (glslang の <c>--target-env</c> と同じ名前)。</summary>
    private static readonly string[] KnownGlslTargets = ["vulkan", "vulkan1.0", "vulkan1.1", "vulkan1.2", "vulkan1.3", "vulkan1.4", "opengl"];

    /// <summary><c>slang:</c> の節で認識するキー。</summary>
    private static readonly string[] KnownSlangKeys = ["target", "unscoped-enums", "experimental-features", "generic-entry-points"];

    /// <summary><c>slang: target</c> に書ける値 (slangc の <c>-target</c> の名前)。</summary>
    private static readonly string[] KnownSlangTargets = ["spirv", "glsl", "hlsl", "dxil", "metal", "wgsl", "cuda", "ptx", "cpp"];

    /// <summary><c>godot:</c> の節で認識するキー。</summary>
    private static readonly string[] KnownGodotKeys = ["project", "renderer"];

    /// <summary><c>godot: renderer</c> に書ける値 (Godot のプロジェクトの設定 <c>rendering/renderer/rendering_method</c> と同じ名前)。</summary>
    private static readonly string[] KnownGodotRenderers = ["forward_plus", "mobile", "gl_compatibility"];

    /// <summary><c>glsl: spirv</c> に書ける値。</summary>
    private static readonly string[] KnownSpirvVersions = ["1.0", "1.1", "1.2", "1.3", "1.4", "1.5", "1.6"];

    /// <summary><c>units:</c> の要素で認識するキー。</summary>
    private static readonly string[] KnownUnitKeys = ["files", "entry", "target", "stage", "defines", "symbols"];

    /// <summary>units の stage に書けるステージ (slangc の -stage)。</summary>
    private static readonly string[] KnownStages =
    [
        "vertex", "fragment", "pixel", "compute", "geometry", "hull", "domain", "mesh", "amplification",
        "raygeneration", "intersection", "anyhit", "closesthit", "miss", "callable",
    ];

    /// <summary><c>symbols:</c> の要素で認識するキー。</summary>
    private static readonly string[] KnownSymbolKeys = ["name", "values", "one-of", "at-most-one"];

    /// <summary>コンパイルのターゲットの形 (<c>ps_6_6</c>)。</summary>
    private static readonly System.Text.RegularExpressions.Regex TargetPattern =
        new("^(ps|vs|gs|hs|ds|cs|lib|ms|as)_[0-9]+_[0-9]+$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>指定したフォルダーから上へ辿って設定ファイルを探す。</summary>
    /// <param name="startDirectory">探索を開始するフォルダー。</param>
    /// <returns>見つかった設定ファイルのパス。見つからない場合は <see langword="null"/>。</returns>
    /// <remarks>リポジトリのルートに置く運用を想定している。解析対象のパスからルートまでを辿ることで、どのフォルダーから実行しても同じ設定が使われるようにする。</remarks>
    public static string? FindConfigurationFile(string startDirectory)
    {
        ArgumentNullException.ThrowIfNull(startDirectory);

        try
        {
            DirectoryInfo? directory = new(Path.GetFullPath(startDirectory));

            while (directory is not null)
            {
                string candidate = Path.Combine(directory.FullName, ShaderlynConfiguration.FileName);

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }

        return null;
    }

    /// <summary>設定ファイルを読み込む。</summary>
    /// <param name="filePath">設定ファイルのパス。</param>
    /// <returns>読み込んだ設定。</returns>
    /// <remarks>ファイルが読めない場合も例外にはせず、問題として報告した空の設定を返す。</remarks>
    public static ShaderlynConfiguration Load(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);

        string content;
        try
        {
            content = File.ReadAllText(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ShaderlynConfiguration
            {
                FilePath = filePath,
                Problems = [new ConfigurationProblem(0, SR.FormatFailedToReadConfigurationFile(FileErrorDescriber.Describe(ex, filePath)))],
            };
        }

        return Parse(content, filePath);
    }

    /// <summary>設定の内容を読み取る。</summary>
    /// <param name="content">設定ファイルの内容。</param>
    /// <param name="filePath">設定ファイルのパス。相対パスの解決と診断の位置に使う。</param>
    /// <returns>読み込んだ設定。</returns>
    public static ShaderlynConfiguration Parse(string content, string filePath)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(filePath);

        ImmutableArray<ConfigurationProblem>.Builder problems =
            ImmutableArray.CreateBuilder<ConfigurationProblem>();

        YamlNode? root = MinimalYamlParser.Parse(content, out ImmutableArray<YamlError> yamlErrors);

        foreach (YamlError error in yamlErrors)
        {
            problems.Add(new ConfigurationProblem(error.Line, error.Message));
        }

        if (root is null)
        {
            return new ShaderlynConfiguration { FilePath = filePath, Problems = problems.ToImmutable() };
        }

        if (root is not YamlMapping mapping)
        {
            problems.Add(new ConfigurationProblem(root.Line, SR.ConfigurationRootMustBeMapping));
            return new ShaderlynConfiguration { FilePath = filePath, Problems = problems.ToImmutable() };
        }

        Reader reader = new(mapping, filePath, problems);
        return reader.Read();
    }

    /// <summary>設定ファイル 1 つ分の読み取り。</summary>
    /// <param name="root">最上位の写像。</param>
    /// <param name="filePath">設定ファイルのパス。</param>
    /// <param name="problems">問題の報告先。</param>
    private sealed class Reader(
        YamlMapping root,
        string filePath,
        ImmutableArray<ConfigurationProblem>.Builder problems)
    {
        public ShaderlynConfiguration Read()
        {
            ReportUnknownKeys(root, KnownRootKeys, static (k, known) => SR.FormatUnknownKeyInConfiguration(k, known));
            CheckVersion();

            YamlMapping? unity = ReadSection("unity");

            if (unity is not null)
            {
                ReportUnknownKeys(unity, KnownUnityKeys, static (k, known) => SR.FormatUnknownKeyInSection("unity:", k, known));
            }

            YamlMapping? unreal = ReadSection("unreal");

            if (unreal is not null)
            {
                ReportUnknownKeys(unreal, KnownUnrealKeys, static (k, known) => SR.FormatUnknownKeyInSection("unreal:", k, known));
            }

            YamlMapping? hlsl = ReadSection("hlsl");

            if (hlsl is not null)
            {
                ReportUnknownKeys(hlsl, KnownHlslKeys, static (k, known) => SR.FormatUnknownKeyInSection("hlsl:", k, known));
            }

            ReportNonScalars(root, static k => SR.FormatNonScalarRoot(k), "version", "environment", "profile");
            ReportNonScalars(unity, static k => SR.FormatNonScalarInSection("unity:", k), "profile", "project", "editor", "generated", "version", "shader-compiler-backend");
            ReportNonScalars(unreal, static k => SR.FormatNonScalarInSection("unreal:", k), "engine", "project");
            ReportNonScalars(hlsl, static k => SR.FormatNonScalarInSection("hlsl:", k), "compiler", "version", "enable-16bit-types");

            YamlMapping? glsl = ReadSection("glsl");

            if (glsl is not null)
            {
                ReportUnknownKeys(glsl, KnownGlslKeys, static (k, known) => SR.FormatUnknownKeyInSection("glsl:", k, known));
            }

            ReportNonScalars(glsl, static k => SR.FormatNonScalarInSection("glsl:", k), "compiler", "target", "spirv", "auto-map-locations", "auto-map-bindings");

            YamlMapping? godot = ReadSection("godot");

            if (godot is not null)
            {
                ReportUnknownKeys(godot, KnownGodotKeys, static (k, known) => SR.FormatUnknownKeyInSection("godot:", k, known));
            }

            ReportNonScalars(godot, static k => SR.FormatNonScalarInSection("godot:", k), "project", "renderer");

            YamlMapping? slang = ReadSection("slang");

            if (slang is not null)
            {
                ReportUnknownKeys(slang, KnownSlangKeys, static (k, known) => SR.FormatUnknownKeyInSection("slang:", k, known));
            }

            ReportNonScalars(slang, static k => SR.FormatNonScalarInSection("slang:", k), "target", "unscoped-enums", "experimental-features", "generic-entry-points");

            (ImmutableArray<ConfiguredSymbol> symbols, ImmutableArray<ConfiguredSymbolGroup> groups) = ReadSymbols();

            return new ShaderlynConfiguration
            {
                FilePath = filePath,
                Environment = ReadOptionalScalar(root, "environment"),
                EnvironmentLine = root.TryGetScalar("environment", out YamlScalar? environment) ? environment.Line : 0,
                Profile = ReadProfile(unity),
                UnityProjectPath = ResolvePath(ReadOptionalScalar(unity, "project")),
                UnityEditorPath = ResolvePath(ReadOptionalScalar(unity, "editor")),
                UnityGeneratedDirectory = ResolvePath(ReadOptionalScalar(unity, "generated")),
                UnityVersion = ReadUnityVersion(unity),
                UnityGraphicsApis = unity?.TryGet("graphics-apis", out YamlNode? apisNode) == true && apisNode is YamlMapping ? [] : ReadUnityGraphicsApis(unity),
                UnityPlatformGraphicsApis = ReadUnityPlatformGraphicsApis(unity),
                UnityPlatforms = ReadUnityPlatforms(unity),
                UnityShaderCompilerBackend = ReadUnityShaderCompilerBackend(unity),
                UnrealEngineDirectory = ResolvePath(ReadOptionalScalar(unreal, "engine")),
                UnrealProjectDirectory = ResolvePath(ReadOptionalScalar(unreal, "project")),
                UnrealGeneratedDirectory = ResolvePath(ReadOptionalScalar(unreal, "generated")),
                UnrealVirtualPaths = ReadVirtualPaths(unreal),
                UnrealPermutations = ReadOptionalBoolean(unreal, "permutations", "unreal:"),
                HlslCompiler = ReadHlslCompiler(hlsl),
                HlslVersion = ReadHlslVersion(hlsl),
                HlslEnable16BitTypes = ReadHlslEnable16BitTypes(hlsl),
                GlslCompiler = ReadGlslCompiler(glsl),
                GlslTarget = ReadGlslTarget(glsl),
                GlslSpirv = ReadGlslSpirv(glsl),
                GlslAutoMapLocations = ReadOptionalBoolean(glsl, "auto-map-locations", "glsl:") ?? false,
                GlslAutoMapBindings = ReadOptionalBoolean(glsl, "auto-map-bindings", "glsl:") ?? false,
                GodotProjectPath = ResolvePath(ReadOptionalScalar(godot, "project")),
                GodotRenderer = ReadGodotRenderer(godot),
                SlangTarget = ReadSlangTarget(slang),
                SlangUnscopedEnums = ReadOptionalBoolean(slang, "unscoped-enums", "slang:") ?? false,
                SlangExperimentalFeatures = ReadOptionalBoolean(slang, "experimental-features", "slang:") ?? false,
                SlangGenericEntryPoints = ReadOptionalBoolean(slang, "generic-entry-points", "slang:") ?? false,
                Symbols = symbols,
                SymbolGroups = groups,
                Units = CheckSixteenBitTargets(ReadUnits(symbols, groups), ReadHlslEnable16BitTypesQuietly(hlsl)),
                IncludePaths = ReadIncludePaths(),
                Defines = ReadStringSequence("defines"),
                RuleSeverities = ReadRuleSeverities(
                    out ImmutableDictionary<string, ImmutableDictionary<string, string>> options,
                    out ImmutableArray<RuleSeverityPattern> severityPatterns),
                RuleSeverityPatterns = severityPatterns,
                RuleOptions = options,
                ReportMinSeverities = ReadReportMinSeverities(),
                ReportIncludeTrace = ReadReportIncludeTrace(),
                Problems = problems.ToImmutable(),
            };
        }

        /// <summary>設定ファイルのバージョンを確かめる。</summary>
        /// <remarks>バージョンが無いことは誤りにしない。書き始めの障壁を上げないためである。知らないバージョンは報告する。読み方が変わっている可能性があり、何も伝えずに古い解釈を当てはめると意図と違う設定になる。</remarks>
        private void CheckVersion()
        {
            if (!root.TryGetScalar("version", out YamlScalar? version))
            {
                return;
            }

            if (!version.TryGetInt32(out int value))
            {
                problems.Add(new ConfigurationProblem(version.Line, SR.FormatVersionMustBeInteger(version.Value)));
                return;
            }

            if (value > ShaderlynConfiguration.SupportedVersion)
            {
                problems.Add(new ConfigurationProblem(
                    version.Line,
                    SR.FormatConfigurationVersionNewerThanTool(value, ShaderlynConfiguration.SupportedVersion)));
            }
        }

        /// <summary>値を 1 つだけ書くキーに、並びや写像が書かれていないかを確認する。</summary>
        /// <param name="mapping">確かめる写像。無ければ何もしない。</param>
        /// <param name="formatMessage">キー名からエラーメッセージを組み立てる処理。</param>
        /// <param name="keys">値を 1 つだけ書くキー。</param>
        /// <remarks>型の違う値を黙って捨てない。 <c>environment: [unreal]</c> を読めないまま捨てると、既定の Unity の環境で解析し、設定が効いていないことに気づけない。</remarks>
        private void ReportNonScalars(YamlMapping? mapping, Func<string, string> formatMessage, params string[] keys)
        {
            if (mapping is null)
            {
                return;
            }

            foreach (string key in keys)
            {
                if (mapping.TryGet(key, out YamlNode? node) && node is not YamlScalar)
                {
                    problems.Add(new ConfigurationProblem(node.Line, formatMessage(key)));
                }
            }
        }

        /// <summary>写像からスカラーの値を読む。</summary>
        /// <param name="mapping">読む写像。無ければ値も無い。</param>
        /// <param name="key">キー。</param>
        /// <returns>値。無いか空なら <see langword="null"/>。</returns>
        private static string? ReadOptionalScalar(YamlMapping? mapping, string key)
            => mapping is not null && mapping.TryGetScalar(key, out YamlScalar? scalar) && scalar.Value.Length > 0
                ? scalar.Value
                : null;

        /// <summary>最上位の節 (キーと値の対) を読む。</summary>
        /// <param name="key">節の名前。</param>
        /// <returns>節。無いか空なら <see langword="null"/>。</returns>
        private YamlMapping? ReadSection(string key)
        {
            if (!root.TryGet(key, out YamlNode? node) || node is YamlScalar { Value.Length: 0 })
            {
                return null;
            }

            if (node is YamlMapping mapping)
            {
                return mapping;
            }

            problems.Add(new ConfigurationProblem(node.Line, SR.FormatSectionMustBeMapping(key)));
            return null;
        }

        /// <summary>レンダーパイプラインのプロファイルを読む。</summary>
        /// <param name="unity"><c>unity:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>プロファイルの名前。指定が無ければ <see langword="null"/>。</returns>
        /// <remarks>
        /// <para>
        /// 節の外の <c>profile</c> も読む。 v0.1 の設定ファイルをそのまま使えるようにするためである。
        /// ただし、Unity の環境だけの設定であることが分かるよう、<c>unity:</c> の下へ移すよう伝える。
        /// </para>
        /// <para>
        /// 両方あれば <c>unity:</c> の節が勝つ。食い違っていれば、どちらを使ったかを伝える。
        /// </para>
        /// </remarks>
        private string? ReadProfile(YamlMapping? unity)
        {
            string? inSection = ReadOptionalScalar(unity, "profile");

            if (!root.TryGetScalar("profile", out YamlScalar? legacy) || legacy.Value.Length == 0)
            {
                return inSection;
            }

            if (inSection is null)
            {
                problems.Add(new ConfigurationProblem(
                    legacy.Line,
                    SR.ProfileShouldBeUnderUnitySection));
                return legacy.Value;
            }

            problems.Add(new ConfigurationProblem(
                legacy.Line,
                SR.FormatProfileSpecifiedBothRootAndUnity(inSection)));
            return inSection;
        }

        /// <summary>Unreal の仮想パスの割り当て (<c>unreal: virtual-paths</c>) を読む。</summary>
        /// <param name="unreal"><c>unreal:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>仮想パスから、設定ファイルからの相対で解決したフォルダーへの対応。</returns>
        /// <remarks>
        /// <code>
        /// unreal:
        ///   virtual-paths:
        ///     /Plugin/MyPlugin: Plugins/MyPlugin/Shaders
        /// </code>
        /// </remarks>
        private ImmutableDictionary<string, string> ReadVirtualPaths(YamlMapping? unreal)
        {
            ImmutableDictionary<string, string>.Builder paths = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);

            if (unreal is null || !unreal.TryGet("virtual-paths", out YamlNode? node) || node is YamlScalar { Value.Length: 0 })
            {
                return paths.ToImmutable();
            }

            if (node is not YamlMapping mapping)
            {
                problems.Add(new ConfigurationProblem(node.Line, SR.UnrealVirtualPathsMustBeMapping));
                return paths.ToImmutable();
            }

            foreach (string key in mapping.Keys)
            {
                if (!key.StartsWith('/'))
                {
                    problems.Add(new ConfigurationProblem(
                        mapping.Entries[key].Line, SR.FormatVirtualPathMustStartWithSlash(key)));
                }
                else if (mapping.Entries[key] is YamlScalar { Value.Length: > 0 } directory)
                {
                    paths[key] = ResolvePath(directory.Value)!;
                }
                else
                {
                    problems.Add(new ConfigurationProblem(mapping.Entries[key].Line, SR.FormatVirtualPathMustSpecifyDirectory(key)));
                }
            }

            return paths.ToImmutable();
        }

        /// <summary>16 ビットの型を使うか (<c>hlsl: enable-16bit-types</c>) を、問題を報告せずに読む。</summary>
        /// <param name="hlsl"><c>hlsl:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>読めた値。</returns>
        private static bool? ReadHlslEnable16BitTypesQuietly(YamlMapping? hlsl)
            => hlsl is not null && hlsl.TryGetScalar("enable-16bit-types", out YamlScalar? value) && value.TryGetBoolean(out bool enabled)
                ? enabled
                : null;

        /// <summary>節の中の真偽の値を読む。</summary>
        /// <param name="section">節。無ければ <see langword="null"/>。</param>
        /// <param name="key">キー。</param>
        /// <param name="sectionName">報告に書く節の名前 (<c>unreal:</c>)。</param>
        /// <returns>値。書いていないか、真偽でなければ <see langword="null"/>。</returns>
        private bool? ReadOptionalBoolean(YamlMapping? section, string key, string sectionName)
        {
            if (section is null || !section.TryGetScalar(key, out YamlScalar? value) || value.Value.Length == 0)
            {
                return null;
            }

            if (!value.TryGetBoolean(out bool result))
            {
                problems.Add(new ConfigurationProblem(
                    value.Line, SR.FormatBooleanOptionExpected(sectionName, key, value.Value)));
                return null;
            }

            return result;
        }

        /// <summary>16 ビットの型を使うか (<c>hlsl: enable-16bit-types</c>) を読む。</summary>
        /// <param name="hlsl"><c>hlsl:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>指定があればその値。無いか読めなければ <see langword="null"/>。</returns>
        private bool? ReadHlslEnable16BitTypes(YamlMapping? hlsl)
        {
            if (hlsl is null || !hlsl.TryGetScalar("enable-16bit-types", out YamlScalar? value) || value.Value.Length == 0)
            {
                return null;
            }

            if (!value.TryGetBoolean(out bool enabled))
            {
                problems.Add(new ConfigurationProblem(
                    value.Line, SR.FormatBooleanOptionExpected("hlsl:", "enable-16bit-types", value.Value)));
                return null;
            }

            // 16 ビットの型は DXC の HLSL 2018 から。FXC には無い (手元の FXC / DXC 1.8 で確かめた)。
            if (enabled && ReadOptionalScalar(hlsl, "compiler")?.Trim().ToLowerInvariant() == "fxc")
            {
                problems.Add(new ConfigurationProblem(
                    value.Line, SR.Hlsl16BitTypesRequiresDxc));
            }
            else if (enabled && hlsl.TryGetScalar("version", out YamlScalar? version) && version.TryGetInt32(out int number) && number < 2018)
            {
                problems.Add(new ConfigurationProblem(
                    value.Line, SR.FormatHlsl16BitTypesRequiresHlsl2018(number)));
            }

            return enabled;
        }

        /// <summary>16 ビットの型を使う設定で、シェーダーモデル 6.2 より前のターゲットの単位を報告する。</summary>
        /// <param name="units">コンパイル単位。</param>
        /// <param name="enabled">16 ビットの型を使うか。</param>
        /// <returns>コンパイル単位 (そのまま)。</returns>
        /// <remarks>DXC は 6.2 より前のターゲットで <c>-enable-16bit-types</c> を拒む。</remarks>
        private ImmutableArray<ConfiguredUnit> CheckSixteenBitTargets(ImmutableArray<ConfiguredUnit> units, bool? enabled)
        {
            if (enabled != true)
            {
                return units;
            }

            foreach (ConfiguredUnit unit in units)
            {
                string[] parts = unit.Target?.Split('_') ?? [];

                if (parts.Length == 3
                    && int.TryParse(parts[1], out int major)
                    && int.TryParse(parts[2], out int minor)
                    && (major * 10) + minor < 62)
                {
                    problems.Add(new ConfigurationProblem(
                        unit.Line, SR.FormatHlsl16BitTypesRequiresShaderModel62(unit.Target)));
                }
            }

            return units;
        }

        /// <summary>コンパイラ (<c>hlsl: compiler</c>) を読む。</summary>
        /// <param name="hlsl"><c>hlsl:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns><c>dxc</c> か <c>fxc</c>。指定が無いか読めなければ <see langword="null"/>。</returns>
        private string? ReadHlslCompiler(YamlMapping? hlsl)
        {
            if (hlsl is null || !hlsl.TryGetScalar("compiler", out YamlScalar? compiler) || compiler.Value.Length == 0)
            {
                return null;
            }

            string value = compiler.Value.Trim().ToLowerInvariant();

            if (value is "dxc" or "fxc")
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                compiler.Line, SR.FormatInvalidHlslCompiler(compiler.Value)));
            return null;
        }

        /// <summary>GLSL のコンパイラ (<c>glsl: compiler</c>) を読む。</summary>
        /// <param name="glsl"><c>glsl:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns><c>glslang</c> か <c>glslc</c>。指定が無いか読めなければ <see langword="null"/>。</returns>
        private string? ReadGlslCompiler(YamlMapping? glsl)
        {
            if (glsl is null || !glsl.TryGetScalar("compiler", out YamlScalar? compiler) || compiler.Value.Length == 0)
            {
                return null;
            }

            string value = compiler.Value.Trim().ToLowerInvariant();

            if (value is "glslang" or "glslc")
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                compiler.Line, SR.FormatInvalidGlslCompiler(compiler.Value)));
            return null;
        }

        /// <summary>GLSL をどちら向けにコンパイルするか (<c>glsl: target</c>) を読む。</summary>
        /// <param name="glsl"><c>glsl:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns><c>vulkan</c> / <c>vulkan1.0</c> ～ <c>vulkan1.4</c> / <c>opengl</c>。指定が無いか読めなければ <see langword="null"/>。</returns>
        private string? ReadGlslTarget(YamlMapping? glsl)
        {
            if (glsl is null || !glsl.TryGetScalar("target", out YamlScalar? target) || target.Value.Length == 0)
            {
                return null;
            }

            string value = target.Value.Trim().ToLowerInvariant();

            if (KnownGlslTargets.Contains(value))
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                target.Line, SR.FormatInvalidSectionOptionChoice("glsl:", "target", string.Join(" / ", KnownGlslTargets), target.Value)));
            return null;
        }

        /// <summary>Slang のコンパイル先 (<c>slang: target</c>) を読む。</summary>
        /// <param name="slang"><c>slang:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>コンパイル先の名前。指定が無いか読めなければ <see langword="null"/>。</returns>
        private string? ReadSlangTarget(YamlMapping? slang)
        {
            if (slang is null || !slang.TryGetScalar("target", out YamlScalar? target) || target.Value.Length == 0)
            {
                return null;
            }

            string value = target.Value.Trim().ToLowerInvariant();

            if (KnownSlangTargets.Contains(value))
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                target.Line, SR.FormatInvalidSectionOptionChoice("slang:", "target", string.Join(" / ", KnownSlangTargets), target.Value)));
            return null;
        }

        /// <summary>Godot のレンダラー (<c>godot: renderer</c>) を読む。</summary>
        /// <param name="godot"><c>godot:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns><c>forward_plus</c> / <c>mobile</c> / <c>gl_compatibility</c>。指定が無いか読めなければ <see langword="null"/>。</returns>
        private string? ReadGodotRenderer(YamlMapping? godot)
        {
            if (godot is null || !godot.TryGetScalar("renderer", out YamlScalar? renderer) || renderer.Value.Length == 0)
            {
                return null;
            }

            string value = renderer.Value.Trim().ToLowerInvariant();

            if (KnownGodotRenderers.Contains(value))
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                renderer.Line, SR.FormatInvalidSectionOptionChoice("godot:", "renderer", string.Join(" / ", KnownGodotRenderers), renderer.Value)));
            return null;
        }

        /// <summary>SPIR-V のバージョン (<c>glsl: spirv</c>) を読む。</summary>
        /// <param name="glsl"><c>glsl:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns><c>1.0</c> ～ <c>1.6</c>。指定が無いか読めなければ <see langword="null"/>。</returns>
        private string? ReadGlslSpirv(YamlMapping? glsl)
        {
            if (glsl is null || !glsl.TryGetScalar("spirv", out YamlScalar? spirv) || spirv.Value.Length == 0)
            {
                return null;
            }

            string value = spirv.Value.Trim();

            if (KnownSpirvVersions.Contains(value))
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                spirv.Line, SR.FormatInvalidSectionOptionChoice("glsl:", "spirv", string.Join(" / ", KnownSpirvVersions), spirv.Value)));
            return null;
        }

        /// <summary>Unity のバージョン (<c>unity: version</c>) を読む。</summary>
        /// <param name="unity"><c>unity:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>バージョン。指定が無いか読めなければ <see langword="null"/>。</returns>
        /// <remarks>
        /// <c>6.3</c> / <c>6000.3.0f1</c> / <c>2022.3</c> のように、主番号と副番号が数字で始まるものを受け付ける。
        /// どのバージョンの範囲に当たるかは Unity の環境が決める。
        /// </remarks>
        private string? ReadUnityVersion(YamlMapping? unity)
        {
            if (unity is null || !unity.TryGetScalar("version", out YamlScalar? version) || version.Value.Length == 0)
            {
                return null;
            }

            string[] parts = version.Value.Trim().Split('.');

            if (parts.Length >= 2
                && parts[0].Length > 0 && parts[0].All(char.IsAsciiDigit)
                && parts[1].Length > 0 && char.IsAsciiDigit(parts[1][0]))
            {
                return version.Value.Trim();
            }

            problems.Add(new ConfigurationProblem(
                version.Line, SR.FormatInvalidUnityVersion(version.Value)));
            return null;
        }

        /// <summary>シェーダーをコンパイルするグラフィックス API (<c>unity: graphics-apis</c>) を読む。</summary>
        /// <param name="unity"><c>unity:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>API の名前 (小文字)。指定が無ければ空。</returns>
        private ImmutableArray<string> ReadUnityGraphicsApis(YamlMapping? unity)
        {
            if (unity is null)
            {
                return [];
            }

            return ReadGraphicsApiNames(unity, "graphics-apis");
        }

        /// <summary>グラフィックス API の名前の並びを読む。</summary>
        /// <param name="mapping">並びを持つ節。</param>
        /// <param name="key">並びのキー。</param>
        /// <param name="platform">プラットフォームごとの指定なら、その名前。</param>
        /// <returns>API の名前 (小文字)。</returns>
        private ImmutableArray<string> ReadGraphicsApiNames(YamlMapping mapping, string key, string? platform = null)
        {
            ImmutableArray<string>.Builder apis = ImmutableArray.CreateBuilder<string>();
            int line = mapping.TryGet(key, out YamlNode? node) ? node.Line : 0;

            foreach (string value in ReadStringSequence(mapping, key))
            {
                string name = value.Trim().ToLowerInvariant() switch
                {
                    "d3d11" => "dx11",
                    "d3d12" => "dx12",
                    { } other => other,
                };

                if (KnownGraphicsApis.Contains(name))
                {
                    apis.Add(name);
                }
                else
                {
                    string known = string.Join(" / ", KnownGraphicsApis);
                    problems.Add(new ConfigurationProblem(
                        line,
                        platform is null
                            ? SR.FormatUnknownUnityGraphicsApi(value, known)
                            : SR.FormatUnknownUnityPlatformGraphicsApi(platform, value, known)));
                }
            }

            return [.. apis.Distinct(StringComparer.Ordinal)];
        }

        /// <summary>プラットフォームごとのグラフィックス API (<c>unity: graphics-apis</c> の対応付け) を読む。</summary>
        /// <param name="unity"><c>unity:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>プラットフォームの名前から API の名前 (小文字) への対応。並びで書いた場合は空。</returns>
        private ImmutableDictionary<string, ImmutableArray<string>> ReadUnityPlatformGraphicsApis(YamlMapping? unity)
        {
            if (unity is null || !unity.TryGet("graphics-apis", out YamlNode? node) || node is not YamlMapping mapping)
            {
                return ImmutableDictionary<string, ImmutableArray<string>>.Empty;
            }

            ImmutableDictionary<string, ImmutableArray<string>>.Builder result = ImmutableDictionary.CreateBuilder<string, ImmutableArray<string>>(StringComparer.Ordinal);

            foreach (string key in mapping.Keys)
            {
                string platform = key.Trim().ToLowerInvariant();

                if (!KnownPlatforms.Contains(platform))
                {
                    problems.Add(new ConfigurationProblem(
                        mapping.Entries[key].Line, SR.FormatUnknownUnityGraphicsApiPlatform(key, string.Join(" / ", KnownPlatforms))));
                    continue;
                }

                result[platform] = ReadGraphicsApiNames(mapping, key, key);
            }

            return result.ToImmutable();
        }

        /// <summary>シェーダーをビルドするプラットフォーム (<c>unity: platforms</c>) を読む。</summary>
        /// <param name="unity"><c>unity:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>プラットフォームの名前 (小文字)。指定が存在しなければ空。</returns>
        private ImmutableArray<string> ReadUnityPlatforms(YamlMapping? unity)
        {
            if (unity is null)
            {
                return [];
            }

            ImmutableArray<string>.Builder platforms = ImmutableArray.CreateBuilder<string>();
            int line = unity.TryGet("platforms", out YamlNode? node) ? node.Line : 0;

            foreach (string value in ReadStringSequence(unity, "platforms"))
            {
                string name = value.Trim().ToLowerInvariant();

                if (KnownPlatforms.Contains(name))
                {
                    platforms.Add(name);
                }
                else
                {
                    problems.Add(new ConfigurationProblem(
                        line, SR.FormatUnknownUnityPlatform(value, string.Join(" / ", KnownPlatforms))));
                }
            }

            return [.. platforms.Distinct(StringComparer.Ordinal)];
        }

        /// <summary>Shader Compiler Backend (<c>unity: shader-compiler-backend</c>) を読む。</summary>
        /// <param name="unity"><c>unity:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns><c>fxc</c> か <c>dxc</c>。指定が無いか読めなければ <see langword="null"/>。</returns>
        private string? ReadUnityShaderCompilerBackend(YamlMapping? unity)
        {
            if (unity is null || !unity.TryGetScalar("shader-compiler-backend", out YamlScalar? backend) || backend.Value.Length == 0)
            {
                return null;
            }

            string value = backend.Value.Trim().ToLowerInvariant();

            if (value is "dxc" or "fxc")
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                backend.Line, SR.FormatInvalidUnityShaderCompilerBackend(backend.Value)));
            return null;
        }

        /// <summary>HLSL の言語のバージョン (<c>hlsl: version</c>、DXC の <c>-HV</c>) を読む。</summary>
        /// <param name="hlsl"><c>hlsl:</c> の節。無ければ <see langword="null"/>。</param>
        /// <returns>2016 / 2017 / 2018 / 2021。指定が無いか読めなければ <see langword="null"/>。</returns>
        /// <remarks>DXC 1.8 は 2015 をコンパイルできない (言語サービス専用) ので、受け付けない。</remarks>
        private int? ReadHlslVersion(YamlMapping? hlsl)
        {
            if (hlsl is null || !hlsl.TryGetScalar("version", out YamlScalar? version) || version.Value.Length == 0)
            {
                return null;
            }

            if (version.TryGetInt32(out int value) && value is 2016 or 2017 or 2018 or 2021)
            {
                return value;
            }

            problems.Add(new ConfigurationProblem(
                version.Line, SR.FormatInvalidSectionOptionChoice("hlsl:", "version", "2016 / 2017 / 2018 / 2021", version.Value)));
            return null;
        }

        /// <summary>構成を切り替えるシンボル (<c>symbols:</c>) を読む。</summary>
        /// <returns>シンボルと、同時には有効にならない組。</returns>
        /// <remarks>
        /// <code>
        /// symbols:
        ///   - name: QUALITY
        ///     values: [0, 1, 2]          # 省略すると「定義されているか・いないか」
        ///   - name: USE_FOG
        ///   - one-of: [MODE_A, MODE_B]   # 同時には有効にならず、どれか 1 つは有効
        ///   - at-most-one: [FX_A, FX_B]  # 同時には有効にならない
        /// </code>
        /// 組に書いた名前は、<c>name</c> で宣言していなくても構成を切り替えるシンボルになる。
        /// </remarks>
        private (ImmutableArray<ConfiguredSymbol> Symbols, ImmutableArray<ConfiguredSymbolGroup> Groups) ReadSymbols()
        {
            ImmutableArray<ConfiguredSymbol>.Builder symbols = ImmutableArray.CreateBuilder<ConfiguredSymbol>();
            ImmutableArray<ConfiguredSymbolGroup>.Builder groups = ImmutableArray.CreateBuilder<ConfiguredSymbolGroup>();

            foreach (YamlMapping item in ReadMappingSequence("symbols"))
            {
                ReportUnknownKeys(item, KnownSymbolKeys, static (k, known) => SR.FormatUnknownKeyInSymbolsItem(k, known));
                ReportNonScalars(item, static k => SR.FormatNonScalarInSymbolsItem(k), "name");

                string[] kinds = [.. new[] { "name", "one-of", "at-most-one" }.Where(item.Entries.ContainsKey)];

                if (kinds.Length != 1)
                {
                    problems.Add(new ConfigurationProblem(
                        item.Line, SR.SymbolEntryMustSpecifyExactlyOneKind));
                    continue;
                }

                if (kinds[0] == "name")
                {
                    if (ReadSymbol(item) is { } symbol)
                    {
                        if (symbols.Any(s => s.Name == symbol.Name))
                        {
                            problems.Add(new ConfigurationProblem(symbol.Line, SR.FormatDuplicateSymbolDeclaration(symbol.Name)));
                            continue;
                        }

                        symbols.Add(symbol);
                    }

                    continue;
                }

                if (item.Entries[kinds[0]] is not YamlSequence members
                    || members.Items.Length < 2
                    || members.Items.Any(m => m is not YamlScalar { Value.Length: > 0 }))
                {
                    problems.Add(new ConfigurationProblem(item.Line, SR.FormatSymbolGroupRequiresAtLeastTwoNames(kinds[0])));
                    continue;
                }

                groups.Add(new ConfiguredSymbolGroup(
                    [.. members.Items.Cast<YamlScalar>().Select(m => m.Value)],
                    RequiresOne: kinds[0] == "one-of",
                    item.Line));
            }

            foreach (ConfiguredSymbolGroup group in groups)
            {
                foreach (string name in group.Symbols.Where(n => symbols.FirstOrDefault(s => s.Name == n) is { Values.IsEmpty: false }))
                {
                    problems.Add(new ConfigurationProblem(
                        group.Line, SR.FormatMultiValueSymbolCannotBeInGroup(name)));
                }
            }

            return (symbols.ToImmutable(), groups.ToImmutable());
        }

        /// <summary><c>symbols:</c> の <c>name</c> の要素を読む。</summary>
        /// <param name="item">要素。</param>
        /// <returns>シンボル。読めなければ <see langword="null"/>。</returns>
        private ConfiguredSymbol? ReadSymbol(YamlMapping item)
        {
            if (!item.TryGetScalar("name", out YamlScalar? name) || name.Value.Length == 0)
            {
                // 値が 1 つでないものは ReportNonScalars が報告している。
                if (item.Entries["name"] is YamlScalar)
                {
                    problems.Add(new ConfigurationProblem(item.Line, SR.SymbolNameRequired));
                }

                return null;
            }

            if (!item.TryGet("values", out YamlNode? valuesNode))
            {
                return new ConfiguredSymbol(name.Value, [], name.Line);
            }

            List<int> values = [];

            if (valuesNode is YamlSequence sequence)
            {
                foreach (YamlNode value in sequence.Items)
                {
                    if (value is YamlScalar scalar && scalar.TryGetInt32(out int number))
                    {
                        if (!values.Contains(number))
                        {
                            values.Add(number);
                        }
                    }
                    else
                    {
                        problems.Add(new ConfigurationProblem(value.Line, SR.FormatSymbolValuesMustBeIntegers(name.Value)));
                        return null;
                    }
                }
            }

            if (values.Count < 2)
            {
                problems.Add(new ConfigurationProblem(
                    valuesNode.Line, SR.FormatSymbolValuesRequiresAtLeastTwo(name.Value)));
                return null;
            }

            return new ConfiguredSymbol(name.Value, [.. values], name.Line);
        }

        /// <summary>コンパイル単位 (<c>units:</c>) を読む。</summary>
        /// <param name="symbols">宣言したシンボル。単位が使うシンボルの名前を確かめる。</param>
        /// <param name="groups">宣言した組。</param>
        /// <returns>単位。</returns>
        /// <remarks>
        /// <code>
        /// units:
        ///   - files: Shaders/**/*.hlsl
        ///     entry: MainPS
        ///     target: ps_6_6
        ///     defines: [USE_FOO=1]
        ///     symbols: [QUALITY]
        /// </code>
        /// </remarks>
        private ImmutableArray<ConfiguredUnit> ReadUnits(
            ImmutableArray<ConfiguredSymbol> symbols,
            ImmutableArray<ConfiguredSymbolGroup> groups)
        {
            ImmutableArray<ConfiguredUnit>.Builder units = ImmutableArray.CreateBuilder<ConfiguredUnit>();
            string baseDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? string.Empty;

            HashSet<string> declared = [.. symbols.Select(s => s.Name), .. groups.SelectMany(g => g.Symbols)];

            foreach (YamlMapping item in ReadMappingSequence("units"))
            {
                ReportUnknownKeys(item, KnownUnitKeys, static (k, known) => SR.FormatUnknownKeyInUnitsItem(k, known));
                ReportNonScalars(item, static k => SR.FormatNonScalarInUnitsItem(k), "files", "entry", "target", "stage");

                if (ReadOptionalScalar(item, "files") is not { } files)
                {
                    // 書いてあるのに値が 1 つでないものは、上で報告している。
                    if (!item.Entries.ContainsKey("files"))
                    {
                        problems.Add(new ConfigurationProblem(item.Line, SR.UnitEntryRequiresFiles));
                    }

                    continue;
                }

                string? target = ReadOptionalScalar(item, "target");

                if (target is not null && !TargetPattern.IsMatch(target))
                {
                    problems.Add(new ConfigurationProblem(
                        item.Entries["target"].Line,
                        SR.FormatInvalidUnitTarget(target)));
                    target = null;
                }

                string? stage = ReadOptionalScalar(item, "stage");

                if (stage is not null && !KnownStages.Contains(stage))
                {
                    problems.Add(new ConfigurationProblem(
                        item.Entries["stage"].Line,
                        SR.FormatInvalidUnitStage(stage, string.Join(" / ", KnownStages))));
                    stage = null;
                }

                ImmutableArray<string>? unitSymbols = null;

                if (item.TryGet("symbols", out YamlNode? _))
                {
                    unitSymbols = ReadStringSequence(item, "symbols");

                    foreach (string name in unitSymbols.Value.Where(n => !declared.Contains(n)))
                    {
                        problems.Add(new ConfigurationProblem(
                            item.Entries["symbols"].Line, SR.FormatUndeclaredUnitSymbol(name)));
                    }
                }

                units.Add(new ConfiguredUnit(files, baseDirectory, item.Line)
                {
                    Entry = ReadOptionalScalar(item, "entry"),
                    Target = target,
                    Stage = stage,
                    Defines = ReadStringSequence(item, "defines"),
                    Symbols = unitSymbols,
                });
            }

            return units.ToImmutable();
        }

        /// <summary>最上位の、写像の並びを読む。</summary>
        /// <param name="key">キー。</param>
        /// <returns>写像の要素。写像でない要素は報告して飛ばす。</returns>
        private IEnumerable<YamlMapping> ReadMappingSequence(string key)
        {
            if (!root.TryGet(key, out YamlNode? node) || node is YamlScalar { Value.Length: 0 })
            {
                yield break;
            }

            if (node is not YamlSequence sequence)
            {
                problems.Add(new ConfigurationProblem(node.Line, SR.FormatMappingSequenceExpected(key)));
                yield break;
            }

            foreach (YamlNode item in sequence.Items)
            {
                if (item is YamlMapping mapping)
                {
                    yield return mapping;
                }
                else
                {
                    problems.Add(new ConfigurationProblem(item.Line, SR.FormatMappingSequenceItemMustBeMapping(key)));
                }
            }
        }

        /// <summary>設定ファイルからの相対パスを解決する。</summary>
        /// <param name="path">設定に書かれたパス。</param>
        /// <returns>絶対パス。指定が無ければ <see langword="null"/>。</returns>
        private string? ResolvePath(string? path)
        {
            if (path is null)
            {
                return null;
            }

            string? baseDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath));

            return string.IsNullOrEmpty(baseDirectory)
                ? path
                : Path.GetFullPath(Path.Combine(baseDirectory, path));
        }

        /// <summary><c>include-paths</c> を読み、設定ファイルからの相対で解決する。</summary>
        /// <returns>絶対パスに直した探索パス。</returns>
        /// <remarks>相対の基点は設定ファイルの場所である。実行時の作業フォルダーを基点にすると、どこから実行したかによって解決結果が変わり、CI とローカルで挙動が食い違う。</remarks>
        private ImmutableArray<string> ReadIncludePaths()
        {
            string? baseDirectory = Path.GetDirectoryName(Path.GetFullPath(filePath));

            return
            [
                .. ReadStringSequence("include-paths")
                    .Select(path => string.IsNullOrEmpty(baseDirectory)
                        ? path
                        : Path.GetFullPath(Path.Combine(baseDirectory, path)))
            ];
        }

        private ImmutableArray<string> ReadStringSequence(string key) => ReadStringSequence(root, key);

        private ImmutableArray<string> ReadStringSequence(YamlMapping mapping, string key)
        {
            if (!mapping.TryGet(key, out YamlNode? node))
            {
                return [];
            }

            if (node is YamlScalar { Value.Length: 0 })
            {
                return [];
            }

            if (node is not YamlSequence sequence)
            {
                problems.Add(new ConfigurationProblem(node.Line, SR.FormatStringSequenceExpected(key)));
                return [];
            }

            ImmutableArray<string>.Builder values = ImmutableArray.CreateBuilder<string>();

            foreach (YamlNode item in sequence.Items)
            {
                if (item is YamlScalar scalar)
                {
                    values.Add(scalar.Value);
                }
                else
                {
                    problems.Add(new ConfigurationProblem(item.Line, SR.FormatStringSequenceItemMustBeString(key)));
                }
            }

            return values.ToImmutable();
        }

        /// <summary><c>rules</c> の内容を読む。</summary>
        /// <param name="options">読み取ったルール固有のオプション。</param>
        /// <param name="patterns">ルール ID の正規表現と重要度 (書いた順)。</param>
        /// <returns>ルール ID から重要度への対応。</returns>
        /// <remarks>
        /// 2 通りの書き方を受け付ける。キーを <c>/</c> で囲むと、ルール ID の正規表現になる (重要度だけを書ける)。
        /// <code>
        /// rules:
        ///   /SL.*/: error
        ///   SL1003: error
        ///   CF0411:
        ///     severity: warning
        ///     options: { maxSamplers: 8 }
        /// </code>
        /// </remarks>
        private ImmutableDictionary<string, DiagnosticSeverity> ReadRuleSeverities(
            out ImmutableDictionary<string, ImmutableDictionary<string, string>> options,
            out ImmutableArray<RuleSeverityPattern> patterns)
        {
            ImmutableDictionary<string, DiagnosticSeverity>.Builder severities =
                ImmutableDictionary.CreateBuilder<string, DiagnosticSeverity>(StringComparer.OrdinalIgnoreCase);
            ImmutableDictionary<string, ImmutableDictionary<string, string>>.Builder optionBuilder =
                ImmutableDictionary.CreateBuilder<string, ImmutableDictionary<string, string>>(
                    StringComparer.OrdinalIgnoreCase);
            ImmutableArray<RuleSeverityPattern>.Builder patternBuilder = ImmutableArray.CreateBuilder<RuleSeverityPattern>();

            if (root.TryGet("rules", out YamlNode? node) && node is YamlMapping rules)
            {
                foreach (string ruleId in rules.Keys)
                {
                    YamlNode value = rules.Entries[ruleId];

                    if (ruleId.Length >= 2 && ruleId[0] == '/' && ruleId[^1] == '/')
                    {
                        ReadRulePattern(ruleId, value, patternBuilder);
                        continue;
                    }

                    switch (value)
                    {
                        case YamlScalar scalar:
                            AddSeverity(severities, ruleId, scalar);
                            break;

                        case YamlMapping detail:
                            ReadRuleDetail(ruleId, detail, severities, optionBuilder);
                            break;

                        default:
                            problems.Add(new ConfigurationProblem(
                                value.Line, SR.FormatInvalidRuleConfiguration(ruleId)));
                            break;
                    }
                }
            }
            else if (node is not null and not YamlScalar { Value.Length: 0 })
            {
                problems.Add(new ConfigurationProblem(node.Line, SR.RulesMustBeMapping));
            }

            options = optionBuilder.ToImmutable();
            patterns = patternBuilder.ToImmutable();
            return severities.ToImmutable();
        }

        /// <summary><c>rules:</c> の、ルール ID を正規表現で書いた項目 (<c>/SL.*/: error</c>) を読む。</summary>
        /// <param name="key">書かれたキー (<c>/</c> で囲んだもの)。</param>
        /// <param name="value">値。重要度か、<c>severity</c> だけを持つ写像。</param>
        /// <param name="patterns">読んだものを足す先。</param>
        /// <remarks> <c>options</c> は書けない。オプションはルールごとに意味が違うので、まとめて渡すとどのルールにも合わない値を渡すことになる。</remarks>
        private void ReadRulePattern(string key, YamlNode value, ImmutableArray<RuleSeverityPattern>.Builder patterns)
        {
            YamlScalar? scalar = value as YamlScalar;

            if (value is YamlMapping detail)
            {
                ReportUnknownKeys(detail, ["severity", "options"], (k, known) => SR.FormatUnknownKeyInRule(key, k, known));
                ReportNonScalars(detail, k => SR.FormatNonScalarInRule(key, k), "severity");

                if (detail.TryGet("options", out YamlNode? optionsNode))
                {
                    problems.Add(new ConfigurationProblem(
                        optionsNode.Line, SR.FormatRegexRuleCannotHaveOptions(key)));
                }

                detail.TryGetScalar("severity", out scalar);
            }

            if (scalar is null)
            {
                if (value is not YamlMapping)
                {
                    problems.Add(new ConfigurationProblem(value.Line, SR.FormatInvalidRuleConfiguration(key)));
                }

                return;
            }

            if (!TryParseSeverity(scalar.Value, out DiagnosticSeverity severity))
            {
                problems.Add(new ConfigurationProblem(
                    scalar.Line,
                    SR.FormatInvalidRuleSeverity(key, scalar.Value)));
                return;
            }

            try
            {
                patterns.Add(new RuleSeverityPattern(key[1..^1], severity));
            }
            catch (ArgumentException exception)
            {
                problems.Add(new ConfigurationProblem(
                    value.Line, SR.FormatInvalidRuleRegex(key, exception.Message)));
            }
        }

        /// <summary>出力に出す指摘の最低の重要度 (<c>report: min-severity</c>) を読む。</summary>
        /// <returns>出力形式の名前から重要度への対応。すべての形式に同じ値なら空文字のキー。</returns>
        /// <remarks>
        /// <code>
        /// report:
        ///   min-severity: warning      # すべての形式
        /// report:
        ///   min-severity:              # 形式ごと (書かなかった形式はすべての指摘を出す)
        ///     text: error
        ///     sarif: info
        /// </code>
        /// </remarks>
        /// <summary>ヘッダの中の指摘に、取り込んだ経路をどこまで出すか (<c>report: include-trace</c>) を読む。</summary>
        /// <returns><c>none</c> / <c>first</c> / <c>all</c>。書いていなければ <see langword="null"/>。</returns>
        /// <remarks><c>report:</c> の形の誤りは <see cref="ReadReportMinSeverities"/> が伝えるので、ここでは伝えない。</remarks>
        private string? ReadReportIncludeTrace()
        {
            if (!root.TryGet("report", out YamlNode? node)
                || node is not YamlMapping report
                || report.Entries.GetValueOrDefault("include-trace") is not { } value)
            {
                return null;
            }

            if (value is YamlScalar { Value: "none" or "first" or "all" } scalar)
            {
                return scalar.Value;
            }

            problems.Add(new ConfigurationProblem(value.Line, SR.InvalidReportIncludeTrace));
            return null;
        }

        private ImmutableDictionary<string, DiagnosticSeverity> ReadReportMinSeverities()
        {
            ImmutableDictionary<string, DiagnosticSeverity>.Builder severities =
                ImmutableDictionary.CreateBuilder<string, DiagnosticSeverity>(StringComparer.OrdinalIgnoreCase);
            YamlMapping? report = ReadSection("report");

            if (report is null)
            {
                return severities.ToImmutable();
            }

            ReportUnknownKeys(report, KnownReportKeys, static (k, known) => SR.FormatUnknownKeyInSection("report:", k, known));

            switch (report.Entries.GetValueOrDefault("min-severity"))
            {
                case null:
                case YamlScalar { Value.Length: 0 }:
                    break;

                case YamlScalar scalar:
                    AddReportSeverity(severities, string.Empty, scalar);
                    break;

                case YamlMapping formats:
                    ReportUnknownKeys(formats, KnownReportFormats, static (k, known) => SR.FormatUnknownKeyInReportMinSeverity(k, known));

                    foreach (string format in formats.Keys.Where(k => KnownReportFormats.Contains(k, StringComparer.Ordinal)))
                    {
                        if (formats.Entries[format] is YamlScalar value)
                        {
                            AddReportSeverity(severities, format, value);
                        }
                        else
                        {
                            problems.Add(new ConfigurationProblem(
                                formats.Entries[format].Line, SR.FormatReportMinSeverityFormatMustBeScalar(format)));
                        }
                    }

                    break;

                case YamlNode other:
                    problems.Add(new ConfigurationProblem(
                        other.Line,
                        SR.InvalidReportMinSeverityStructure));
                    break;
            }

            return severities.ToImmutable();
        }

        private void AddReportSeverity(
            ImmutableDictionary<string, DiagnosticSeverity>.Builder severities,
            string format,
            YamlScalar scalar)
        {
            if (TryParseSeverity(scalar.Value, out DiagnosticSeverity severity) && severity != DiagnosticSeverity.None)
            {
                severities[format] = severity;
                return;
            }

            problems.Add(new ConfigurationProblem(
                scalar.Line,
                format.Length == 0
                    ? SR.FormatInvalidReportMinSeverity(scalar.Value)
                    : SR.FormatInvalidReportMinSeverityForFormat(format, scalar.Value)));
        }

        private void ReadRuleDetail(
            string ruleId,
            YamlMapping detail,
            ImmutableDictionary<string, DiagnosticSeverity>.Builder severities,
            ImmutableDictionary<string, ImmutableDictionary<string, string>>.Builder optionBuilder)
        {
            ReportUnknownKeys(detail, ["severity", "options"], (k, known) => SR.FormatUnknownKeyInRule(ruleId, k, known));
            ReportNonScalars(detail, k => SR.FormatNonScalarInRule(ruleId, k), "severity");

            if (detail.TryGetScalar("severity", out YamlScalar? severity))
            {
                AddSeverity(severities, ruleId, severity);
            }

            if (!detail.TryGet("options", out YamlNode? optionsNode))
            {
                return;
            }

            if (optionsNode is not YamlMapping optionsMapping)
            {
                problems.Add(new ConfigurationProblem(
                    optionsNode.Line, SR.FormatRuleOptionsMustBeMapping(ruleId)));
                return;
            }

            ImmutableDictionary<string, string>.Builder values =
                ImmutableDictionary.CreateBuilder<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (string optionName in optionsMapping.Keys)
            {
                if (optionsMapping.Entries[optionName] is YamlScalar optionValue)
                {
                    values[optionName] = optionValue.Value;
                }
                else
                {
                    problems.Add(new ConfigurationProblem(
                        optionsMapping.Entries[optionName].Line,
                        SR.FormatRuleOptionValueMustBeString(ruleId)));
                }
            }

            optionBuilder[ruleId] = values.ToImmutable();
        }

        private void AddSeverity(
            ImmutableDictionary<string, DiagnosticSeverity>.Builder severities,
            string ruleId,
            YamlScalar scalar)
        {
            if (TryParseSeverity(scalar.Value, out DiagnosticSeverity severity))
            {
                severities[ruleId] = severity;
                return;
            }

            problems.Add(new ConfigurationProblem(
                scalar.Line,
                SR.FormatInvalidRuleSeverity(ruleId, scalar.Value)));
        }

        /// <summary>認識できないキーを報告する。</summary>
        /// <param name="mapping">検査する写像。</param>
        /// <param name="knownKeys">認識するキー。</param>
        /// <param name="formatMessage">未知のキー名と有効なキー一覧からエラーメッセージを組み立てる処理。</param>
        /// <remarks>綴りを間違えたキーを、何も伝えずに無視してはならない。「設定したつもりで効いていない」ことに気づけないまま運用されるのは、設定を書けないことよりも悪い。</remarks>
        private void ReportUnknownKeys(YamlMapping mapping, string[] knownKeys, Func<string, string, string> formatMessage)
        {
            foreach (string key in mapping.Keys)
            {
                if (!knownKeys.Contains(key, StringComparer.Ordinal))
                {
                    problems.Add(new ConfigurationProblem(
                        mapping.Entries[key].Line,
                        formatMessage(key, string.Join(", ", knownKeys))));
                }
            }
        }
    }

    /// <summary>重要度の綴りを解釈する。</summary>
    /// <param name="text">設定に書かれた文字列。</param>
    /// <param name="severity">解釈できた重要度。</param>
    /// <returns>解釈できた場合は <see langword="true"/>。</returns>
    private static bool TryParseSeverity(string text, out DiagnosticSeverity severity)
        => Enum.TryParse(text, ignoreCase: true, out severity);
}
