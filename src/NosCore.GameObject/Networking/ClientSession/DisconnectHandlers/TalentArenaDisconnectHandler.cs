//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TalentArenaService;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

public class TalentArenaDisconnectHandler(IScriptedInstanceService scriptedInstanceService) : ISessionDisconnectHandler
{
    // Before the save, which keeps the surrender.
    public int Order => -10;

    public Task HandleDisconnectAsync(ClientSession session)
    {
        if (!session.TryGetCharacter(out var player) || player.TalentArenaTeam == null || player.MapInstance is not { } ring
            || scriptedInstanceService.GetRun(ring.MapInstanceId) is not { EndState: null, Host: TalentArenaMatch match } run)
        {
            return Task.CompletedTask;
        }

        return player.OnMapAsync(() =>
        {
            if (session.IsClosing)
            {
                match.Surrender(player);
            }
            else
            {
                // The opponent can still win the bout while the destination is being reserved.
                session.Departure.CountsAsSurrender = () => player.MapInstance == ring && player.TalentArenaTeam != null
                    && run.EndState == null && match.CountsAsSurrender(player);
            }

            return Task.CompletedTask;
        });
    }
}
