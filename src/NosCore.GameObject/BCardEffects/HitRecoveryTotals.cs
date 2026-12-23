//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects;

// Hp and Mp are flat amounts; the percentages are shares of the damage, capped by the caller.
public sealed class HitRecoveryTotals(IAliveEntity holder, int damage, IRandomProvider random)
{
    public IAliveEntity Holder { get; } = holder;

    public int Damage { get; } = damage;

    public IRandomProvider Random { get; } = random;

    public long Hp, Mp;

    public int HpPercent, HpLossPercent, MpPercent, MpLossPercent;

    // FirstData is the share of the damage in percent, SecondData the most one hit can give back.
    public long CappedShare(BCardDto card) =>
        Math.Min((long)Damage * card.FirstData / 100, card.SecondData > 0 ? card.SecondData : long.MaxValue);
}
