//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.FriendService;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AbsenceService;

public class AbsenceService(MasterClientList masterClientList, IFriendStatusService friendStatus,
        IDao<FamilyCharacterDto, long> familyCharacterDao, IPubSubHub pubSubHub, IClock clock)
    : IAbsenceService
{
    public async Task AnnounceAsync(Character character)
    {
        await friendStatus.NotifyFriendsAsync(character.Id, character.Name, false);
        if (await familyCharacterDao.FirstOrDefaultAsync(m => m.CharacterId == character.Id) is { } member)
        {
            await pubSubHub.AnnounceAsync(new FamilyMemberConnectionData
            {
                FamilyId = member.FamilyId,
                CharacterId = character.Id,
                IsConnected = false
            });
        }

        masterClientList.Expected.TryRemove(character.Id, out _);
    }

    public async Task AnnounceOverdueAsync()
    {
        var now = clock.GetCurrentInstant();
        foreach (var expected in masterClientList.Expected.Where(e => e.Value.Until <= now))
        {
            if (masterClientList.IsOnline(expected.Key))
            {
                masterClientList.Expected.TryRemove(expected);
                continue;
            }

            await AnnounceAsync(expected.Value.Character);
        }
    }
}
