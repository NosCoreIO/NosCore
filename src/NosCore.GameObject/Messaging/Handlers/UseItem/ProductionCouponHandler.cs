//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MinilandPointService;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.PenaltyService;
using NodaTime;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ProductionCoupon)]
    public sealed class ProductionCouponHandler(IInventoryService inventoryService, IMinilandService minilandService,
        IMinilandPointService minilandPoints, IPenaltyService penaltyService, IClock clock)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var coupon = evt.InventoryItem;
            var character = evt.ClientSession.Character;
            var points = coupon.ItemInstance.Item.EffectValue;
            var miniland = minilandService.GetMiniland(character.CharacterId);
            // Added to the points of a day already over, the coupon would be lost with them.
            await character.StartMinilandDayIfDueAsync(miniland, clock.GetCurrentInstant(), minilandPoints, penaltyService);
            if (miniland.MinilandPoint + points > minilandPoints.DailyPoints)
            {
                await evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ExceedMaxProductionLevel));
                return;
            }

            miniland.MinilandPoint += points;
            await character.UseUpOneAsync(inventoryService, coupon);
            await evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ProductionPointsToppedUp, 4, points));
        }
    }
}
