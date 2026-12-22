//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FairyOptionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // Opens the list the option to lock is picked from; the lock is spent by the prfix that answers it.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.FairyEffectLock)]
    public sealed class FairyEffectLockHandler
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            var session = evt.ClientSession;
            if (target.Type != Data.Enumerations.NoscorePocketType.Equipment
                || target.ItemInstance is not WearableInstance { EquipmentOptions: { Count: > 0 } options } fairy || !fairy.IsFairy())
            {
                await evt.SendMessageAsync(Game18NConstString.TheFairyEffectLockCannotBe);
                return;
            }

            if (fairy.IsBoundToAnother(session.Character.CharacterId))
            {
                await evt.SendMessageAsync(Game18NConstString.TheFairyIsBoundToSomeone);
                return;
            }

            if (options.Any(o => o.IsLocked))
            {
                await evt.SendMessageAsync(Game18NConstString.CannotBeUsedAsTheItem);
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = evt.ConfirmedUse(),
                    Question = Game18NConstString.DoYouWantToUseThe
                });
                return;
            }

            await session.SendPacketAsync(new PaFixPacket
            {
                Slot = target.Slot,
                OptionCount = (byte)options.Count,
                Options = fairy.GenerateFairyOptions()
            });
        }
    }
}
