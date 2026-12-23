//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NosCore.TranslationGenerator;

// Turns Resource/Translations/<language>.json into LocalizedResources.Languages, and refuses to build
// when a file names an unknown key, a key English lacks, a placeholder English doesn't have, or
// text that was saved as UTF-8 after being read in a Windows code page.
[Generator]
public class TranslationGenerator : IIncrementalGenerator
{
    private const string EnglishLanguage = "en";
    private const string FolderName = "Translations";
    private const string EnumNamespace = "NosCore.Data.Enumerations.I18N.";

    private static readonly string[] KeyEnums = ["LanguageKey", "LogLanguageKey"];

    private static readonly Regex Placeholder = new(@"(?<!\{)\{[^{}]+\}(?!\})", RegexOptions.Compiled);

    // A lead byte of a two- or three-byte UTF-8 letter shown in Windows-1252, then a continuation byte
    // shown the same way: "Ã©" for "é", "â€" for the start of a typographic quote. Continuations that
    // show as letters (š, ž, œ...) are left out: Czech and Polish put them after an accented vowel.
    private static readonly Regex DoubleEncoded = new(
        "[\u00C2-\u00EF][\u0080-\u00BF\u02C6\u02DC\u2013\u2014\u2018-\u201E\u2020-\u2022\u2026\u2030\u2039\u203A\u20AC\u2122]",
        RegexOptions.Compiled);

    private static readonly DiagnosticDescriptor InvalidFile = new(
        "NOSI18N001",
        "Translation file is not valid",
        "{0} is not a valid translation file: {1}",
        "NosCore.I18N",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UnknownKey = new(
        "NOSI18N002",
        "Translated key is not a LanguageKey or LogLanguageKey",
        "'{0}' in {1} is neither a LanguageKey nor a LogLanguageKey",
        "NosCore.I18N",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NoEnglish = new(
        "NOSI18N003",
        "Translation has no English text",
        "'{0}' in {1} has no English text in en.json",
        "NosCore.I18N",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor PlaceholdersDiffer = new(
        "NOSI18N004",
        "Translation changes the English placeholders",
        "'{0}' in {1} uses {2} but the English text uses {3}",
        "NosCore.I18N",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor MissingEnglish = new(
        "NOSI18N005",
        "No English translation file",
        "Translation files were found but en.json is missing; English is the fallback for every language",
        "NosCore.I18N",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Mojibake = new(
        "NOSI18N006",
        "Translation text is double-encoded",
        "'{0}' in {1} reads '{2}', which is UTF-8 text decoded in a Windows code page",
        "NosCore.I18N",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider
            .Where(static text => IsTranslationFile(text.Path))
            .Select(static (text, token) => (Path: text.Path, Content: text.GetText(token)?.ToString() ?? string.Empty))
            .Collect();

        var keys = context.CompilationProvider.Select(static (compilation, _) => KeyEnums
            .Select(name => compilation.GetTypeByMetadataName(EnumNamespace + name))
            .Where(type => type != null)
            .SelectMany(type => type!.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue))
            .Select(field => field.Name)
            .ToImmutableHashSet());

        context.RegisterSourceOutput(files.Combine(keys), static (spc, input) => Execute(spc, input.Left, input.Right));
    }

    private static bool IsTranslationFile(string path) =>
        path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), FolderName, StringComparison.Ordinal);

    private static void Execute(SourceProductionContext spc, ImmutableArray<(string Path, string Content)> files, ImmutableHashSet<string> keys)
    {
        if (files.IsDefaultOrEmpty)
        {
            return;
        }

        var languages = new SortedDictionary<string, (string Path, List<TranslationEntry> Entries)>(StringComparer.Ordinal);
        foreach (var (path, content) in files)
        {
            var parsed = TranslationFile.Parse(content);
            if (parsed.Error != null)
            {
                spc.ReportDiagnostic(Diagnostic.Create(InvalidFile, At(path, parsed.ErrorLine), Path.GetFileName(path), parsed.Error));
                continue;
            }

            languages[Path.GetFileNameWithoutExtension(path).ToLowerInvariant()] = (path, parsed.Entries);
        }

        if (!languages.TryGetValue(EnglishLanguage, out var english))
        {
            spc.ReportDiagnostic(Diagnostic.Create(MissingEnglish, Location.None));
            return;
        }

        var englishPlaceholders = english.Entries.ToDictionary(entry => entry.Key, entry => PlaceholdersOf(entry.Text));
        foreach (var language in languages)
        {
            var fileName = Path.GetFileName(language.Value.Path);
            foreach (var entry in language.Value.Entries)
            {
                var location = At(language.Value.Path, entry.Line);
                if (DoubleEncoded.Match(entry.Text) is { Success: true } garbled)
                {
                    spc.ReportDiagnostic(Diagnostic.Create(Mojibake, location, entry.Key, fileName, garbled.Value));
                }

                if (!keys.Contains(entry.Key))
                {
                    spc.ReportDiagnostic(Diagnostic.Create(UnknownKey, location, entry.Key, fileName));
                }
                else if (!englishPlaceholders.TryGetValue(entry.Key, out var expected))
                {
                    spc.ReportDiagnostic(Diagnostic.Create(NoEnglish, location, entry.Key, fileName));
                }
                else
                {
                    var actual = PlaceholdersOf(entry.Text);
                    if (actual != expected)
                    {
                        spc.ReportDiagnostic(Diagnostic.Create(PlaceholdersDiffer, location, entry.Key, fileName,
                            Describe(actual), Describe(expected)));
                    }
                }
            }
        }

        spc.AddSource("LocalizedResources.Languages.g.cs", SourceText.From(Emit(languages), Encoding.UTF8));
    }

    private static string PlaceholdersOf(string text) =>
        string.Join(" ", Placeholder.Matches(text).Cast<Match>().Select(match => match.Value).Distinct().OrderBy(value => value, StringComparer.Ordinal));

    private static string Describe(string placeholders) => placeholders.Length == 0 ? "no placeholder" : placeholders;

    private static Location At(string path, int line) =>
        Location.Create(path, default, new LinePositionSpan(new LinePosition(line, 0), new LinePosition(line, 0)));

    private static string Emit(SortedDictionary<string, (string Path, List<TranslationEntry> Entries)> languages)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("#nullable enable");
        builder.AppendLine("namespace NosCore.Data.Resource");
        builder.AppendLine("{");
        builder.AppendLine("    public sealed partial class LocalizedResources");
        builder.AppendLine("    {");
        builder.AppendLine("        public static global::System.Collections.Generic.IReadOnlyDictionary<string, global::System.Collections.Generic.IReadOnlyDictionary<string, string>> Languages { get; } =");
        builder.AppendLine("            new global::System.Collections.Generic.Dictionary<string, global::System.Collections.Generic.IReadOnlyDictionary<string, string>>");
        builder.AppendLine("            {");
        foreach (var language in languages)
        {
            builder.Append("                [").Append(Literal(language.Key)).AppendLine("] = new global::System.Collections.Generic.Dictionary<string, string>");
            builder.AppendLine("                {");
            foreach (var entry in language.Value.Entries)
            {
                builder.Append("                    [").Append(Literal(entry.Key)).Append("] = ").Append(Literal(entry.Text)).AppendLine(",");
            }

            builder.AppendLine("                },");
        }

        builder.AppendLine("            };");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static string Literal(string value)
    {
        var builder = new StringBuilder("\"");
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                case '\0': builder.Append("\\0"); break;
                default:
                    if (char.IsControl(c))
                    {
                        builder.Append("\\u").Append(((int)c).ToString("x4"));
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        return builder.Append('"').ToString();
    }
}
