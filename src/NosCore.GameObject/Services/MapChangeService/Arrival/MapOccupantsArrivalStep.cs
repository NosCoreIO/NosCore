//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

// The players already on the map, with their mates, effects and shops.
public sealed class MapOccupantsArrivalStep(ISessionRegistry sessionRegistry, IPartnerSkillCatalog partnerSkillCatalog) : IMapArrivalStep
{
    public int Order => -100;

    public async Task SendAsync(MapArrival arrival)
    {
        var session = arrival.Session;
        var mapInstanceId = arrival.To.MapInstanceId;
        // A player leaving destroys their entity on the map's executor, so the others are read there.
        var others = await arrival.To.Executor.RunAsync(() => Task.FromResult(sessionRegistry
            .GetSessions(s => s.HasPlayerEntity && s != session && s.Character.MapInstanceId == mapInstanceId)
            .SelectMany(s => DescribeTo(s.Character))
            .ToList()));
        await session.SendPacketsAsync(others);

        IEnumerable<IPacket> DescribeTo(PlayerComponentBundle otherCharacter)
        {
            yield return otherCharacter.GenerateIn();
            yield return otherCharacter.GenerateGidx();

            if (!otherCharacter.Invisible)
            {
                foreach (var effect in otherCharacter.GenerateLastingEffects(arrival.ArrivedAt))
                {
                    yield return effect;
                }

                foreach (var shadow in otherCharacter.GenerateShadows(arrival.ArrivedAt))
                {
                    yield return shadow;
                }

                foreach (var mate in otherCharacter.Mates.Values)
                {
                    if (mate.Entity is { } entity)
                    {
                        yield return entity.GenerateIn(
                            mate.SpecialistSkills(otherCharacter.Inventory, partnerSkillCatalog));
                    }
                }
            }

            if (otherCharacter.Shop != null)
            {
                yield return otherCharacter.GeneratePFlag();
                yield return otherCharacter.GenerateShop(session.Account.Language);
            }
        }
    }
}
