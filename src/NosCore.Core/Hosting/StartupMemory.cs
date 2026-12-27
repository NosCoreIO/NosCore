//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.Core.Hosting
{
    public static class StartupMemory
    {
        // Loading leaves far more garbage than the server ever makes at once again, and the runtime would keep
        // the memory it took for it. Called once the data is loaded, before anybody is let in.
        public static void Release() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }
}
