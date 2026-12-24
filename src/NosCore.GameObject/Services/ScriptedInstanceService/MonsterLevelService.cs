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
    public NpcMonsterDto AtLevel(NpcMonsterDto npcMonster, byte level, int? maxHp = null)
    {
        if (level == npcMonster.Level && maxHp == null)
        {
            return npcMonster;
        }

        var race = npcMonster.Race;
        var attackClass = (MonsterAttackClass)npcMonster.AttackClass;

        // What the monster's equipment and its own bonuses add does not depend on its level, so only the level's share moves.
        short Moved(short value, Func<byte, int> curve) =>
            (short)Math.Clamp(value + curve(level) - curve(npcMonster.Level), 0, short.MaxValue);

        var moved = GameObjectMapper.ToNpcMonsterDto(npcMonster);
        moved.Level = level;
        // The multiplier a monster of level 37 and more has on its HP is not there at a level it was given.
        moved.MaxHp = maxHp ?? (int)baseHp.GetHp(race, level, 0) + npcMonster.HpBonus;
        moved.MaxMp = (int)monsterStats.GetMaxMp(race, level) + npcMonster.MpBonus;
        moved.DamageMinimum = Moved(npcMonster.DamageMinimum, l => monsterStats.GetMinimumDamage(race, l, 0, attackClass));
        moved.DamageMaximum = Moved(npcMonster.DamageMaximum, l => monsterStats.GetMaximumDamage(race, l, 0, attackClass));
        moved.Concentrate = Moved(npcMonster.Concentrate, l => monsterStats.GetHitRate(race, l, 0, attackClass));
        moved.CloseDefence = Moved(npcMonster.CloseDefence, l => monsterStats.GetCloseDefence(race, l, 0));
        moved.DistanceDefence = Moved(npcMonster.DistanceDefence, l => monsterStats.GetDistanceDefence(race, l, 0));
        moved.MagicDefence = Moved(npcMonster.MagicDefence, l => monsterStats.GetMagicDefence(race, l, 0));
        moved.DefenceDodge = Moved(npcMonster.DefenceDodge, l => monsterStats.GetDodge(race, l, 0));
        moved.DistanceDefenceDodge = Moved(npcMonster.DistanceDefenceDodge, l => monsterStats.GetDodge(race, l, 0));
        moved.Xp = Math.Max(0, npcMonster.Xp + MonsterExperience.OfLevel(level) - MonsterExperience.OfLevel(npcMonster.Level));
        moved.JobXp = Math.Max(0, npcMonster.JobXp + MonsterExperience.JobOfLevel(level) - MonsterExperience.JobOfLevel(npcMonster.Level));
        return moved;
    }
}
