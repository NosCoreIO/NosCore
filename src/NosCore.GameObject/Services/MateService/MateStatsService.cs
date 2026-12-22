//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MateStatService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.MateService;

public sealed class MateStatsService(IMateExperienceService mateExperienceService, IMateHpService mateHpService,
    IMateMpService mateMpService, IMateStatService mateStatService) : IMateStatsService, ISingletonService
{
    public void ApplyLevel(Mate mate)
    {
        var monster = mate.NpcMonster;
        mate.XpLoad = mate.MateType == MateType.Pet
            ? mateExperienceService.GetPetExperience(mate.Level)
            : mateExperienceService.GetPartnerExperience(mate.Level);
        var grown = Grow(monster, mate.Level);
        mate.MaxHp = grown.MaxHp;
        mate.MaxMp = grown.MaxMp;

        // Partners grow through their gear, which these curves do not cover, so they keep their monster's stats.
        if (mate.MateType != MateType.Pet)
        {
            mate.DamageMinimum = monster.DamageMinimum;
            mate.DamageMaximum = monster.DamageMaximum;
            mate.Concentrate = monster.Concentrate;
            mate.CloseDefence = monster.CloseDefence;
            mate.DistanceDefence = monster.DistanceDefence;
            mate.MagicDefence = monster.MagicDefence;
            mate.Dodge = monster.DefenceDodge;
            return;
        }

        mate.DamageMinimum = grown.DamageMinimum;
        mate.DamageMaximum = grown.DamageMaximum;
        mate.Concentrate = grown.Concentrate;
        mate.CloseDefence = grown.CloseDefence;
        mate.DistanceDefence = grown.DistanceDefence;
        mate.MagicDefence = grown.MagicDefence;
        mate.Dodge = grown.Dodge;
    }

    public GrownStats Grow(NpcMonsterDto monster, byte level)
    {
        var growth = new MateGrowth((short)monster.PetInfoVal1, (short)monster.PetInfoVal2, (short)monster.PetInfoVal3);
        var attackClass = (MonsterAttackClass)monster.AttackClass;
        return new GrownStats(
            MaxHp: (int)mateHpService.GetHp(monster.Race, level, (short)monster.PetInfoVal1) + monster.HpBonus,
            MaxMp: (int)mateMpService.GetMp(monster.Race, level, (short)monster.PetInfoVal3) + monster.MpBonus,
            DamageMinimum: (short)(mateStatService.GetMinimumDamage(monster.Race, level, attackClass, growth) + monster.DamageMinimumBonus),
            DamageMaximum: (short)(mateStatService.GetMaximumDamage(monster.Race, level, attackClass, growth) + monster.DamageMaximumBonus),
            Concentrate: (short)(mateStatService.GetHitRate(monster.Race, level, attackClass, growth) + monster.ConcentrateBonus),
            CloseDefence: (short)(mateStatService.GetCloseDefence(monster.Race, level, growth) + monster.CloseDefenceBonus),
            DistanceDefence: (short)(mateStatService.GetDistanceDefence(monster.Race, level, growth) + monster.DistanceDefenceBonus),
            MagicDefence: (short)(mateStatService.GetMagicDefence(monster.Race, level, growth) + monster.MagicDefenceBonus),
            Dodge: (short)(mateStatService.GetDodge(monster.Race, level, growth) + monster.DodgeBonus));
    }
}
