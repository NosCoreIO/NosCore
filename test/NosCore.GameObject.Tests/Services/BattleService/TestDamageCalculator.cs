//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ElementService;
using NosCore.Algorithm.DodgeChanceService;
using NosCore.Algorithm.MonsterLevelDamageService;
using NosCore.Algorithm.MonsterMissChanceService;
using NosCore.Algorithm.UpgradeBonusService;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    /// <summary>The damage calculator with the real formulas and a scripted random source.</summary>
    internal static class TestDamageCalculator
    {
        public static DamageCalculator With(IRandomProvider random) =>
            new(random, new MonsterLevelDamageService(), new UpgradeBonusService(), new DodgeChanceService(), new MonsterMissChanceService(), new ElementService());
    }
}
