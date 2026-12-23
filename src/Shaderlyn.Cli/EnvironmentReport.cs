using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Shaderlyn.CFamily.Preprocessing;
using Shaderlyn.Cli.Environments;
using Shaderlyn.Configuration;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Unity;

namespace Shaderlyn.Cli;

/// <summary>解析はせずに、解析が使う環境 (設定ファイル・Unity のインストール先・パッケージの解決先) を書き出す。</summary>
/// <remarks>
/// <para>
/// 環境の誤りは、指摘が「出ない」ことでしか現れない。
/// Editor やパッケージの場所を取り違えるとヘッダが読めず、ルールは誤検出を避けるために自ら検査を見送る
/// (<c>CF0101</c>)。設定ファイルを拾えていなければ、書いたはずの重要度が効かない。
/// どちらも解析結果だけを見ていては気づきにくいので、解析の前に確かめられるようにする。
/// </para>
/// <para>
/// 解析と同じ手順で決める。
/// ここで独自に探すと、表示と実際の解析が食い違う。Editor の決め方は <see cref="UnityInstallation.Lookup"/>、
/// 探索順は <see cref="SemanticsSetup.GetIncludeSearchPaths"/>、パッケージは解析と同じ解決器に尋ねる。
/// </para>
/// </remarks>
internal static partial class EnvironmentReport
{
    /// <summary>解決できなかった <c>#include</c> を並べる上限。</summary>
    private const int MaxListedUnresolved = 20;

    /// <summary>問題を示す印。</summary>
    private const string Warning = "⚠ ";

    /// <summary>環境を書き出した文字列を作る。</summary>
    /// <param name="options">コマンドライン引数の解析結果。</param>
    /// <param name="settings">設定ファイルを反映した実行時の設定。</param>
    /// <param name="environment">解析する環境。</param>
    /// <param name="files">見つかった解析対象のファイル。</param>
    /// <param name="missingPaths">存在しなかった解析対象のパス。</param>
    /// <param name="version">このツールのバージョン。</param>
    /// <param name="group">
    /// 解析設定 (設定ファイルと環境) が複数あるときの、この解析設定の番号 (1 から) と数。1 つなら <see langword="null"/>。
    /// 見出し (ツールのバージョン) は最初の解析設定にだけ書き、解析設定ごとに区切りを書く。
    /// </param>
    /// <returns>書き出した文字列。</returns>
    public static string Build(
        CommandLineOptions options,
        EffectiveSettings settings,
        IAnalysisEnvironment environment,
        ImmutableArray<string> files,
        ImmutableArray<string> missingPaths,
        string version,
        (int Index, int Count)? group = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(environment);

        StringBuilder builder = new();

        if (group is not { Index: > 1 })
        {
            Line(builder, SR.FormatEnvHeader(version));
        }

        if (group is { } current)
        {
            builder.AppendLine();
            Line(builder, SR.FormatEnvSettingGroupHeader(current.Index, current.Count, environment.DisplayName, settings.Configuration.FilePath ?? SR.EnvNone));
        }

        WriteInputs(builder, options, environment, files, missingPaths);
        WriteConfiguration(builder, options, settings, environment);

        // Unity のプロジェクト・Editor・パッケージは、Unity の環境でだけ探す。
        bool isUnity = environment.Name == UnityAnalysisEnvironment.EnvironmentName;
        EditorDataLookup? editor = isUnity
            ? UnityInstallation.Lookup(options.UnityEditorDataPath, options.UnityProjectPath)
            : null;

        // 解析と同じ手順で、使う Editor のデータフォルダーを決める (--unity-generate で書き出したものを使うことがある)。
        (string? editorData, bool generatedEditor) = isUnity ? SemanticsSetup.ResolveEditorData(options, settings) : (null, false);

        if (editor is not null)
        {
            WriteProject(builder, options);
            WriteEditor(builder, editor, editorData, generatedEditor);
            WriteGenerated(builder, options);
            WriteUnityCompiler(builder, settings);
        }
        else if (environment.ShaderEnvironment is Semantics.Environments.GlslEnvironment)
        {
            WriteGlsl(builder, settings.Configuration);
        }
        else if (environment.ShaderEnvironment is Semantics.Environments.GodotEnvironment godot)
        {
            WriteGodot(builder, settings.Configuration, godot, files);
        }
        else if (environment.ShaderEnvironment is not null)
        {
            bool isUnreal = environment.Name == Unreal.UnrealOptions.EnvironmentName;
            WriteHlsl(builder, settings.Configuration, defaultVersion: isUnreal ? 2018 : 2021, versionFromEngine: isUnreal && settings.Configuration.HlslVersion is null);

            if (isUnreal)
            {
                WriteUnreal(builder, settings);
            }
        }

        UnityPackageIncludeResolver? packages = editor is null
            ? null
            : SemanticsSetup.CreatePackageResolver(options, editorData);

        WriteSearchOrder(builder, options, settings, editorData, packages, isUnity);

        IIncludeResolver resolver = SemanticsSetup.CreateIncludeResolver(options, settings, editorData);
        ImmutableArray<IncludeLine> includes = ReadDirectIncludes(files);

        if (editor is not null)
        {
            WritePackages(builder, options, packages, includes);
        }

        WriteIncludes(builder, resolver, includes);
        WriteMacros(builder, settings);

        return builder.ToString();
    }

    /// <summary>解析対象を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="options">コマンドライン引数の解析結果。</param>
    /// <param name="environment">解析する環境。</param>
    /// <param name="files">見つかった解析対象のファイル。</param>
    /// <param name="missingPaths">存在しなかった解析対象のパス。</param>
    private static void WriteInputs(
        StringBuilder builder,
        CommandLineOptions options,
        IAnalysisEnvironment environment,
        ImmutableArray<string> files,
        ImmutableArray<string> missingPaths)
    {
        Section(builder, SR.EnvSectionInputs);

        if (options.InputPaths.IsEmpty)
        {
            Line(builder, SR.EnvInputsNotSpecified);
        }

        foreach (string path in options.InputPaths)
        {
            bool existsAsDirectory = Directory.Exists(path);
            bool existsAsFile = !existsAsDirectory && File.Exists(path);
            string kind = existsAsDirectory ? SR.EnvPathKindDirectory : existsAsFile ? SR.EnvPathKindFile : SR.EnvPathKindMissing;
            Line(builder, $"  {(!existsAsDirectory && !existsAsFile ? Warning : string.Empty)}{FullPath(path)} ({kind})");
        }

        Line(builder, SR.FormatEnvDiscoveredShaders(files.Length, string.Join(" / ", environment.DefaultExtensions)));

        if (!options.InputPaths.IsEmpty && files.IsEmpty && missingPaths.IsEmpty)
        {
            Line(builder, environment.Name == UnityAnalysisEnvironment.EnvironmentName
                ? SR.FormatEnvNoFilesToAnalyzeUnity(Warning)
                : SR.FormatEnvNoFilesToAnalyzeOther(Warning));
        }
    }

    /// <summary>設定ファイルと、それを反映した設定を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="options">コマンドライン引数の解析結果。</param>
    /// <param name="settings">設定ファイルを反映した実行時の設定。</param>
    /// <param name="environment">解析する環境。</param>
    private static void WriteConfiguration(
        StringBuilder builder,
        CommandLineOptions options,
        EffectiveSettings settings,
        IAnalysisEnvironment environment)
    {
        Section(builder, SR.FormatEnvSectionConfiguration(ShaderlynConfiguration.FileName));

        ShaderlynConfiguration configuration = settings.Configuration;

        if (options.NoConfig)
        {
            Line(builder, SR.EnvConfigDisabled);
        }
        else if (options.ConfigPath is { } explicitPath)
        {
            Line(builder, File.Exists(explicitPath)
                ? SR.FormatEnvConfigExplicit(FullPath(explicitPath))
                : SR.FormatEnvConfigExplicitMissing(Warning, FullPath(explicitPath)));
        }
        else
        {
            Line(builder, SR.FormatEnvConfigSearchStart(settings.ConfigurationSearchDirectory));
            Line(builder, configuration.FilePath is { } found
                ? SR.FormatEnvConfigFound(found)
                : SR.EnvConfigNotFound);
        }

        foreach (ConfigurationProblem problem in configuration.Problems)
        {
            Line(builder, SR.FormatEnvConfigProblemLine(Warning, problem.Line + 1, problem.Message));
        }

        string profileSource = options.Profile is not null
            ? SR.SourceCommandLine
            : configuration.Profile is not null ? SR.SourceConfiguration
            : settings.Profile != Shaderlyn.Unity.Profiles.RenderPipelineProfiles.Default.Name ? SR.SourceProjectManifest
            : SR.SourceDefault;

        string environmentSource = options.Environment is not null
            ? SR.SourceCommandLine
            : configuration.Environment is not null ? SR.SourceConfiguration : SR.SourceDefault;

        Line(builder, SR.FormatEnvEnvironmentLine(environment.DisplayName, environmentSource));

        // レンダーパイプラインのプロファイルは Unity の環境だけのもの。
        if (environment.Name == UnityAnalysisEnvironment.EnvironmentName)
        {
            Line(builder, SR.FormatEnvProfileLine(settings.Profile, profileSource));
        }

        foreach (string define in configuration.Defines)
        {
            Line(builder, SR.FormatEnvExtraDefineLine(define, SR.SourceConfiguration));
        }

        foreach (string define in options.Defines)
        {
            Line(builder, SR.FormatEnvExtraDefineLine(define, SR.SourceCommandLine));
        }

        DiagnosticSeverity minimum = settings.GetMinimumReportedSeverity(options.Format, options.MinSeverity);

        if (minimum > DiagnosticSeverity.Info)
        {
            string minimumSource = options.MinSeverity is not null ? SR.SourceCommandLine : SR.SourceConfiguration;
            Line(builder, SR.FormatEnvMinSeverityLine(options.Format.ToString().ToLowerInvariant(), minimum.ToString().ToLowerInvariant(), minimumSource));
        }

        if (!configuration.RuleSeverities.IsEmpty)
        {
            Line(builder, SR.FormatEnvRuleSeveritiesLine(string.Join(", ", configuration.RuleSeverities.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value.ToString().ToLowerInvariant()}"))));
        }

        if (!configuration.RuleSeverityPatterns.IsEmpty)
        {
            Line(builder, SR.FormatEnvRuleSeverityPatternsLine(string.Join(", ", configuration.RuleSeverityPatterns.Select(p => $"/{p.Pattern}/={p.Severity.ToString().ToLowerInvariant()}"))));
        }

        if (!configuration.RuleOptions.IsEmpty)
        {
            Line(builder, SR.FormatEnvRuleOptionsLine(string.Join(", ", configuration.RuleOptions.Keys.Order(StringComparer.Ordinal))));
        }
    }

    /// <summary>Unity プロジェクトを書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="options">コマンドライン引数の解析結果。</param>
    private static void WriteProject(StringBuilder builder, CommandLineOptions options)
    {
        Section(builder, SR.EnvSectionUnityProject);

        if (options.UnityProjectPath is not { } project)
        {
            Line(builder, SR.EnvUnityProjectNotSpecified);

            // 指定を推定では補わない (解析は明示を求める)。候補と、指定しないと何が読めないかを伝える。
            if (UnityInstallation.FindProjectAbove(options.InputPaths) is { } candidate)
            {
                Line(builder, SR.FormatEnvUnityProjectDetectedAbove(Warning, candidate));
                Line(builder, SR.FormatEnvUnityProjectHintLine1(candidate));
                Line(builder, SR.EnvUnityProjectHintLine2);
            }

            return;
        }

        Line(builder, $"  --unity-project: {FullPath(project)}");

        if (!Directory.Exists(project))
        {
            Line(builder, SR.FormatEnvDirectoryNotFound(Warning));
            return;
        }

        foreach (string part in (string[])["Assets", "Packages", Path.Combine("Library", "PackageCache"), Path.Combine("ProjectSettings", "ProjectVersion.txt")])
        {
            string path = Path.Combine(project, part);
            bool exists = Directory.Exists(path) || File.Exists(path);
            Line(builder, $"  {(exists ? string.Empty : Warning)}{part}: {(exists ? SR.EnvExists : SR.EnvMissing)}");
        }

        if (!Directory.Exists(Path.Combine(project, "Library", "PackageCache")))
        {
            Line(builder, SR.EnvPackageCacheHint);
        }
    }

    /// <summary>Unity がシェーダーをどのコンパイラでコンパイルするかの設定を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="settings">設定ファイルを反映した実行時の設定。</param>
    /// <remarks>パスごとの判定 (<c>#pragma use_dxc</c> など) は解析するときに決まるので、ここでは規則だけを書く。</remarks>
    private static void WriteUnityCompiler(StringBuilder builder, EffectiveSettings settings)
    {
        Section(builder, SR.EnvSectionShaderCompiler);

        UnityCompilerSettings compiler = SemanticsSetup.ResolveUnityCompilerSettings(settings);

        if (compiler.EditorVersion is { } version)
        {
            string band = UnityVersions.TryGetBand(version, out UnityVersionBand? found)
                ? UnityVersions.Describe(found.Value)
                : SR.EnvUnknownVersion;
            Line(builder, SR.FormatEnvUnityVersionKnown(version, band, compiler.EditorVersionSource));
        }
        else
        {
            Line(builder, SR.EnvUnityVersionUnknown);
        }

        Line(builder, SR.FormatEnvPlatforms(string.Join(", ", compiler.Platforms.Select(UnityPlatforms.GetName)), compiler.PlatformsSource));

        if (compiler.Platforms.Contains(UnityPlatform.Windows))
        {
            Line(builder, SR.FormatEnvGraphicsApis(string.Join(", ", compiler.GraphicsApis.Select(UnityGraphicsApis.GetName)), compiler.GraphicsApisSource));
        }

        foreach ((UnityPlatform platform, ImmutableArray<UnityGraphicsApi> apis) in compiler.PlatformGraphicsApis.OrderBy(p => p.Key))
        {
            Line(builder, SR.FormatEnvPlatformGraphicsApis(UnityPlatforms.GetName(platform), string.Join(", ", apis.Select(UnityGraphicsApis.GetName)), compiler.PlatformGraphicsApisSource.GetValueOrDefault(platform, SR.SourceDefault)));
        }

        UnityGraphicsSettings graphics = compiler.GraphicsSettings;
        Line(builder, SR.FormatEnvLightmapEncoding(string.Join(", ", compiler.Platforms.Select(p => $"{UnityPlatforms.GetName(p)}={graphics.LightmapEncodingOf(p)}"))));
        Line(builder, SR.FormatEnvNormalMapEncoding(string.Join(", ", compiler.Platforms.Select(p => $"{UnityPlatforms.GetName(p)}={(graphics.NormalMapEncodingOf(p) == UnityNormalMapEncoding.Xyz ? "XYZ" : "DXT5nm")}"))));
        Line(builder, compiler.DxcBackendApis.IsEmpty
            ? SR.FormatEnvBackendFxc(compiler.DxcBackendSource)
            : SR.FormatEnvBackendDxc(string.Join(", ", compiler.DxcBackendApis.Select(UnityGraphicsApis.GetName)), compiler.DxcBackendSource));
        Line(builder, compiler.DxcBackendApis.IsEmpty
            ? SR.EnvBackendFxcNote1
            : SR.EnvBackendDxcNote1);
        Line(builder, SR.EnvBackendNote2);
    }

    /// <summary>Unreal の仮想パスの割り当てと、生成される取り込みを書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="settings">設定ファイルを反映した実行時の設定。</param>
    private static void WriteUnreal(StringBuilder builder, EffectiveSettings settings)
    {
        Section(builder, "Unreal Engine");

        Unreal.UnrealOptions unreal = SemanticsSetup.CreateUnreal(settings);
        ImmutableDictionary<string, string> mappings = unreal.GetVirtualPathMappings();

        // 設定ファイルに書いていない場所は、解析するファイルから探す (UnrealLocator)。どう決めたかを出す。
        if (settings.UnrealLocations is { } found)
        {
            Line(builder, SR.FormatEnvUnrealAutoDetect(found.Description));
        }

        if (mappings.IsEmpty)
        {
            Line(builder, SR.FormatEnvUnrealNoVirtualPaths(Warning));
        }

        foreach ((string virtualPath, string directory) in mappings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            bool exists = Directory.Exists(directory);
            Line(builder, SR.FormatEnvUnrealVirtualPathMapping(exists ? string.Empty : Warning, virtualPath, directory, exists ? string.Empty : SR.EnvNotFoundSuffix));
        }

        Line(builder, SR.FormatEnvUnrealGeneratedIncludes(string.Join(", ", Unreal.UnrealOptions.GeneratedIncludePrefixes)));
        Line(builder, SR.FormatEnvUnrealPredefinedMacros(string.Join(", ", Unreal.UnrealOptions.DefaultPredefinedMacros.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"))));

        if (unreal.FollowEngineLanguageVersion && unreal.Compiler == Hlsl.Parsing.HlslCompiler.Dxc)
        {
            string decided = unreal.EngineHlsl2021Default switch
            {
                null => SR.FormatEnvUnrealHlslVersionFallback((int)unreal.LanguageVersion),
                1 => SR.EnvUnrealHlslVersionGlobal2021,
                2 => SR.EnvUnrealHlslVersionAll2021,
                _ => SR.EnvUnrealHlslVersionAll2018,
            };

            Line(builder, SR.FormatEnvUnrealLanguageVersion(decided, unreal.ShaderPlatform));
        }
    }

    /// <summary>汎用の HLSL 環境の設定 (言語のバージョン・構成を切り替えるシンボル・コンパイル単位) を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="configuration">設定ファイルの内容。</param>
    /// <param name="defaultVersion">指定が無いときの言語のバージョン。</param>
    /// <param name="versionFromEngine">言語のバージョンを Unreal Engine の設定から決めるか (Unreal の節に書く)。</param>
    private static void WriteHlsl(StringBuilder builder, ShaderlynConfiguration configuration, int defaultVersion, bool versionFromEngine = false)
    {
        Section(builder, "HLSL");

        bool fxc = configuration.HlslCompiler == "fxc";
        Line(builder, SR.FormatEnvHlslCompiler(fxc ? "FXC" : "DXC", configuration.HlslCompiler is null ? SR.EnvDefaultSuffix : string.Empty));
        Line(builder, fxc
            ? SR.EnvHlslVersionNoneForFxc
            : versionFromEngine
                ? SR.EnvHlslVersionFollowsUnreal
                : SR.FormatEnvHlslVersionValue(configuration.HlslVersion ?? defaultVersion, configuration.HlslVersion is null ? SR.EnvDefaultSuffix : string.Empty));
        Line(builder, SR.FormatEnvHlsl16BitLine(configuration.HlslEnable16BitTypes == true ? SR.EnvHlsl16BitEnabled : SR.EnvHlsl16BitDisabled));
        WriteSymbols(builder, configuration);

        if (configuration.Units.IsEmpty)
        {
            Line(builder, SR.EnvCompilationUnitsNone);
            return;
        }

        Line(builder, SR.EnvCompilationUnitsHeader);

        foreach (ConfiguredUnit unit in configuration.Units)
        {
            Line(builder, $"    {unit.Files}: entry {unit.Entry ?? SR.EnvNone}, target {unit.Target ?? SR.EnvNone}"
                          + (unit.Symbols is { } used ? $", symbols [{string.Join(", ", used)}]" : string.Empty));
        }
    }

    /// <summary>GLSL の環境の設定を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="configuration">設定ファイルの内容。</param>
    private static void WriteGlsl(StringBuilder builder, ShaderlynConfiguration configuration)
    {
        Section(builder, "GLSL");
        Line(builder, SR.EnvGlslStage);
        Line(builder, SR.EnvGlslVersion);
        WriteSymbols(builder, configuration);
    }

    /// <summary>Godot の環境の設定 (プロジェクトのフォルダーとレンダラー) を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="configuration">設定ファイルの内容。</param>
    /// <param name="environment">Godot の環境。</param>
    /// <param name="files">解析対象のファイル。プロジェクトは最初のファイルから探す。</param>
    private static void WriteGodot(StringBuilder builder, ShaderlynConfiguration configuration, Semantics.Environments.GodotEnvironment environment, ImmutableArray<string> files)
    {
        Section(builder, "Godot");
        Line(builder, SR.EnvGodotShaderType);

        string? first = files.IsDefaultOrEmpty ? null : files[0];
        string? root = configuration.GodotProjectPath ?? Godot.GodotProject.FindRoot(first);
        string rootSource = configuration.GodotProjectPath is not null ? "godot: project" : root is not null ? SR.EnvGodotRootFoundAbove : SR.EnvGodotRootNotFound;
        Line(builder, SR.FormatEnvGodotProjectLine(root ?? SR.EnvNone, rootSource));

        string rendererSource = configuration.GodotRenderer is not null
            ? "godot: renderer"
            : root is not null && Godot.GodotProject.ReadRenderer(root) is not null
                ? SR.EnvGodotRendererFromProject
                : SR.SourceDefault;
        Line(builder, SR.FormatEnvGodotRendererLine(Godot.GodotRenderers.DisplayName(environment.ResolveRenderer(first)), rendererSource));
        WriteSymbols(builder, configuration);
    }

    /// <summary>構成を切り替えるシンボル (<c>symbols:</c>) を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="configuration">設定ファイルの内容。</param>
    private static void WriteSymbols(StringBuilder builder, ShaderlynConfiguration configuration)
    {
        string symbols = string.Join(
            ", ",
            configuration.Symbols.Select(s => s.Values.IsEmpty ? s.Name : $"{s.Name} ∈ {{{string.Join(", ", s.Values)}}}")
                .Concat(configuration.SymbolGroups.Select(g => $"{(g.RequiresOne ? "one-of" : "at-most-one")} [{string.Join(", ", g.Symbols)}]")));
        Line(builder, SR.FormatEnvSymbolsLine(symbols.Length == 0 ? SR.EnvNone : symbols));
    }

    /// <summary>Unity Editor を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="editor">インストール済みの Editor を探した結果。</param>
    /// <param name="editorData">解析で使うデータフォルダー。</param>
    /// <param name="generated">使うのが <c>--unity-generate</c> で書き出したものか。</param>
    private static void WriteEditor(StringBuilder builder, EditorDataLookup editor, string? editorData, bool generated)
    {
        Section(builder, "Unity Editor");

        if (generated)
        {
            Line(builder, SR.FormatEnvEditorDataDirectory(editorData));
            Line(builder, SR.EnvEditorSourceGenerated);
            Line(builder, SR.FormatEnvEditorHubRoots(editor.HubRoots.IsEmpty ? SR.EnvNone : string.Join(", ", editor.HubRoots)));
            Line(builder, SR.FormatEnvEditorInstalledVersions(editor.InstalledVersions.IsEmpty ? SR.EnvNone : string.Join(", ", editor.InstalledVersions)));
            return;
        }

        string source = editor.Source switch
        {
            EditorDataSource.Explicit => SR.EnvEditorSourceExplicit,
            EditorDataSource.ProjectVersion => SR.FormatEnvEditorSourceProjectVersion(editor.ProjectVersion),
            EditorDataSource.NewestInstalledInsteadOfProject => editor.ProjectVersion is { } wanted
                ? SR.FormatEnvEditorSourceFallbackWithVersion(Warning, wanted)
                : SR.FormatEnvEditorSourceFallbackUnknown(Warning),
            EditorDataSource.NewestInstalled => SR.EnvEditorSourceNewestInstalled,
            _ => SR.FormatEnvEditorSourceNotFound(Warning),
        };

        Line(builder, SR.FormatEnvEditorDataDirectory(editor.DataPath ?? SR.EnvNone));
        Line(builder, SR.FormatEnvEditorSourceLine(source));

        if (editor.DataPath is { } data)
        {
            bool hasIncludes = Directory.Exists(UnityInstallation.GetCgIncludesDirectory(data));
            Line(builder, $"  {(hasIncludes ? string.Empty : Warning)}CGIncludes: {(hasIncludes ? SR.EnvExists : SR.EnvCgIncludesMissing)}");
        }

        Line(builder, SR.FormatEnvEditorHubRoots(editor.HubRoots.IsEmpty ? SR.EnvNone : string.Join(", ", editor.HubRoots)));
        Line(builder, SR.FormatEnvEditorInstalledVersions(editor.InstalledVersions.IsEmpty ? SR.EnvNone : string.Join(", ", editor.InstalledVersions)));
    }

    /// <summary><c>--unity-generate</c> で書き出したフォルダー (<c>unity: generated</c>) を書き出す。指定が無ければ何も書かない。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="options">コマンドライン引数の解析結果。</param>
    private static void WriteGenerated(StringBuilder builder, CommandLineOptions options)
    {
        if (options.UnityGeneratedDirectory is not { } generated)
        {
            return;
        }

        string full = Path.GetFullPath(generated);
        bool exists = File.Exists(Path.Combine(full, UnityIncludeGeneration.RecordFileName));

        Section(builder, SR.EnvSectionUnityGenerated);
        Line(builder, SR.FormatEnvUnityGeneratedDirectoryLine(exists ? string.Empty : Warning, full, exists ? string.Empty : SR.EnvUnityGeneratedMissingSuffix));

        if (exists)
        {
            Line(builder, SR.EnvUnityGeneratedUsageNote);
        }
    }

    /// <summary><c>#include</c> を探す順序を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="options">コマンドライン引数の解析結果。</param>
    /// <param name="settings">設定ファイルを反映した実行時の設定。</param>
    /// <param name="editorData">Editor のデータフォルダー。</param>
    /// <param name="packages">パッケージの解決器。</param>
    /// <param name="isUnity">Unity の環境かどうか。Packages/ の行は Unity の環境でだけ出す。</param>
    private static void WriteSearchOrder(
        StringBuilder builder,
        CommandLineOptions options,
        EffectiveSettings settings,
        string? editorData,
        UnityPackageIncludeResolver? packages,
        bool isUnity)
    {
        Section(builder, SR.EnvSectionIncludeSearchOrder);

        int index = 1;
        Line(builder, SR.FormatEnvIncludeOrderRelativeToCurrent(index++));

        foreach (string path in SemanticsSetup.GetIncludeSearchPaths(options, settings, editorData))
        {
            bool exists = Directory.Exists(path);
            Line(builder, $"  {index++}. {(exists ? string.Empty : Warning)}{FullPath(path)}{(exists ? string.Empty : SR.EnvNotFoundSuffix)}");
        }

        if (!isUnity)
        {
            return;
        }

        Line(builder, packages is null
            ? SR.FormatEnvIncludeOrderPackagesUnavailable(index++, Warning)
            : SR.FormatEnvIncludeOrderPackagesFrom(index++, string.Join(", ", packages.PackageRoots.Select(FullPath))));

        // Unity は、ヘッダの中の取り込みをヘッダから引けなければ、シェーダーから引き直す。
        Line(builder, SR.FormatEnvIncludeOrderRelativeToShader(index));
    }

    /// <summary>パッケージの解決先を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="options">コマンドライン引数の解析結果。</param>
    /// <param name="packages">パッケージの解決器。</param>
    /// <param name="includes">解析対象に直接書かれた <c>#include</c>。</param>
    /// <remarks>プロジェクトの <c>Packages/manifest.json</c> の依存と、解析対象が <c>Packages/</c> で参照しているパッケージを並べる。</remarks>
    private static void WritePackages(
        StringBuilder builder,
        CommandLineOptions options,
        UnityPackageIncludeResolver? packages,
        ImmutableArray<IncludeLine> includes)
    {
        Section(builder, SR.EnvSectionPackages);

        SortedSet<string> referenced = new(
            includes.Select(i => PackageNameOf(i.Path)).OfType<string>(),
            StringComparer.Ordinal);

        SortedSet<string> fromManifest = options.UnityProjectPath is { } project
            ? ReadManifestDependencies(Path.Combine(project, "Packages", "manifest.json"))
            : new SortedSet<string>(StringComparer.Ordinal);

        if (referenced.Count == 0 && fromManifest.Count == 0)
        {
            Line(builder, SR.EnvPackagesNoneReferenced);
            return;
        }

        foreach (string name in referenced.Union(fromManifest).Order(StringComparer.Ordinal))
        {
            string? found = packages?.FindPackage(name);
            string origin = referenced.Contains(name) ? SR.EnvPackageOriginReferenced : "manifest.json";

            // 参照しているのに見つからないものだけを問題として示す。manifest.json にはヘッダを持たないパッケージも並ぶ。
            string mark = found is null && referenced.Contains(name) ? Warning : string.Empty;

            Line(builder, found is null
                ? SR.FormatEnvPackageNotFound(mark, name, origin)
                : SR.FormatEnvPackageFound(name, FullPath(found), DescribePackageRoot(found), origin));
        }
    }

    /// <summary>パッケージがどの置き場所にあったかを表す。</summary>
    /// <param name="packageDirectory">パッケージのフォルダー。</param>
    /// <returns>置き場所の説明。</returns>
    private static string DescribePackageRoot(string packageDirectory)
    {
        string? root = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(packageDirectory)));

        return root switch
        {
            "PackageCache" => "Library/PackageCache",
            "Packages" => SR.EnvPackageRootEmbedded,
            "BuiltInPackages" => SR.EnvPackageRootBuiltIn,
            _ => root ?? "?",
        };
    }

    /// <summary>解析対象に直接書かれた <c>#include</c> の解決結果を書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="resolver">解析と同じ解決器。</param>
    /// <param name="includes">解析対象に直接書かれた <c>#include</c>。</param>
    private static void WriteIncludes(StringBuilder builder, IIncludeResolver resolver, ImmutableArray<IncludeLine> includes)
    {
        Section(builder, SR.EnvSectionIncludes);

        if (includes.IsEmpty)
        {
            Line(builder, SR.EnvIncludesNone);
            return;
        }

        List<IncludeLine> unresolved = [.. includes.Where(i => !resolver.TryResolve(i.Path, i.FilePath, out _))];

        Line(builder, SR.FormatEnvIncludesResolvedCount(includes.Length - unresolved.Count, includes.Length));

        foreach (IncludeLine include in unresolved.Take(MaxListedUnresolved))
        {
            Line(builder, $"  {Warning}{include.FilePath}({include.Line}): \"{include.Path}\"");
        }

        if (unresolved.Count > MaxListedUnresolved)
        {
            Line(builder, SR.FormatEnvIncludesMoreUnresolved(unresolved.Count - MaxListedUnresolved));
        }
    }

    /// <summary>展開に使う定義済みマクロを書き出す。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="settings">設定ファイルを反映した実行時の設定。</param>
    private static void WriteMacros(StringBuilder builder, EffectiveSettings settings)
    {
        Section(builder, SR.EnvSectionPredefinedMacros);

        ImmutableDictionary<string, string> macros = SemanticsSetup.BuildPredefinedMacros(settings.Environment, settings.Defines);

        foreach ((string name, string value) in macros.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            Line(builder, $"  {name}={value}");
        }
    }

    /// <summary>解析対象に直接書かれた <c>#include</c> 1 行。</summary>
    /// <param name="FilePath">書かれたファイル。</param>
    /// <param name="Line">行番号 (1 始まり)。</param>
    /// <param name="Path">書かれたパス。</param>
    private readonly record struct IncludeLine(string FilePath, int Line, string Path);

    /// <summary>解析対象に直接書かれた <c>#include</c> を集める。</summary>
    /// <param name="files">解析対象のファイル。</param>
    /// <returns>集めた行。</returns>
    /// <remarks>展開はしない。環境が揃っているかを見るためのものなので、条件で外れる行も数える。</remarks>
    private static ImmutableArray<IncludeLine> ReadDirectIncludes(ImmutableArray<string> files)
    {
        ImmutableArray<IncludeLine>.Builder lines = ImmutableArray.CreateBuilder<IncludeLine>();

        foreach (string file in files)
        {
            string[] content;
            try
            {
                content = File.ReadAllLines(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            for (int i = 0; i < content.Length; i++)
            {
                if (IncludePattern().Match(content[i]) is { Success: true } match)
                {
                    lines.Add(new IncludeLine(Path.GetFullPath(file), i + 1, match.Groups["path"].Value));
                }
            }
        }

        return lines.ToImmutable();
    }

    /// <summary><c>Packages/&lt;名前&gt;/...</c> の形のパスからパッケージ名を取り出す。</summary>
    /// <param name="path">書かれたパス。</param>
    /// <returns>パッケージ名。その形でなければ <see langword="null"/>。</returns>
    private static string? PackageNameOf(string path)
    {
        string normalized = path.Replace('\\', '/');

        if (!normalized.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        int end = normalized.IndexOf('/', "Packages/".Length);
        return end > "Packages/".Length ? normalized["Packages/".Length..end] : null;
    }

    /// <summary><c>Packages/manifest.json</c> の依存を読む。</summary>
    /// <param name="manifestPath">ファイルのパス。</param>
    /// <returns>パッケージ名。読めなければ空。</returns>
    private static SortedSet<string> ReadManifestDependencies(string manifestPath)
    {
        SortedSet<string> names = new(StringComparer.Ordinal);

        try
        {
            if (!File.Exists(manifestPath))
            {
                return names;
            }

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));

            if (document.RootElement.TryGetProperty("dependencies", out JsonElement dependencies)
                && dependencies.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty dependency in dependencies.EnumerateObject())
                {
                    names.Add(dependency.Name);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // 読めない manifest.json は、並べないだけにする。解決は解決器が行う。
        }

        return names;
    }

    /// <summary>絶対パスにする。できなければそのまま返す。</summary>
    /// <returns>絶対パス。</returns>
    private static string FullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return path;
        }
    }

    /// <summary>見出しを書く。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="title">見出し。</param>
    private static void Section(StringBuilder builder, string title)
    {
        builder.AppendLine();
        Line(builder, $"■ {title}");
    }

    /// <summary>1 行書く。</summary>
    /// <param name="builder">書き出し先。</param>
    /// <param name="text">内容。</param>
    private static void Line(StringBuilder builder, string text)
        => builder.Append(CultureInfo.InvariantCulture, $"{text}").AppendLine();

    /// <summary><c>#include</c> と <c>#include_with_pragmas</c> の行。</summary>
    /// <returns>正規表現。</returns>
    [GeneratedRegex("""^\s*#\s*include(?:_with_pragmas)?\s*[<"](?<path>[^">]+)[">]""")]
    private static partial Regex IncludePattern();
}
