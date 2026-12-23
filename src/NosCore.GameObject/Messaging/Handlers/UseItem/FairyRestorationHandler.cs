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
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // Takes a fairy back one level together with the option that level added, once per upgrade.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.FairyRestoration)]
    public sealed class FairyRestorationHandler(IInventoryService inventoryService,
        IBattleStatsProvider battleStatsProvider)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            var session = evt.ClientSession;
            if (target.ItemInstance is not WearableInstance fairy || !fairy.IsFairy()
                || fairy.OptionsNewestFirst().FirstOrDefault() is not { } newest)
            {
                await evt.SendMessageAsync(Game18NConstString.FairyRestorationSetCannotBeUsed);
                return;
            }

            if (fairy.IsBoundToAnother(session.Character.CharacterId))
            {
                await evt.SendMessageAsync(Game18NConstString.FairyBoundToSomeoneElse);
                return;
            }

            if (fairy.IsRestored)
            {
                await evt.SendMessageAsync(Game18NConstString.FairyRestorationSetAlreadyUsed);
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new PaCompl2Packet
                {
                    OptionLevel = newest.Level,
                    OptionType = newest.Type,
                    OptionValue = newest.Value,
                    YesPacket = evt.ConfirmedUse(),
                    Message = Game18NConstString.ConfirmEffectDeletionAndLevelReduction
                });
                return;
            }

            // The lock goes with it.
            var left = fairy.OptionsNewestFirst().Skip(1).Select(o => o.CopyFor(fairy.Id)).ToList();
            left.ForEach(o => o.IsLocked = false);
            fairy.ChangeOptions(left);
            fairy.RolledOptions = null;
            fairy.Upgrade--;
            fairy.IsOvercharged = false;
            fairy.IsRestored = true;
            await session.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.RefreshGearAsync(target, battleStatsProvider);
            var removed = fairy.GeneratePaCompl(newest, Game18NConstString.FairyLevelReducedAndEffectRemovedSpecific);
            // Without it the box says the option has been added.
            removed.Unknown = true;
            await session.SendPacketAsync(removed);
        }
    }
}
