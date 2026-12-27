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
            || scriptedInstanceService.GetRun(ring.MapInstanceId) is not { EndState: null, Host: TalentArenaMatch match })
        {
            return Task.CompletedTask;
        }

        return player.OnMapAsync(() =>
        {
            if (session.IsClosing)
            {
                match.Surrender(player);
            }
            // A bout may start or end during the save. Only the extra surrender belongs to the hand-over.
            else if (match.CountSurrender(player))
            {
                session.Departure.HandOverCancelled += () =>
                {
                    if (session.TryGetCharacter(out var fighter))
                    {
                        fighter.TalentSurrender--;
                    }
                };
            }

            return Task.CompletedTask;
        });
    }
}
