//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.ShopService;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    [UsedImplicitly]
    public sealed class UpgradeItemHandler(INpcDialogService npcDialogService, INpcServiceCatalog npcServices) : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.UpgradeItem;

        public NrunOrigin Origin => NrunOrigin.NpcWindow;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            if (target is not NpcComponentBundle npc || !npcServices.Offers(npc, NpcService.EquipmentUpgrade))
            {
                return Task.CompletedTask;
            }

            npcDialogService.Open(session.Character, npc, NpcDialogWindow.Upgrade);

            return session.SendPacketAsync(new WopenPacket
            {
                Type = (WindowType?)packet.Type switch
                {
                    WindowType.UpgradeItemProtected => WindowType.UpgradeItemProtected,
                    WindowType.UpgradeItemGoldScroll => WindowType.UpgradeItemGoldScroll,
                    _ => WindowType.UpgradeItem,
                },
            });
        }
    }
}
