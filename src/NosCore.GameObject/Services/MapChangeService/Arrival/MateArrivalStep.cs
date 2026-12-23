//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// The team mates placed beside the player, and in their own miniland the mates that live there.
public sealed class MateArrivalStep(IMinilandService minilandProvider, IPartnerSkillCatalog partnerSkillCatalog, IRandomProvider random)
    : IMapArrivalStep
{
    public int Order => 100;

    public async Task SendAsync(MapArrival arrival)
    {
        var (session, character, newMapInstance) = (arrival.Session, arrival.Character, arrival.To);
        foreach (var (mate, x, y) in arrival.Placement)
        {
            if (!arrival.WasOnMap)
            {
                await session.SendPacketAsync(new CtlPacket
                {
                    Type = VisualType.Npc, PetId = mate.MateTransportId, Action = 3, Unknown = 0
                });
            }

            if (mate.Entity is { } entity && entity.World == newMapInstance.EcsWorld)
            {
                await mate.AnnounceAsync(character, newMapInstance, partnerSkillCatalog);
                continue;
            }

            await mate.SpawnAsync(character, newMapInstance, x, y, partnerSkillCatalog);
        }

        if (minilandProvider.GetMinilandFromMapInstanceId(newMapInstance.MapInstanceId)?.OwnerId == character.CharacterId)
        {
            foreach (var mate in character.Mates.Values.Where(s => !s.IsTeamMember))
            {
                var (x, y) = MatePlacement.MinilandSpot(mate, newMapInstance.Map, random);
                await mate.SpawnAsync(character, newMapInstance, x, y, partnerSkillCatalog);
            }
        }
    }
}
