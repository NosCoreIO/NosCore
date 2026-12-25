//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ShopService;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.NpcDialogService;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // The NPC, or the menu a protection scroll opened, names the window it wants in the packet's Type.
    // An upgrade window sends that type back in its up_gr, so only windows whose upgrade is handled
    // and offered are opened; the relict examination window answers with a guri instead.
    [UsedImplicitly]
    public sealed class ProbabilityWindowHandler(IEnumerable<IUpgradeOperation> operations,
        INpcDialogService npcDialogService, INpcServiceCatalog npcServices) : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.ProbabilityUIs;

        public NrunOrigin Origin => NrunOrigin.NpcWindow;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            var shopType = target switch
            {
                NpcComponentBundle npc => npc.Shop?.ShopType,
                PlayerComponentBundle player when player.VisualId == character.VisualId =>
                    npcDialogService.FindRemoteShopType(character),
                _ => null,
            };
            if (shopType is not { } offered || packet.Type is not { } type || DialogWindowFor(offered, type) is not { } window)
            {
                return Task.CompletedTask;
            }

            if (target is NpcComponentBundle owner)
            {
                npcDialogService.Open(character, owner, window);
            }
            else
            {
                npcDialogService.OpenRemotely(character, window, offered, character.NpcDialog?.OpenedBy);
            }

            return session.SendPacketAsync(new WopenPacket
            {
                Type = (WindowType)type,
                Argument = ScrollArgument(character, type),
            });
        }

        // The place of the window's scroll in the main pocket, from 1; 0 for a window without one.
        private short ScrollArgument(PlayerComponentBundle character, short type) =>
            operations.FirstOrDefault(o => (short)o.Kind == type)?.WindowScroll is { } scroll
            && character.Inventory.GetAll().Where(i => i.Type == NoscorePocketType.Main
                    && (character.NpcDialog?.OpenedBy is { } opener ? i.ItemInstance.ItemVNum == opener.VNum : i.ItemInstance.Item.Material == scroll))
                .MinBy(i => i.Slot) is { } carried
                ? (short)(carried.Slot + 1)
                : (short)0;

        private NpcDialogWindow? DialogWindowFor(byte shopType, short type)
        {
            if ((WindowType)type == WindowType.ExamineRelics)
            {
                return npcServices.Offers(shopType, NpcService.RelictExamination) ? NpcDialogWindow.RelictExamination : null;
            }

            return operations.Any(o => (short)o.Kind == type && o.Window == NpcDialogWindow.Upgrade
                && (o.Service is not { } service || npcServices.Offers(shopType, service)))
                ? NpcDialogWindow.Upgrade
                : null;
        }
    }
}
