//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ExpiredItemService(IClock clock, IVitalityService vitalityService,
        IBattleStatsProvider battleStatsProvider, IGameEventDispatcher gameEvents) : IExpiredItemService
    {
        private const byte ItemArgument = 2;

        public async Task RemoveExpiredAsync(PlayerComponentBundle player)
        {
            var now = clock.GetCurrentInstant();
            var expired = player.InventoryService.Values
                .Where(i => i.ItemInstance.ItemDeleteTime is { } deleteTime && deleteTime <= now)
                .ToList();
            if (expired.Count == 0)
            {
                return;
            }

            var worn = false;
            foreach (var item in expired)
            {
                player.InventoryService.DeleteById(item.ItemInstanceId);
                if (item.Type == NoscorePocketType.Wear)
                {
                    worn = true;
                    await RefreshWornSlotAsync(player, item.ItemInstance.Item.EquipmentSlot);
                }
                else
                {
                    await player.SendPacketAsync(((InventoryItemInstance?)null)
                        .GeneratePocketChange(item.Type.ToPocketType(), item.Slot));
                }

                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow,
                    Game18NConstString.ItemDisappeared, ItemArgument, item.ItemInstance.ItemVNum.ToString()));
            }

            if (!worn)
            {
                return;
            }

            player.RefreshWornEffect();
            await player.MapInstance.SendPacketAsync(player.GenerateEq());
            await player.SendPacketAsync(player.GenerateEquipment());
            await player.SendPacketAsync(player.GenerateSc(battleStatsProvider));
            await vitalityService.RefreshAndNotifyAsync(player);
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(player));
        }

        private async Task RefreshWornSlotAsync(PlayerComponentBundle player, EquipmentType slot)
        {
            switch (slot)
            {
                case EquipmentType.MiniPet:
                    await player.MapInstance.SendPacketAsync(player.GenerateMinipet());
                    break;
                case EquipmentType.Fairy:
                    await player.MapInstance.SendPacketAsync(player.GeneratePairy(null));
                    break;
            }
        }
    }
}
