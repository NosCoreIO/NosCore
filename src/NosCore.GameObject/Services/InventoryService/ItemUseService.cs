//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Inventory;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IItemUseService
    {
        Task UseAsync(ClientSession session, UseItemPacket useItemPacket);
    }

    public class ItemUseService(IGameEventDispatcher gameEvents, IBuffService buffService) : IItemUseService
    {
        public Task UseAsync(ClientSession session, UseItemPacket useItemPacket)
        {
            var inv = session.Character.InventoryService.LoadBySlotAndType(
                useItemPacket.Slot, useItemPacket.Type.ToNoscorePocketType());
            if (inv?.ItemInstance?.Item == null
                || buffService.HasEffect(session.Character, BCardEffect.TimeCircleSkillsItemCannotBeUsed))
            {
                return Task.CompletedTask;
            }

            return gameEvents.RaiseAsync(new ItemUsedEvent(session, inv, useItemPacket));
        }
    }
}
