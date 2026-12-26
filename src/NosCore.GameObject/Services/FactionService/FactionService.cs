//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FactionService;

public sealed class FactionService(IFactionWarService factionWarService, IPartnerSkillCatalog partnerSkillCatalog)
    : IFactionService, ISingletonService
{
    public async Task ChangeAsync(PlayerComponentBundle character, FactionType faction)
    {
        var previous = character.Faction;
        character.SetFaction(faction);
        await character.SendPacketAsync(character.GenerateScr());
        await character.SendPacketAsync(character.GenerateFaction());
        if (character.MapInstance is not { } map)
        {
            return;
        }

        await map.SendPacketAsync(character.GenerateIn());
        if (!map.IsAct4)
        {
            return;
        }

        foreach (var mate in character.Mates.Values)
        {
            await mate.AnnounceAsync(character, map, partnerSkillCatalog);
        }

        await factionWarService.ShowNewSideAsync(character, previous);
    }

    public async Task FollowFamilyAsync(PlayerComponentBundle character, bool joined)
    {
        if (character.FamilyFactionToFollow(joined) is not { } faction)
        {
            return;
        }

        await ChangeAsync(character, faction);
        await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, faction == FactionType.Neutral ? Game18NConstString.LostProtectionAsNeutralFamilly : Game18NConstString.ChangeIntoFamillyPower));
    }
}
