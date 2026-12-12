//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Resources;

namespace NosCore.Data.Resource
{
    // Marker type for the LocalizedResources.*.resx files; the localizers resolve them by this type's full name.
    public sealed class LocalizedResources
    {
        private LocalizedResources()
        {
        }

        public static ResourceManager ResourceManager { get; } =
            new(typeof(LocalizedResources).FullName ?? nameof(LocalizedResources), typeof(LocalizedResources).Assembly);
    }
}
