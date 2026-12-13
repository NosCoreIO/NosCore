//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MateService;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class PartyPanelStep(IPartnerSkillCatalog partnerSkillCatalog) : IWorldEntryStep
{
    public int Order => 1200;

    public async Task SendAsync(ClientSession session)
    {
        var character = session.Character;
        // p_clear wipes one panel holding both the party and the mate list, so both bursts
        // have to follow it rather than straddle it.
        await session.SendPacketsAsync(character.GenerateMateRoster(partnerSkillCatalog));
        await session.SendPacketAsync(character.GenerateScPStc());

        await session.SendPacketAsync(character.GeneratePinit());
        await session.SendPacketsAsync(character.Group.GeneratePst());
        await session.SendPacketsAsync(character.Mates.Values
            .Where(s => s.IsTeamMember).Select(s => s.GeneratePst()));
    }
}
