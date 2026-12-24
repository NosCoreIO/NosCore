//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Core.Services;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Mapping;

namespace NosCore.GameObject.Services.ScriptedInstanceService;

public sealed class MonsterLevelService(IMonsterStatService monsterStats, IMateHpService baseHp) : IMonsterLevelService, ISingletonService
{
    private const int TimeSpaceNpcHpFactor = 2;

    public NpcMonsterDto AtLevel(NpcMonsterDto npcMonster, byte level, int? maxHp = null)
    {
        if (level == npcMonster.Level && maxHp == null)
        {
            return npcMonster;
        }

        var race = npcMonster.Race;
        var attackClass = (MonsterAttackClass)npcMonster.AttackClass;

        // Its weapon and armour gain or lose as many levels as it does, whatever level they are of.
        short Moved(short value, Func<byte, int> curve) =>
            (short)Math.Clamp(value + curve(level) - curve(npcMonster.Level), 0, short.MaxValue);

        var moved = GameObjectMapper.ToNpcMonsterDto(npcMonster);
        moved.Level = level;
        // The multiplier a monster of level 37 and more has on its HP is not there at a level it was given.
        moved.MaxHp = maxHp ?? (int)baseHp.GetHp(race, level, 0) + npcMonster.HpBonus;
        moved.MaxMp = (int)monsterStats.GetMaxMp(race, level) + npcMonster.MpBonus;
        moved.DamageMinimum = Moved(npcMonster.DamageMinimum, l => monsterStats.GetMinimumDamage(race, l, l, attackClass));
        moved.DamageMaximum = Moved(npcMonster.DamageMaximum, l => monsterStats.GetMaximumDamage(race, l, l, attackClass));
        moved.Concentrate = Moved(npcMonster.Concentrate, l => monsterStats.GetHitRate(race, l, l, attackClass));
        moved.CloseDefence = Moved(npcMonster.CloseDefence, l => monsterStats.GetCloseDefence(race, l, l));
        moved.DistanceDefence = Moved(npcMonster.DistanceDefence, l => monsterStats.GetDistanceDefence(race, l, l));
        moved.MagicDefence = Moved(npcMonster.MagicDefence, l => monsterStats.GetMagicDefence(race, l, l));
        moved.DefenceDodge = Moved(npcMonster.DefenceDodge, l => monsterStats.GetDodge(race, l, l));
        moved.DistanceDefenceDodge = Moved(npcMonster.DistanceDefenceDodge, l => monsterStats.GetDodge(race, l, l));
        moved.Xp = Math.Max(0, npcMonster.Xp + MonsterExperience.OfLevel(level) - MonsterExperience.OfLevel(npcMonster.Level));
        moved.JobXp = Math.Max(0, npcMonster.JobXp + MonsterExperience.JobOfLevel(level) - MonsterExperience.JobOfLevel(npcMonster.Level));
        return moved;
    }

    public NpcMonsterDto AsTimeSpaceNpc(NpcMonsterDto npcMonster)
    {
        var tougher = GameObjectMapper.ToNpcMonsterDto(npcMonster);
        tougher.MaxHp = npcMonster.MaxHp * TimeSpaceNpcHpFactor;
        // An NPC of a time-space walks and gives chase even when its kind stands still in the open world.
        tougher.CanWalk = tougher.Speed > 0;
        return tougher;
    }
}
