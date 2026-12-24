//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects;

public sealed class DrainTotals(IAliveEntity attacker, IAliveEntity target, IRandomProvider random, bool targetKeepsMp)
{
    public IAliveEntity Attacker { get; } = attacker;

    public IAliveEntity Target { get; } = target;

    public int MpToTake => targetKeepsMp ? 0 : Target.Mp;

    public IRandomProvider Random { get; } = random;
}
