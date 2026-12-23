//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.UpgradeService;

namespace NosCore.GameObject.Services.NpcDialogService
{
    public interface INpcDialogService
    {
        void Open(PlayerComponentBundle player, IAliveEntity owner, NpcDialogWindow window);

        // An item's window; shopType names the shoptype.dat list whose services it offers.
        void OpenRemotely(PlayerComponentBundle player, NpcDialogWindow window, byte? shopType = null, ItemDto? item = null);

        // Several scrolls can open the same upgrade window; only the one that did picks the upgrade.
        bool IsOpenedBy(PlayerComponentBundle player, IItemOpenedUpgradeOperation operation);

        bool IsWithinReach(PlayerComponentBundle player, IAliveEntity owner);

        // Any window opened by this entity, which must still stand within reach.
        bool IsOpenWith(PlayerComponentBundle player, IAliveEntity owner);

        bool IsOpenWith(PlayerComponentBundle player, IAliveEntity owner, NpcDialogWindow window);

        // The window, opened by an item or by an owner still within reach.
        bool IsOpen(PlayerComponentBundle player, NpcDialogWindow window);

        NpcComponentBundle? FindOpenNpc(PlayerComponentBundle player, NpcDialogWindow window);

        // The shop type whose services the open window offers: its NPC's, or the one its item named.
        byte? FindOpenShopType(PlayerComponentBundle player, NpcDialogWindow window);

        // The shop menu an item opened away from any NPC, kept while the player moves between its windows.
        byte? FindRemoteShopType(PlayerComponentBundle player);
    }
}
