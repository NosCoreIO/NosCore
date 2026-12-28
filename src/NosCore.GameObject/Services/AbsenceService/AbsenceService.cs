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
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AbsenceService;

public class AbsenceService(MasterClientList masterClientList, IFriendStatusService friendStatus,
        IDao<FamilyCharacterDto, long> familyCharacterDao, IPubSubHub pubSubHub, IClock clock)
    : IAbsenceService
{
    public Task AnnounceAsync(Character character, AccountClaim leaving) => AnnounceAsync(character, leaving, null);

    private async Task AnnounceAsync(Character character, AccountClaim? leaving, ExpectedCharacter? overdue)
    {
        var id = character.Id;
        ExpectedCharacter? pending;
        lock (masterClientList.AccountChanges)
        {
            masterClientList.Expected.TryGetValue(id, out pending);
            if ((overdue != null && !ReferenceEquals(overdue, pending))
                || (leaving != null && pending != null && leaving.Registration != pending.SourceRegistration))
            {
                // The sign-out or the sweep belongs to a previous trip.
                return;
            }

            // The session reporting its own sign-out can still hold the account.
            if (masterClientList.IsOnline(id, leaving))
            {
                if (overdue != null)
                {
                    masterClientList.Expected.TryRemove(new KeyValuePair<long, ExpectedCharacter>(id, overdue));
                }

                return;
            }

            if (masterClientList.AnnouncedAbsences.TryGetValue(id, out var announced)
                && announced == (leaving?.Registration ?? pending?.SourceRegistration))
            {
                return;
            }

            if (pending != null)
            {
                masterClientList.AnnouncedAbsences[id] = pending.SourceRegistration;
            }
        }

        try
        {
            await NotifyAsync(character);
        }
        catch
        {
            lock (masterClientList.AccountChanges)
            {
                if (pending != null && masterClientList.AnnouncedAbsences.TryGetValue(id, out var registration)
                    && registration == pending.SourceRegistration)
                {
                    masterClientList.AnnouncedAbsences.Remove(id);
                }
            }

            throw;
        }

        if (pending != null)
        {
            masterClientList.Expected.TryRemove(new KeyValuePair<long, ExpectedCharacter>(id, pending));
        }
    }

    private async Task NotifyAsync(Character character)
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
    }

    public async Task AnnounceOverdueAsync()
    {
        var now = clock.GetCurrentInstant();
        foreach (var expected in masterClientList.Expected.Where(e => e.Value.Until <= now))
        {
            await AnnounceAsync(expected.Value.Character, null, expected.Value);
        }
    }
}
