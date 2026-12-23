//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

public class MapDisconnectHandler : ISessionDisconnectHandler
{
    // After the save and the other order-0 steps: once the player is off the map, another player
    // leaving the same instance may tear it down, and the entity with it.
    public int Order => 50;

    public async Task HandleDisconnectAsync(ClientSession session)
    {
        if (!session.HasSelectedCharacter || !session.TryGetCharacter(out var character))
        {
            return;
        }

        try
        {
            if (character.MapInstance is not { } map)
            {
                return;
            }

            // A player arriving on the map reads everyone's pets there, so they are taken off it as the map's own work.
            await map.Executor.RunAsync(async () =>
            {
                if (session.Channel != null)
                {
                    map.Sessions.Remove(session.Channel);
                }

                await map.SendPacketAsync(character.GenerateOut());
                foreach (var mate in character.Mates.Values)
                {
                    await mate.DespawnAsync(map);
                }
            });
        }
        // The last player out of an instance closes its map, and the entities on it go with it.
        catch (InvalidOperationException) when (!session.HasPlayerEntity)
        {
        }
    }
}
