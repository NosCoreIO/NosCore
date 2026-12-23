//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellUpgradeOptionService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // Takes the last shell upgrade back, once until the next one.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ShellSolvent)]
    public sealed class ShellSolventHandler(IInventoryService inventoryService, IShellUpgradeOptionService shellUpgradeOptions,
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
            if (target.ItemInstance is not WearableInstance gear || gear.LastRaisedOption() is not { } raised
                || gear.IsBoundToAnother(session.Character.CharacterId))
            {
                await evt.SendMessageAsync(Game18NConstString.ShellUpgradeSolventCannotBeUsed);
                return;
            }

            if (gear.IsShellDissolved)
            {
                await evt.SendMessageAsync(Game18NConstString.CannotBeUsedAsAShell);
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                var asked = shellUpgradeOptions.GenerateScCompl(gear, raised, Game18NConstString.DoYouWantToReduceThe);
                await session.SendPacketAsync(new ScCompl2Packet
                {
                    OptionLevel = asked.OptionLevel,
                    OptionType = asked.OptionType,
                    OptionValue = asked.OptionValue,
                    UpgradeCount = asked.UpgradeCount,
                    IsArmor = asked.IsArmor,
                    YesPacket = evt.ConfirmedUse(),
                    Message = asked.Message
                });
                return;
            }

            gear.LowerShell();
            gear.IsShellDissolved = true;
            await session.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.RefreshGearAsync(target, battleStatsProvider);
            await session.SendPacketAsync(shellUpgradeOptions.GenerateScCompl(gear, raised, Game18NConstString.TheShellUpgradeLevelOnHas));
        }
    }
}
