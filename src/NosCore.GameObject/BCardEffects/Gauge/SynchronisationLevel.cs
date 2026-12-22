//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Gauge;

public static class SynchronisationLevel
{
    // Lesser, Normal and High Dimensional Synchronisation count one, two and three, and only while the card is held.
    public static int Of(IAliveEntity? holder, IEnumerable<BuffInstance> buffs) =>
        holder is PlayerComponentBundle character
        && buffs.Any(buff => buff.BCards.Any(line => line.Effect() == BCardEffect.HeroSummonAndSyncHeroSummonChanceOnAttackSkill))
            ? character.GaugeTokens
            : 0;
}
