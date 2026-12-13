//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class TeamBlessingService(IBuffService buffService, ICardCatalog cardCatalog,
            List<TeamBlessingDto> teamBlessings, List<TeamBlessingMemberDto> teamBlessingMembers,
            List<MapTypeMapDto> mapTypeMaps)
        : ITeamBlessingService, ISingletonService
    {
        private readonly HashSet<short> _spireMaps = mapTypeMaps
            .Where(m => m.MapTypeId == MapTypeType.CelestialSpire).Select(m => m.MapId).ToHashSet();

        private readonly ILookup<short, short> _members = teamBlessingMembers
            .ToLookup(m => m.TeamBlessingId, m => m.NpcMonsterVNum);

        public async Task RefreshAsync(PlayerComponentBundle character)
        {
            var inSpire = _spireMaps.Contains(character.MapInstance.Map.MapId);
            var owned = character.Mates.Values.Select(m => m.VNum).ToHashSet();
            foreach (var blessing in teamBlessings)
            {
                var members = _members[blessing.TeamBlessingId].ToList();
                var earned = (blessing.Scope == TeamBlessingScope.Everywhere || inSpire)
                    && members.Count > 0 && members.All(owned.Contains);
                if (!earned)
                {
                    // Only the character keeps its card across maps; mates get a new entity on every map change.
                    if (buffService.HasBuff(character, blessing.CardId))
                    {
                        await buffService.RemoveAsync(character, blessing.CardId);
                    }

                    continue;
                }

                if (cardCatalog.GetCard(blessing.CardId) is not { } card)
                {
                    continue;
                }

                var bCards = cardCatalog.GetCardBCards(blessing.CardId);
                foreach (var target in Recipients(character, blessing.Target))
                {
                    await buffService.ApplyAsync(target, card, bCards, character);
                }
            }
        }

        private static IEnumerable<IAliveEntity> Recipients(PlayerComponentBundle character, TeamBlessingTarget target)
        {
            if (target is TeamBlessingTarget.Everyone or TeamBlessingTarget.Character)
            {
                yield return character;
            }

            foreach (var mate in character.Mates.Values.Where(m => m.IsTeamMember))
            {
                if (mate.Entity is { } entity && target switch
                    {
                        TeamBlessingTarget.Everyone or TeamBlessingTarget.NosMates => true,
                        TeamBlessingTarget.Pet => mate.MateType == MateType.Pet,
                        TeamBlessingTarget.Partner => mate.MateType == MateType.Partner,
                        _ => false,
                    })
                {
                    yield return entity;
                }
            }
        }
    }
}
