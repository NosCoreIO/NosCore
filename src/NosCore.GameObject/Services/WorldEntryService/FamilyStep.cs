//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Algorithm.FamilyExperienceService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ServerPackets.Families;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class FamilyStep(IFamilyExperienceService familyExperienceService, IFamilyLogService familyLogService,
    IClock clock) : IWorldEntryStep
{
    public int Order => 1300;

    public async Task SendAsync(ClientSession session)
    {
        var character = session.Character;
        if (character.Family is not { } family
            || character.GenerateGInfo(familyExperienceService) is not { } familyInfo)
        {
            return;
        }

        await session.SendPacketAsync(familyInfo);
        await session.SendPacketAsync(character.GenerateFmi());
        await session.SendPacketAsync(character.GenerateFmp(clock.GetCurrentInstant()));
        if (family.CanGetHistory(character.CharacterId))
        {
            await session.SendPacketAsync((await familyLogService.GetHistoryAsync(family.FamilyId))
                .GenerateGhis(clock.GetCurrentInstant()));
        }
    }
}
