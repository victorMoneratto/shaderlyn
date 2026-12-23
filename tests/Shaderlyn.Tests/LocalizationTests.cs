using System.Text.RegularExpressions;
using Shaderlyn.Cli;
using Shaderlyn.Core.Diagnostics;
using Shaderlyn.Core.Localization;

namespace Shaderlyn.Tests;

/// <summary>
/// 日本語・英語のローカライズ基盤 (ShaderlynLocalization、DiagnosticDescriptor、CLI、LSP) の検証。
/// </summary>
public sealed partial class LocalizationTests
{
    [GeneratedRegex(@"[\u3040-\u30FF\u4E00-\u9FFF]")]
    private static partial Regex JapaneseCharacter();

    [Theory]
    [InlineData("ja", ShaderlynLanguage.Japanese)]
    [InlineData("ja-JP", ShaderlynLanguage.Japanese)]
    [InlineData("ja_JP.UTF-8", ShaderlynLanguage.Japanese)]
    [InlineData("japanese", ShaderlynLanguage.Japanese)]
    [InlineData("en", ShaderlynLanguage.English)]
    [InlineData("en-US", ShaderlynLanguage.English)]
    [InlineData("en_GB.UTF-8", ShaderlynLanguage.English)]
    [InlineData("ENGLISH", ShaderlynLanguage.English)]
    public void 言語タグを正しく解釈できる(string input, ShaderlynLanguage expected)
    {
        Assert.True(ShaderlynLocalization.TryParseLanguage(input, out ShaderlynLanguage actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("fr")]
    [InlineData("de-DE")]
    public void 未対応の言語タグは失敗する(string? input)
    {
        Assert.False(ShaderlynLocalization.TryParseLanguage(input, out _));
    }

    [Fact]
    public async Task 非同期コンテキストごとに言語が独立する()
    {
        Task<ShaderlynLanguage> enTask = Task.Run(async () =>
        {
            using IDisposable _ = ShaderlynLocalization.Use(ShaderlynLanguage.English);
            await Task.Delay(15);
            return ShaderlynLocalization.CurrentLanguage;
        });

        Task<ShaderlynLanguage> jaTask = Task.Run(async () =>
        {
            using IDisposable _ = ShaderlynLocalization.Use(ShaderlynLanguage.Japanese);
            await Task.Delay(15);
            return ShaderlynLocalization.CurrentLanguage;
        });

        ShaderlynLanguage[] results = await Task.WhenAll(enTask, jaTask);
        Assert.Equal(ShaderlynLanguage.English, results[0]);
        Assert.Equal(ShaderlynLanguage.Japanese, results[1]);
        Assert.Equal(ShaderlynLanguage.Japanese, ShaderlynLocalization.CurrentLanguage);
    }

    [Fact]
    public void すべての組み込みルールが英語モードで英語の文言と英語のヘルプリンクを返す()
    {
        List<string> problems = [];

        using (ShaderlynLocalization.Use(ShaderlynLanguage.English))
        {
            foreach (DiagnosticDescriptor descriptor in RuleCatalog.GetAllRules(BuiltInAnalyzers.All))
            {
                if (JapaneseCharacter().IsMatch(descriptor.Title))
                {
                    problems.Add($"{descriptor.Id} Title still contains Japanese: {descriptor.Title}");
                }

                if (JapaneseCharacter().IsMatch(descriptor.MessageFormat))
                {
                    problems.Add($"{descriptor.Id} MessageFormat still contains Japanese: {descriptor.MessageFormat}");
                }

                if (descriptor.Description is not null && JapaneseCharacter().IsMatch(descriptor.Description))
                {
                    problems.Add($"{descriptor.Id} Description still contains Japanese: {descriptor.Description}");
                }

                if (descriptor.HelpLinkUri is not null
                    && !descriptor.HelpLinkUri.EndsWith($"/docs/en/rules/{descriptor.Id}.md", StringComparison.Ordinal))
                {
                    problems.Add($"{descriptor.Id} HelpLinkUri did not switch to docs/en/rules: {descriptor.HelpLinkUri}");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public async Task CLIのlang_enでヘルプとルール一覧が英語で出力される()
    {
        using StringWriter helpOut = new();
        using StringWriter helpErr = new();
        ExitCode helpExit = await Cli.Program.RunAsync(["--lang", "en", "--help"], BuiltInAnalyzers.All, helpOut, helpErr);

        Assert.Equal(ExitCode.Success, helpExit);
        string helpText = helpOut.ToString();
        Assert.Contains("--lang", helpText, StringComparison.Ordinal);
        Assert.False(JapaneseCharacter().IsMatch(helpText), $"English --help contained Japanese:{Environment.NewLine}{helpText}");

        using StringWriter rulesOut = new();
        using StringWriter rulesErr = new();
        ExitCode rulesExit = await Cli.Program.RunAsync(["--lang", "en", "--list-rules"], BuiltInAnalyzers.All, rulesOut, rulesErr);

        Assert.Equal(ExitCode.Success, rulesExit);
        string rulesText = rulesOut.ToString();
        Assert.Contains("SL1001", rulesText, StringComparison.Ordinal);
        Assert.False(JapaneseCharacter().IsMatch(rulesText), $"English --list-rules contained Japanese:{Environment.NewLine}{rulesText}");
    }

    [Fact]
    public async Task CLIのlang_enで診断メッセージが英語で出力される()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"shaderlyn-loc-cli-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string shaderPath = Path.Combine(tempDir, "TypoTag.shader");
            await File.WriteAllTextAsync(shaderPath, """
                Shader "Custom/TypoTag"
                {
                    SubShader
                    {
                        Tags { "RenderTyp" = "Opaque" }
                        Pass { }
                    }
                }
                """);

            using StringWriter output = new();
            using StringWriter error = new();
            ExitCode exit = await Cli.Program.RunAsync(
                ["--lang", "en", "--no-config", shaderPath],
                BuiltInAnalyzers.All,
                output,
                error);

            Assert.Equal(ExitCode.DiagnosticsFound, exit);
            string text = output.ToString();
            Assert.Contains("SL1010", text, StringComparison.Ordinal);
            Assert.Contains("RenderType", text, StringComparison.Ordinal);
            Assert.False(JapaneseCharacter().IsMatch(text), $"English CLI diagnostic contained Japanese:{Environment.NewLine}{text}");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task LSPのlocale_enでホバーと診断が英語で返る()
    {
        const string shader = """
            Shader "Custom/LocTest"
            {
                Properties
                {
                    _Color ("Color", Color) = (1, 1, 1, 1)
                }
                SubShader
                {
                    Tags { "RenderTyp" = "Opaque" }
                    Pass { }
                }
            }
            """;

        string tempDir = Path.Combine(Path.GetTempPath(), $"shaderlyn-loc-lsp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string uri = LanguageServer.DocumentUri.FromFilePath(Path.Combine(tempDir, "LocTest.shader"));
            await using LanguageServerHarness harness = new(uri);
            await harness.InitializeAsync(new { locale = "en" }, tempDir);
            await harness.OpenAsync(shader);
            System.Text.Json.JsonElement diagnostics = await harness.ReceiveDiagnosticsForAsync("SL1010");

            System.Text.Json.JsonElement sl1010 = diagnostics.EnumerateArray()
                .Single(d => d.GetProperty("code").GetString() == "SL1010");
            string message = sl1010.GetProperty("message").GetString()!;
            Assert.Contains("RenderType", message, StringComparison.Ordinal);
            Assert.False(JapaneseCharacter().IsMatch(message), $"English LSP diagnostic contained Japanese: {message}");

            System.Text.Json.JsonElement actions = await harness.RequestCodeActionsAsync(sl1010);
            Assert.NotEmpty(actions.EnumerateArray());
            foreach (System.Text.Json.JsonElement action in actions.EnumerateArray())
            {
                string title = action.GetProperty("title").GetString()!;
                Assert.False(JapaneseCharacter().IsMatch(title), $"English LSP code action contained Japanese: {title}");
            }

            string hover = await harness.HoverAsync(shader, "Properties");
            Assert.Contains("Properties", hover, StringComparison.Ordinal);
            Assert.False(JapaneseCharacter().IsMatch(hover), $"English LSP hover contained Japanese: {hover}");
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
