using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Shaderlyn.Localization.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class ResxLocalizationGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor MissingTranslation = new(
        id: "SHLOC001",
        title: "Missing localized string entry",
        messageFormat: "Resource key '{0}' in '{1}' is missing its counterpart in '{2}'",
        category: "Localization",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor PlaceholderMismatch = new(
        id: "SHLOC002",
        title: "Mismatched format placeholders between locales",
        messageFormat: "Resource key '{0}' has {1} format placeholder(s) in '{2}' but {3} in '{4}'",
        category: "Localization",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidKeyName = new(
        id: "SHLOC003",
        title: "Invalid resource key identifier",
        messageFormat: "Resource key '{0}' in '{1}' is not a valid C# identifier",
        category: "Localization",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor DuplicateKeyName = new(
        id: "SHLOC004",
        title: "Duplicate resource key across resx files",
        messageFormat: "Resource key '{0}' is defined in multiple resource files",
        category: "Localization",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidResxXml = new(
        id: "SHLOC005",
        title: "Failed to parse resx file",
        messageFormat: "Failed to parse '{0}': {1}",
        category: "Localization",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValueProvider<string?> rootNamespace = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) =>
                provider.GlobalOptions.TryGetValue("build_property.RootNamespace", out string? ns) && !string.IsNullOrWhiteSpace(ns)
                    ? ns
                    : null);

        IncrementalValueProvider<string> assemblyName = context.CompilationProvider
            .Select(static (compilation, _) => compilation.AssemblyName ?? "Shaderlyn");

        IncrementalValueProvider<ImmutableArray<ResxDocument>> resxFiles = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => ParseResx(file, ct))
            .Collect();

        var combined = resxFiles.Combine(rootNamespace.Combine(assemblyName));

        context.RegisterSourceOutput(combined, static (spc, input) =>
        {
            ImmutableArray<ResxDocument> files = input.Left;
            if (files.IsEmpty)
            {
                return;
            }

            string targetNamespace = input.Right.Left ?? input.Right.Right;
            GenerateAll(spc, files, targetNamespace);
        });
    }

    private static void GenerateAll(
        SourceProductionContext context,
        ImmutableArray<ResxDocument> files,
        string targetNamespace)
    {
        foreach (ResxDocument doc in files)
        {
            if (doc.ParseError is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidResxXml, Location.None, doc.FileName, doc.ParseError));
            }
        }

        // Group into (BaseName -> (defaultResx, enResx))
        // Examples:
        //   Strings.resx + Strings.en.resx -> BaseName = "Strings"
        //   Strings.Hlsl.resx + Strings.Hlsl.en.resx -> BaseName = "Strings.Hlsl"
        var groups = new SortedDictionary<string, (ResxDocument? Default, ResxDocument? English)>(StringComparer.OrdinalIgnoreCase);

        foreach (ResxDocument doc in files)
        {
            if (doc.ParseError is not null)
            {
                continue;
            }

            bool isEnglish = doc.FileName.EndsWith(".en.resx", StringComparison.OrdinalIgnoreCase);
            string baseName = isEnglish
                ? doc.FileName.Substring(0, doc.FileName.Length - ".en.resx".Length)
                : doc.FileName.Substring(0, doc.FileName.Length - ".resx".Length);

            groups.TryGetValue(baseName, out var pair);
            groups[baseName] = isEnglish ? (pair.Default, doc) : (doc, pair.English);
        }

        var globalKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (KeyValuePair<string, (ResxDocument? Default, ResxDocument? English)> kv in groups)
        {
            string baseName = kv.Key;
            ResxDocument? jaDoc = kv.Value.Default;
            ResxDocument? enDoc = kv.Value.English;

            if (jaDoc is null && enDoc is null)
            {
                continue;
            }

            if (jaDoc is null)
            {
                foreach (KeyValuePair<string, string> entry in enDoc!.Entries)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MissingTranslation, Location.None, entry.Key, enDoc.FileName, baseName + ".resx"));
                }
                continue;
            }

            if (enDoc is null)
            {
                foreach (KeyValuePair<string, string> entry in jaDoc.Entries)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MissingTranslation, Location.None, entry.Key, jaDoc.FileName, baseName + ".en.resx"));
                }
                continue;
            }

            foreach (KeyValuePair<string, string> entry in enDoc.Entries)
            {
                if (!jaDoc.Entries.ContainsKey(entry.Key))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MissingTranslation, Location.None, entry.Key, enDoc.FileName, jaDoc.FileName));
                }
            }

            StringBuilder sb = new();
            sb.AppendLine("// <auto-generated/>");
            sb.AppendLine("#nullable enable");
            sb.AppendLine();
            sb.Append("namespace ").Append(targetNamespace).AppendLine(";");
            sb.AppendLine();
            sb.AppendLine("internal static partial class SR");
            sb.AppendLine("{");

            foreach (KeyValuePair<string, string> entry in jaDoc.Entries.OrderBy(static e => e.Key, StringComparer.Ordinal))
            {
                string key = entry.Key;
                string jaValue = entry.Value;

                if (!SyntaxFacts.IsValidIdentifier(key))
                {
                    context.ReportDiagnostic(Diagnostic.Create(InvalidKeyName, Location.None, key, jaDoc.FileName));
                    continue;
                }

                if (!globalKeys.Add(key))
                {
                    context.ReportDiagnostic(Diagnostic.Create(DuplicateKeyName, Location.None, key));
                    continue;
                }

                if (!enDoc.Entries.TryGetValue(key, out string? enValue))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        MissingTranslation, Location.None, key, jaDoc.FileName, enDoc.FileName));
                    enValue = jaValue;
                }
                else
                {
                    int jaArgs = CountPlaceholders(jaValue);
                    int enArgs = CountPlaceholders(enValue);
                    if (jaArgs != enArgs)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            PlaceholderMismatch, Location.None, key, jaArgs, jaDoc.FileName, enArgs, enDoc.FileName));
                    }
                }

                string jaLiteral = SymbolDisplay.FormatLiteral(jaValue, quote: true);
                string enLiteral = SymbolDisplay.FormatLiteral(enValue, quote: true);

                sb.Append("    internal static string ").Append(key).AppendLine(" =>");
                sb.AppendLine("        global::Shaderlyn.Core.Localization.ShaderlynLocalization.CurrentLanguage == global::Shaderlyn.Core.Localization.ShaderlynLanguage.English");
                sb.Append("            ? ").AppendLine(enLiteral);
                sb.Append("            : ").Append(jaLiteral).AppendLine(";");

                int placeholderCount = CountPlaceholders(jaValue);
                if (placeholderCount > 0)
                {
                    sb.Append("    internal static string Format").Append(key).Append('(');
                    for (int i = 0; i < placeholderCount; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(", ");
                        }
                        sb.Append("object? arg").Append(i);
                    }
                    sb.AppendLine(") =>");
                    sb.Append("        string.Format(global::System.Globalization.CultureInfo.InvariantCulture, ")
                        .Append(key);
                    for (int i = 0; i < placeholderCount; i++)
                    {
                        sb.Append(", arg").Append(i);
                    }
                    sb.AppendLine(");");
                }
            }

            sb.AppendLine("}");

            string hintName = baseName.Equals("Strings", StringComparison.OrdinalIgnoreCase)
                ? "SR.g.cs"
                : $"SR.{baseName.Replace("Strings.", string.Empty)}.g.cs";
            context.AddSource(hintName, sb.ToString());
        }
    }

    private static ResxDocument ParseResx(AdditionalText file, System.Threading.CancellationToken cancellationToken)
    {
        string fileName = Path.GetFileName(file.Path);
        string? text = file.GetText(cancellationToken)?.ToString();
        if (text is null)
        {
            return new ResxDocument(fileName, ImmutableDictionary<string, string>.Empty, "Could not read file text.");
        }

        try
        {
            XDocument doc = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
            var builder = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
            if (doc.Root is not null)
            {
                foreach (XElement data in doc.Root.Elements("data"))
                {
                    string? name = data.Attribute("name")?.Value;
                    XElement? valueElement = data.Element("value");
                    if (!string.IsNullOrEmpty(name) && valueElement is not null)
                    {
                        // Normalize CRLF inside XML text to LF for deterministic cross-OS output.
                        string normalized = valueElement.Value.Replace("\r\n", "\n");
                        builder[name!] = normalized;
                    }
                }
            }

            return new ResxDocument(fileName, builder.ToImmutable(), null);
        }
        catch (Exception ex)
        {
            return new ResxDocument(fileName, ImmutableDictionary<string, string>.Empty, ex.Message);
        }
    }

    private static int CountPlaceholders(string format)
    {
        int required = 0;
        for (int i = 0; i < format.Length; i++)
        {
            if (format[i] != '{')
            {
                continue;
            }

            if (i + 1 < format.Length && format[i + 1] == '{')
            {
                i++;
                continue;
            }

            int digits = i + 1;
            int index = 0;
            while (digits < format.Length && format[digits] >= '0' && format[digits] <= '9')
            {
                index = (index * 10) + (format[digits] - '0');
                digits++;
            }

            if (digits == i + 1)
            {
                continue;
            }

            // Ensure followed by '}' or format/alignment specifier ':' / ','
            if (digits < format.Length && (format[digits] == '}' || format[digits] == ':' || format[digits] == ','))
            {
                if (index + 1 > required)
                {
                    required = index + 1;
                }
                i = digits - 1;
            }
        }

        return required;
    }

    private sealed class ResxDocument
    {
        public ResxDocument(string fileName, ImmutableDictionary<string, string> entries, string? parseError)
        {
            FileName = fileName;
            Entries = entries;
            ParseError = parseError;
        }

        public string FileName { get; }
        public ImmutableDictionary<string, string> Entries { get; }
        public string? ParseError { get; }
    }
}
