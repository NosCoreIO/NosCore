//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Services.RaidService
{
    public interface IRaidRunHostProvider
    {
        RaidRunHost For(Group team, ScriptedInstance raid);
    }

    public sealed class RaidRunHostProvider(ISessionRegistry sessionRegistry, IRaidTeamService raidTeams,
        IRaidTeamBroadcastService teamBroadcast, IMapChangeService mapChangeService, IRaidHelpService raidHelpService,
        IItemDeliveryService itemDelivery, IItemGenerationService itemProvider, IClock clock, Wolverine.IMessageBus messageBus,
        IGameEventDispatcher gameEvents, IRaidWinService raidWins) : IRaidRunHostProvider
    {
        public RaidRunHost For(Group team, ScriptedInstance raid) =>
            new(team, raid, sessionRegistry, raidTeams, teamBroadcast, mapChangeService, raidHelpService, itemDelivery,
                itemProvider, clock, messageBus, gameEvents, raidWins);
    }
}
