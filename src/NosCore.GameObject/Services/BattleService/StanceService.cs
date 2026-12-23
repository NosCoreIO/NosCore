//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Services.BattleService;

public interface IStanceService
{
    bool Refuses(PlayerComponentBundle player, long castId);
}

// Draconic Fist holds the skills of two stances. The one that opens the dragon stance is the last of the Haetae
// stance's; every cast id after it belongs to the dragon, whose last one leads back.
public sealed class StanceService(INpcCombatCatalog catalog, ICardCatalog cardCatalog) : IStanceService, ISingletonService
{
    private const short BasicAttackCastId = 0;

    public bool Refuses(PlayerComponentBundle player, long castId) =>
        castId != BasicAttackCastId && player.UseSp && DragonStanceCastId(player) is { } opening
        && castId > opening != player.InDragonStance;

    private short? DragonStanceCastId(PlayerComponentBundle player) =>
        player.Skills.Values.FirstOrDefault(s => s.Skill?.IsSpecialist() == true && catalog.GetSkillBCards(s.SkillVNum)
            .Any(b => b.Effect() == BCardEffect.BuffChanceCausing && cardCatalog.GetCardBCards((short)b.SecondData)
                .Any(c => c.Effect() == BCardEffect.DragonStance)))?.Skill.CastId;
}
