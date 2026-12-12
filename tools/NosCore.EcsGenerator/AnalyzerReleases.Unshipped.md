; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
NOSECS001 | NosCore.Ecs | Error | MapTickGenerator, map tick does not implement IMapTick
NOSECS002 | NosCore.Ecs | Error | MapTickGenerator, map tick needs exactly one public constructor
NOSECS003 | NosCore.Ecs | Error | MapTickGenerator, map ticks need distinct orders
NOSECS004 | NosCore.Ecs | Error | ComponentBundleGenerator, row column has no bundle member to read or write
NOSECS005 | NosCore.Ecs | Error | ClosableScopeGenerator, closable scope must be a partial top-level class
NOSECS006 | NosCore.Ecs | Error | ClosableScopeGenerator, closable scope must name an interface
