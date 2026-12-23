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

// Draconic Fist and Flame Druid hold the skills of two forms, and cast only those of the one they are in. The
// skills that lead to another form are cast in any.
public sealed class StanceService(INpcCombatCatalog catalog, ICardCatalog cardCatalog) : IStanceService, ISingletonService
{
    private const short BasicAttackCastId = 0;

    public bool Refuses(PlayerComponentBundle player, long castId)
    {
        if (castId == BasicAttackCastId || !player.UseSp)
        {
            return false;
        }

        var held = player.Stance;
        var skills = player.Skills.Values.Select(s => s.Skill).OfType<SkillDto>().Where(s => s.IsSpecialist()).ToList();
        var pressed = skills.FirstOrDefault(s => s.CastId == castId);
        if (pressed == null || held != null && LeavesFor(pressed, held))
        {
            return false;
        }

        return skills.Any(opening => OpenedBy(opening) is { Owns: { } owns } stance && owns(opening, pressed) != (held == stance));
    }

    private bool LeavesFor(SkillDto pressed, SpecialistStance held) =>
        OpenedBy(pressed) is { } opened && opened != held
        || catalog.GetSkillBCards(pressed.SkillVNum).Any(b => b.Effect() == BCardEffect.SummonSkillTransformBackIntoDruid);

    private SpecialistStance? OpenedBy(SkillDto skill) =>
        SpecialistStance.HeldBy(catalog.GetSkillBCards(skill.SkillVNum)
            .Where(b => b.Effect() == BCardEffect.BuffChanceCausing)
            .SelectMany(b => cardCatalog.GetCardBCards((short)b.SecondData)));
}
