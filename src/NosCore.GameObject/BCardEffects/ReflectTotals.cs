//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects;

// Cap is the most one capped line can send back, from the maximum HP of whoever was hit.
public sealed class ReflectTotals(int damage, bool critical, long cap, IRandomProvider random, bool highlyHeated = false)
{
    public int Damage { get; } = damage;

    public bool Critical { get; } = critical;

    public long Cap { get; } = cap;

    public bool HighlyHeated { get; } = highlyHeated;

    public IRandomProvider Random { get; } = random;

    public long HpLoss, HpGain, MpChange;

    public long Share(int percent) => (long)Damage * Math.Max(0, percent) / 100;
}
