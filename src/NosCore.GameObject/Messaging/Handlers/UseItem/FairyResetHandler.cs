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
    // The Fairy Reset Hammer: the level, the options, the lock and the overcharge all go.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.FairyReset)]
    public sealed class FairyResetHandler(IInventoryService inventoryService, IShellOptionService shellOptionService,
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
            if (target.ItemInstance is not WearableInstance { Upgrade: > 0 } fairy || !fairy.IsFairy()
                || fairy.IsBoundToAnother(session.Character.CharacterId))
            {
                await evt.SendMessageAsync(Game18NConstString.FairyResetHammerCannotBeUsed);
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = evt.ConfirmedUse(),
                    Question = Game18NConstString.ConfirmFairyResetHammerUse
                });
                return;
            }

            await shellOptionService.ReplaceAsync(fairy, []);
            fairy.RolledOptions = null;
            fairy.Upgrade = 0;
            fairy.IsOvercharged = false;
            fairy.IsRestored = false;
            await session.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.RefreshFairyAsync(target, battleStatsProvider);
            await evt.SendMessageAsync(Game18NConstString.FairyResetSuccessful);
        }
    }
}
