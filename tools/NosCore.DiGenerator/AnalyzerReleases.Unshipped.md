; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
NOSDI001 | NosCore.DependencyInjection | Warning | ServiceRegistrationGenerator, ISingletonService marker has no effect
NOSDI002 | NosCore.DependencyInjection | Warning | ServiceRegistrationGenerator, open generic service cannot be registered by convention
NOSDI003 | NosCore.DependencyInjection | Error | PacketHandlerGenerator, two packet handlers claim the same packet
NOSDI004 | NosCore.DependencyInjection | Warning | PacketHandlerGenerator, handled packet has no PacketHeader attribute
NOSDI005 | NosCore.DependencyInjection | Warning | PacketHandlerGenerator, packet handler declares no server scope
NOSDI006 | NosCore.DependencyInjection | Error | GameEventRouteGenerator, game event key attribute names an event the handler does not handle
NOSDI007 | NosCore.DependencyInjection | Error | BCardEffectGenerator, two effect classes claim the same card line
NOSDI008 | NosCore.DependencyInjection | Error | BCardEffectGenerator, effect class implements no effect part
NOSHUB001 | NosCore.Hubs | Error | MasterHubGenerator, master hub has no implementation
NOSHUB002 | NosCore.Hubs | Error | MasterHubGenerator, master hub method must return a Task
NOSHUB003 | NosCore.Hubs | Error | MasterHubGenerator, master hub methods need distinct names
NOSHUB004 | NosCore.Hubs | Error | MasterHubGenerator, master hub report has no answer
NOSHUB005 | NosCore.Hubs | Error | MasterHubGenerator, master hub report names its occurrence
