//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ShellPurifier)]
    public sealed class ShellPurifierHandler(IInventoryService inventoryService, IBattleStatsProvider battleStatsProvider)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            var session = evt.ClientSession;
            if (target.ItemInstance is not WearableInstance { ShellUpgrades.Count: > 0 } gear)
            {
                await evt.SendMessageAsync(Game18NConstString.TheShellUpgradePurifierCannotBe);
                return;
            }

            if (await evt.RefusesAsync(Improvement.PurifyShell, gear))
            {
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = evt.ConfirmedUse(),
                    Question = Game18NConstString.TheShellUpgradeLevelWillBe
                });
                return;
            }

            gear.ResetShellUpgrades();
            await session.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.RefreshGearAsync(target, battleStatsProvider);
            await evt.SendMessageAsync(Game18NConstString.TheShellUpgradeLevelHasBeen);
        }
    }
}
