//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Services.EquipmentService
{
    public class UnequipService(IInventoryMoveService inventoryMoves, IVitalityService vitalityService,
            IBattleStatsProvider battleStatsProvider,
            IGameEventDispatcher gameEvents,
            ISpecialistTransformationService specialistTransformationService,
            IBuffService buffService,
            ICardCatalog cardCatalog,
            IWornCardService wornCardService)
        : IUnequipService
    {
        public async Task TakeOffAsync(ClientSession clientSession, EquipmentType slot)
        {
            var inventory =
                clientSession.Character.Inventory.LoadBySlotAndType((short)slot,
                    NoscorePocketType.Wear);
            if (inventory == null)
            {
                return;
            }

            if (inventory.ItemInstance.Item.EquipmentSlot == EquipmentType.Fairy
                && buffService.GetActiveBuffs(clientSession.Character)
                    .Any(b => cardCatalog.IsGrantedBy(b.CardId, ItemEffectType.FairyBooster)))
            {
                await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotUnequipWhileFairyBoosted));
                return;
            }

            if (inventory.ItemInstance.Item.EquipmentSlot == EquipmentType.Sp
                && (await specialistTransformationService.TakeOffCardAsync(clientSession)).Refusal() is { } refusal)
            {
                await clientSession.SendPacketAsync(refusal);
                return;
            }

            // The card stays on while its transformation could not be undone.
            if (inventory.ItemInstance.Item.EquipmentSlot == EquipmentType.Sp && clientSession.Character.UseSp)
            {
                return;
            }

            var inv = inventoryMoves.MoveInPocket(clientSession.Character, (short)slot,
                NoscorePocketType.Wear, NoscorePocketType.Equipment);

            if (inv == null)
            {
                await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.FullInventory));
                return;
            }

            await clientSession.SendPacketAsync(inv.GeneratePocketChange(inv.Type.ToPocketType(), inv.Slot));
            if (inv.ItemInstance.Item.EquipmentSlot == EquipmentType.MiniPet)
            {
                await clientSession.Character.MapInstance.SendPacketAsync(clientSession.Character.GenerateMinipet());
            }

            clientSession.Character.RefreshWornEffect();
            await wornCardService.RefreshAsync(clientSession.Character);
            await clientSession.Character.MapInstance.SendPacketAsync(clientSession.Character.GenerateEq());
            await clientSession.SendPacketAsync(clientSession.Character.GenerateEquipment());
            await clientSession.SendPacketAsync(clientSession.Character.GenerateSc(battleStatsProvider));

            if (inv.ItemInstance.Item.EquipmentSlot == EquipmentType.Fairy)
            {
                await clientSession.Character.MapInstance.SendPacketAsync(
                    clientSession.Character.GeneratePairy(null));
            }

            await vitalityService.RefreshAndNotifyAsync(clientSession.Character);
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(clientSession.Character));
        }
    }
}
