; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
NOSI18N001 | NosCore.I18N | Error | TranslationGenerator, translation file is not valid
NOSI18N002 | NosCore.I18N | Error | TranslationGenerator, translated key is not a LanguageKey or LogLanguageKey
NOSI18N003 | NosCore.I18N | Error | TranslationGenerator, translation has no English text
NOSI18N004 | NosCore.I18N | Error | TranslationGenerator, translation changes the English placeholders
NOSI18N005 | NosCore.I18N | Error | TranslationGenerator, no English translation file
NOSI18N006 | NosCore.I18N | Error | TranslationGenerator, translation text is double-encoded
