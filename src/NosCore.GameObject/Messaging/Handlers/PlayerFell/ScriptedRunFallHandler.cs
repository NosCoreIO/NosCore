//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // The run decides what a fall costs: an Icebreaker freezes the player until it ends, the others
    // ask or spend a life.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.IceBreakerInstance)]
    [OnPlayerFellIn(MapInstanceType.RaidInstance)]
    [OnPlayerFellIn(MapInstanceType.TalentArenaMapInstance)]
    [OnPlayerFellIn(MapInstanceType.Act4Instance)]
    [OnPlayerFellIn(MapInstanceType.TimeSpaceInstance)]
    public sealed class ScriptedRunFallHandler(IScriptedInstanceService scriptedInstanceService)
    {
        [UsedImplicitly]
        public async Task Handle(PlayerFellEvent evt)
        {
            if (evt.Player.MapInstance is { } room && scriptedInstanceService.GetRun(room.MapInstanceId) is { } run)
            {
                await run.PlayerDownAsync(evt.Player);
            }
        }
    }
}
