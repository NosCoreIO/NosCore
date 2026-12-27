//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Raid
{
    // Putting on the amulet a raid asks for tells the wearer how many wins of it they have left today.
    [UsedImplicitly]
    public sealed class RaidAmuletWornHandler(IItemCatalog itemCatalog, IScriptedInstanceService scriptedInstances,
        IRaidWinService raidWins)
    {
        [UsedImplicitly]
        public async Task Handle(ItemWornEvent evt)
        {
            if (itemCatalog.GetItem(evt.VNum) is not { EquipmentSlot: EquipmentType.Amulet })
            {
                return;
            }

            if (await scriptedInstances.GetRaidByAmuletAsync(evt.VNum) is { Definition: { } raid })
            {
                await raidWins.TellWinsLeftAsync(evt.Character, raid, SayColorType.Yellow);
            }
        }
    }
}
