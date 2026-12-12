//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;


namespace NosCore.PacketHandlers.Inventory
{
    public class RemovePacketHandler(NosCore.GameObject.Services.BattleService.IVitalityService vitalityService,
            NosCore.GameObject.Services.BattleService.IBattleStatsProvider battleStatsProvider,
            NosCore.GameObject.Services.MateService.IPartnerEquipmentService partnerEquipmentService,
            IGameEventDispatcher gameEvents,
            NosCore.GameObject.Services.TransformationService.ISpecialistTransformationService specialistTransformationService)
        : PacketHandler<RemovePacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(RemovePacket removePacket, ClientSession clientSession)
        {
            if (removePacket.Type != 0)
            {
                await partnerEquipmentService.RemoveAsync(clientSession.Character, removePacket.InventorySlot,
                    removePacket.Type);
                return;
            }

            var inventory =
                clientSession.Character.InventoryService.LoadBySlotAndType((short)removePacket.InventorySlot,
                    NoscorePocketType.Wear);
            if (inventory == null)
            {
                return;
            }

            if (inventory.ItemInstance.Item.EquipmentSlot == EquipmentType.Sp)
            {
                if ((await specialistTransformationService.ToggleAsync(clientSession, true)).Refusal() is { } refusal)
                {
                    await clientSession.SendPacketAsync(refusal);
                }

                // The card stays on while its transformation could not be undone, as on a mount.
                if (clientSession.Character.UseSp)
                {
                    return;
                }
            }

            var inv = clientSession.Character.InventoryService.MoveInPocket((short)removePacket.InventorySlot,
                NoscorePocketType.Wear, NoscorePocketType.Equipment);

            if (inv == null)
            {
                await clientSession.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.NotEnoughSpace
                });
                return;
            }

            await clientSession.SendPacketAsync(inv.GeneratePocketChange(inv.Type.ToPocketType(), inv.Slot));
            if (inv.ItemInstance.Item.EquipmentSlot == EquipmentType.MiniPet)
            {
                await clientSession.Character.MapInstance.SendPacketAsync(clientSession.Character.GenerateMinipet());
            }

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
