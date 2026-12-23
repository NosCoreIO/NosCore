//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Concurrency;

namespace NosCore.GameObject.Services.FriendService
{
    // Friends, spouses and blocked players share one table, and players on any map or channel change it at
    // once: the master checks and writes a pair's rows under this lock.
    internal static class RelationLock
    {
        public static readonly AsyncLock Instance = new();
    }
}
