//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Services.BattleService;

public interface IStanceService
{
    bool Refuses(PlayerComponentBundle player, long castId);
}

// Draconic Fist and Flame Druid hold the skills of two forms, and cast only those of the one they are in.
public sealed class StanceService(INpcCombatCatalog catalog, ICardCatalog cardCatalog) : IStanceService, ISingletonService
{
    private const short BasicAttackCastId = 0;

    public bool Refuses(PlayerComponentBundle player, long castId)
    {
        if (castId == BasicAttackCastId || !player.UseSp)
        {
            return false;
        }

        var skills = player.Skills.Values.Select(s => s.Skill).OfType<SkillDto>().Where(s => s.IsSpecialist()).ToList();
        var pressed = skills.FirstOrDefault(s => s.CastId == castId);
        var (opening, stance) = skills.Select(s => (Skill: s, Stance: OpenedBy(s))).FirstOrDefault(s => s.Stance != null);
        return pressed != null && stance != null && stance.Owns(opening, pressed) != (player.Stance == stance);
    }

    private SpecialistStance? OpenedBy(SkillDto skill) =>
        SpecialistStance.HeldBy(catalog.GetSkillBCards(skill.SkillVNum)
            .Where(b => b.Effect() == BCardEffect.BuffChanceCausing)
            .SelectMany(b => cardCatalog.GetCardBCards((short)b.SecondData)));
}
