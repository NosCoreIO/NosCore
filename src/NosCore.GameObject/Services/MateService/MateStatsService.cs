//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Mapping;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MateStatService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Algorithm.PartnerStatService;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.MateService;

public sealed class MateStatsService(IMateExperienceService mateExperienceService, IMateHpService mateHpService,
    IMateMpService mateMpService, IMateStatService mateStatService, IPartnerStatService partnerStatService) : IMateStatsService, ISingletonService
{
    public void ApplyLevel(Mate mate)
    {
        var monster = mate.NpcMonster;
        mate.XpLoad = mate.MateType == MateType.Pet
            ? mateExperienceService.GetPetExperience(mate.Level)
            : mateExperienceService.GetPartnerExperience(mate.Level);
        mate.LevelMaxHp = MaxHp(monster, mate.Level);
        mate.LevelMaxMp = MaxMp(monster, mate.Level);

        if (mate.MateType == MateType.Partner)
        {
            ApplyPartnerLevel(mate, monster);
            return;
        }

        var stats = Grown(monster, mate.Level);
        mate.DamageMinimum = stats.DamageMinimum;
        mate.DamageMaximum = stats.DamageMaximum;
        mate.Concentrate = stats.Concentrate;
        mate.CriticalChance = stats.CriticalChance;
        mate.CriticalRate = stats.CriticalRate;
        mate.CloseDefence = stats.CloseDefence;
        mate.DistanceDefence = stats.DistanceDefence;
        mate.MagicDefence = stats.MagicDefence;
        mate.Dodge = stats.DefenceDodge;
    }

    // Its weapon and armour are items, so what those add, critical hits included, comes from its gear.
    private void ApplyPartnerLevel(Mate mate, NpcMonsterDto kind)
    {
        var growth = Growth(kind);
        var attackClass = (MonsterAttackClass)kind.AttackClass;
        mate.DamageMinimum = (short)partnerStatService.GetDamage(kind.Race, mate.Level, attackClass, growth);
        mate.DamageMaximum = mate.DamageMinimum;
        mate.Concentrate = (short)partnerStatService.GetHitRate(kind.Race, mate.Level, attackClass, growth);
        mate.CriticalChance = 0;
        mate.CriticalRate = 0;
        mate.CloseDefence = (short)partnerStatService.GetCloseDefence(kind.Race, mate.Level, growth);
        mate.DistanceDefence = (short)partnerStatService.GetDistanceDefence(kind.Race, mate.Level, growth);
        mate.MagicDefence = (short)partnerStatService.GetMagicDefence(kind.Race, mate.Level, growth);
        mate.Dodge = (short)partnerStatService.GetDodge(kind.Race, mate.Level, growth);
    }

    public NpcMonsterDto Grown(NpcMonsterDto kind, byte level)
    {
        var grown = GameObjectMapper.ToNpcMonsterDto(kind);
        var growth = Growth(kind);
        var attackClass = (MonsterAttackClass)kind.AttackClass;
        grown.Level = level;
        grown.MaxHp = MaxHp(kind, level);
        grown.MaxMp = MaxMp(kind, level);
        grown.DamageMinimum = (short)(mateStatService.GetMinimumDamage(kind.Race, level, attackClass, growth) + kind.DamageMinimumBonus);
        grown.DamageMaximum = (short)(mateStatService.GetMaximumDamage(kind.Race, level, attackClass, growth) + kind.DamageMaximumBonus);
        grown.Concentrate = (short)(mateStatService.GetHitRate(kind.Race, level, attackClass, growth) + kind.ConcentrateBonus);
        grown.CloseDefence = (short)(mateStatService.GetCloseDefence(kind.Race, level, growth) + kind.CloseDefenceBonus);
        grown.DistanceDefence = (short)(mateStatService.GetDistanceDefence(kind.Race, level, growth) + kind.DistanceDefenceBonus);
        grown.MagicDefence = (short)(mateStatService.GetMagicDefence(kind.Race, level, growth) + kind.MagicDefenceBonus);
        grown.DefenceDodge = (short)(mateStatService.GetDodge(kind.Race, level, growth) + kind.DodgeBonus);
        grown.DistanceDefenceDodge = grown.DefenceDodge;
        return grown;
    }

    private static MateGrowth Growth(NpcMonsterDto kind) =>
        new((short)kind.PetInfoVal1, (short)kind.PetInfoVal2, (short)kind.PetInfoVal3);

    private int MaxHp(NpcMonsterDto kind, byte level) =>
        (int)mateHpService.GetHp(kind.Race, level, (short)kind.PetInfoVal1) + kind.HpBonus;

    private int MaxMp(NpcMonsterDto kind, byte level) =>
        (int)mateMpService.GetMp(kind.Race, level, (short)kind.PetInfoVal3) + kind.MpBonus;
}
