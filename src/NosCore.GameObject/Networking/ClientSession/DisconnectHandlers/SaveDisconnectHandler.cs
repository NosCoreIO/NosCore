//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.SaveService;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

public class SaveDisconnectHandler(ISaveService saveService, TimeProvider time) : ISessionDisconnectHandler
{
    // Nothing saves this player again once they have left. The account is only let go of afterwards, so the player
    // cannot be back before the last attempt.
    private static readonly TimeSpan[] RetryAfter = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    public int Order => 0;

    public async Task HandleDisconnectAsync(ClientSession session)
    {
        if (!session.HasSelectedCharacter || session.IsHandedOver)
        {
            return;
        }

        using (await session.PacketLock.AcquireUnlessHeldAsync())
        {
            // A slow channel change may have saved and handed the player over while the disconnect waited.
            if (session.IsHandedOver)
            {
                return;
            }

            for (var attempt = 0; !session.IsHandedOver; attempt++)
            {
                if (await saveService.SaveAsync(session))
                {
                    session.Departure.Save.Succeeded = true;
                    return;
                }

                if (attempt == RetryAfter.Length || session.IsHandedOver)
                {
                    return;
                }

                await Task.Delay(RetryAfter[attempt], time);
            }
        }
    }
}
