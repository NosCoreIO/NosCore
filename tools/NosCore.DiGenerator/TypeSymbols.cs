//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace NosCore.DiGenerator;

internal static class TypeSymbols
{
    internal static IEnumerable<INamedTypeSymbol> EnumerateTypes(INamespaceOrTypeSymbol root, bool includeNested)
    {
        IEnumerable<INamespaceOrTypeSymbol> members = root is INamespaceSymbol ns
            ? ns.GetMembers()
            : root.GetTypeMembers();

        foreach (var member in members)
        {
            if (member is INamedTypeSymbol type)
            {
                yield return type;
                if (!includeNested)
                {
                    continue;
                }
            }

            foreach (var nested in EnumerateTypes(member, includeNested))
            {
                yield return nested;
            }
        }
    }

    internal static bool Implements(INamedTypeSymbol type, INamedTypeSymbol iface)
        => type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, iface));

    internal static string Display(ITypeSymbol symbol)
        => symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
