//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.BCardEffects;

// One card line being added to Totals. Holder is null for the lines of a skill, which count for that
// skill's own hit; Buff is the card the line came from, when it came from one.
public readonly record struct BCardStatContext(
    CardStatTotals Totals,
    BCardDto Card,
    IAliveEntity? Holder,
    int Level,
    IReadOnlyCollection<BuffInstance> Buffs,
    BuffInstance? Buff = null,
    bool Reduces = false)
{
    // FirstData, scaled by the holder's level when the line says so.
    public int Value => Signed(BattleStatsProvider.ScaleByLevel(Card, Level));

    public int First => Signed(Card.FirstData);

    public int Second => Signed(BattleStatsProvider.ScaleSecondByLevel(Card, Level));

    public MapInstance? Map => Holder?.MapInstance;

    // Percent of the holder's HP that is missing.
    public int MissingHpPercent =>
        Holder is not { MaxHp: > 0 } holder ? 0 : (int)((long)(holder.MaxHp - holder.Hp) * 100 / holder.MaxHp);

    public bool InHardcoreRaid =>
        Map?.MapInstanceType == MapInstanceType.RaidInstance && Holder is PlayerComponentBundle { Group.IsHardcore: true };

    public int BadBuffCount => Buffs.Count(buff => buff.BuffType == BuffType.Bad);

    public int Signed(int value) => Reduces ? -value : value;

    public bool IsBelowHpPercent(int percent) =>
        Holder is { MaxHp: > 0 } holder && (long)holder.Hp * 100 < (long)holder.MaxHp * percent;

    // Raids are instances of their own, so a base map of the act is the only place these count.
    public bool InAct(byte act) =>
        Map is { MapInstanceType: MapInstanceType.BaseMapInstance } map && map.ExpansionAct == act;
}
