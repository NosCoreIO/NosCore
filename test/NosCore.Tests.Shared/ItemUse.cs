//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.Tests.Shared
{
    public static class ItemUse
    {
        // The player using an item on themselves, as the client sends it.
        public static ItemUsedEvent By(ClientSession session, InventoryItemInstance item, byte mode = 0,
            short parameter = 0, PocketType type = PocketType.Main, short slot = 0) =>
            new(session, item, new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = session.Character.CharacterId,
                Type = type,
                Slot = slot,
                Mode = mode,
                Parameter = parameter,
            });
    }
}
