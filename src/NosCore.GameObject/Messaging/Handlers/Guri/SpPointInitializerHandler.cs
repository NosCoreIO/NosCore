//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // Sent by the specialist card window to give back every skill point spent on the worn card,
    // at the cost of one Point Initialisation Potion.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.SpPointInitializer)]
    public sealed class SpPointInitializerHandler(IInventoryService inventoryService,
        ISpecialistCardService specialistCardService,
        IItemInfoService itemInfoService,
        IBattleStatsProvider battleStatsProvider,
        IVitalityService vitalityService,
        IEquipmentStatsService equipmentStats)
    {
        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            if (evt.Packet.Argument != 0)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (!character.UseSp
                || character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance
                    is not SpecialistInstance specialist)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SpecialistCardMustBeEquipped));
                return;
            }

            var potion = character.Inventory.Values.FirstOrDefault(i =>
                i.Type == NoscorePocketType.Main && i.ItemInstance.Item.Effect == ItemEffectType.PointInitialisation);
            if (potion == null)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpecialistPoints));
                return;
            }

            if (!specialistCardService.TryResetPoints(specialist))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SpecialistCardAlreadyReset));
                return;
            }

            await character.UseUpOneAsync(inventoryService, potion);
            await vitalityService.RefreshAndNotifyAsync(character);
            await session.SendPacketAsync(itemInfoService.GenerateInfo(specialist, equipmentStats.SpecialistLevelBoost(character)));
            await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PointsRestored));
        }
    }
}
