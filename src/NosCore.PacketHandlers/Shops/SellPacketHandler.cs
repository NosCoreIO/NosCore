//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ClientPackets.Shops;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class SellPacketHandler(INpcSellService npcSellService, ISkillService skillService,
            INpcDialogService npcDialogService) : PacketHandler<SellPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SellPacket sellPacket, ClientSession clientSession)
        {
            if (sellPacket.Slot is { } slot && sellPacket.Amount is { } amount)
            {
                return npcSellService.SellAsync(clientSession, (NoscorePocketType)sellPacket.Data, slot, amount);
            }

            // Without a slot and an amount, the client is deleting the skill numbered in Data at a teacher.
            var character = clientSession.Character;
            var teacher = sellPacket.VisualType == VisualType.Npc
                ? character.MapInstance.FindNpc(s => s.VisualId == sellPacket.VisualId)
                : null;
            if (teacher is not { Shop.ShopSkills.Count: > 0 } npc
                || !npcDialogService.IsOpenWith(character, npc, NpcDialogWindow.Shop))
            {
                return Task.CompletedTask;
            }

            return skillService.DeleteAsync(character, sellPacket.Data);
        }
    }
}
