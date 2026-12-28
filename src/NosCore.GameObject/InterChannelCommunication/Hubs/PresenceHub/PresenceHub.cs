//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.AbsenceService;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.PresenceHub
{
    public class PresenceHub(IAbsenceService absenceService, MasterClientList masterClientList, IClock clock) : IPresenceHub
    {
        public Task CharacterLeftAsync(Character character, long sessionId, Guid registration, Occurrence left) =>
            throw new InvalidOperationException("The master server is not a channel");

        public async Task CharacterLeftAsync(string channelKey, Character character, long sessionId, Guid registration, Occurrence left)
        {
            await masterClientList.ChannelsHaveReturnedAsync(clock);
            // The session that leaves still holds its account while it reports; any other one means they are back.
            if (!masterClientList.IsOnline(character.Id, new AccountClaim(channelKey, sessionId, registration)))
            {
                await absenceService.AnnounceAsync(character);
            }
        }
    }
}
