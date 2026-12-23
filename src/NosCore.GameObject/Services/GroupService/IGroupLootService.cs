//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.GroupService
{
    public interface IGroupLootService
    {
        GroupSharingType GetSharingType(Group group);

        long AssignOwner(PlayerComponentBundle lootOwner, IAliveEntity victim);

        bool LootsAsParty(PlayerComponentBundle lootOwner);

        bool CanPickUp(PlayerComponentBundle picker, MapItemComponentBundle mapItem);

        Task ChangeSharingAsync(PlayerComponentBundle player, bool shareAsGroup);

        Game18NConstString PickUpRefusal(PlayerComponentBundle picker, MapItemComponentBundle mapItem);

        Task AnnounceDropAsync(PlayerComponentBundle hunter, short vNum);

        Task WelcomeAsync(PlayerComponentBundle joiner, bool formed, PlayerComponentBundle leader);
    }
}
