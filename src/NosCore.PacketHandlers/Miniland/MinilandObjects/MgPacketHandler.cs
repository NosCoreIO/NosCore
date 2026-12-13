//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Miniland.MinilandObjects
{
    public class MgPacketHandler(IMinilandService minilandProvider, IMinigameService minigames)
        : PacketHandler<MinigamePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(MinigamePacket minigamePacket, ClientSession clientSession)
        {
            var miniland = minilandProvider.GetMiniland(clientSession.Character.CharacterId);
            var minilandObject =
                clientSession.Character.MapInstance.MapDesignObjects.Values.FirstOrDefault(s =>
                    s.Slot == minigamePacket.Id);
            if ((minilandObject == null) || (miniland == null))
            {
                return Task.CompletedTask;
            }

            if (minilandObject.InventoryItemInstance?.ItemInstance is not { Item.IsWarehouse: false } instance
                || instance.Item.MinigameType is not { } game)
            {
                return Task.CompletedTask;
            }

            var ownerOnly = minigamePacket.Type is MinigamePacketType.ShowManagement or MinigamePacketType.Refill
                or MinigamePacketType.ShowGifts or MinigamePacketType.OpenGiftBatch or MinigamePacketType.UseCoupon;
            if (ownerOnly && minilandObject.InventoryItemInstance.CharacterId != clientSession.Character.CharacterId)
            {
                return Task.CompletedTask;
            }

            var table = new MinigameTable(clientSession, minigamePacket, miniland, minilandObject, instance, game);
            return minigamePacket.Type switch
            {
                MinigamePacketType.Play => minigames.PlayAsync(table),
                MinigamePacketType.BroadcastEffect => minigames.BroadcastEffectAsync(table),
                MinigamePacketType.ShowBoxLevels => minigames.ShowBoxLevelsAsync(table),
                MinigamePacketType.SelectGift => minigames.SelectGiftAsync(table),
                MinigamePacketType.ShowManagement => minigames.ShowManagementAsync(table),
                MinigamePacketType.Refill => minigames.RefillAsync(table),
                MinigamePacketType.ShowGifts => minigames.ShowGiftsAsync(table),
                MinigamePacketType.OpenGiftBatch => minigames.OpenGiftBatchAsync(table),
                MinigamePacketType.UseCoupon => minigames.UseCouponAsync(table),
                _ => Task.CompletedTask
            };
        }
    }
}
