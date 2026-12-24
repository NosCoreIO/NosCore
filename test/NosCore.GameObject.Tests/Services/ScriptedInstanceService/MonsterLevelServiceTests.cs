//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.MateHpService;
using NosCore.Algorithm.MateMpService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService;

[TestClass]
public class MonsterLevelServiceTests
{
    private readonly MonsterStatService _stats = new(new MateHpService(), new MateMpService());

    private MonsterLevelService Service => new(_stats, new MateHpService());

    private NpcMonsterDto Monster(byte race, byte level, int hpBonus = 0, int xpBonus = 0) => new()
    {
        NpcMonsterVNum = 1,
        Race = race,
        Level = level,
        HpBonus = hpBonus,
        MaxHp = (int)_stats.GetMaxHp(race, level) + hpBonus,
        DamageMinimum = (short)(_stats.GetMinimumDamage(race, level, (byte)(level + 15), MonsterAttackClass.Melee) + 3),
        DamageMaximum = (short)(_stats.GetMaximumDamage(race, level, (byte)(level + 15), MonsterAttackClass.Melee) + 5),
        CloseDefence = (short)_stats.GetCloseDefence(race, level, (byte)(level + 15)),
        Xp = level * (level >= 19 ? 70 : 60) + xpBonus,
        JobXp = 120,
    };

    [TestMethod]
    [DataRow((byte)0, (byte)27, 0, (byte)18, 615)]
    [DataRow((byte)0, (byte)27, 0, (byte)20, 688)]
    [DataRow((byte)3, (byte)20, 200, (byte)30, 1320)]
    [DataRow((byte)0, (byte)42, 0, (byte)39, 1581)]
    [DataRow((byte)0, (byte)40, 250, (byte)37, 1720)]
    public void AMonsterHasTheHpOfTheLevelItIsGiven(byte race, byte own, int hpBonus, byte level, int expected) =>
        Assert.AreEqual(expected, Service.AtLevel(Monster(race, own, hpBonus), level).MaxHp);

    [TestMethod]
    public void ItsWeaponAndArmourMoveByAsManyLevelsAsItDoes()
    {
        var moved = Service.AtLevel(Monster(0, 20), 30);

        Assert.AreEqual(30, moved.Level);
        Assert.AreEqual(_stats.GetMinimumDamage(0, 30, 45, MonsterAttackClass.Melee) + 3, moved.DamageMinimum);
        Assert.AreEqual(_stats.GetMaximumDamage(0, 30, 45, MonsterAttackClass.Melee) + 5, moved.DamageMaximum);
        // The curve rounds once for the kind and once for the level.
        Assert.AreEqual(_stats.GetCloseDefence(0, 30, 45), moved.CloseDefence, 1);
    }

    [TestMethod]
    public void AKillPaysTheExperienceOfTheLevelItIsGiven()
    {
        var moved = Service.AtLevel(Monster(0, 27, xpBonus: 40), 18);

        Assert.AreEqual(18 * 60 + 40, moved.Xp);
        Assert.AreEqual(120, moved.JobXp);
    }

    [TestMethod]
    public void ItsKindStaysAsItWas()
    {
        var kind = Monster(0, 27);

        Service.AtLevel(kind, 18, maxHp: 900);

        Assert.AreEqual(27, kind.Level);
        Assert.AreEqual(975, kind.MaxHp);
    }

    [TestMethod]
    public void AnHpOfItsOwnReplacesThatOfTheLevel() =>
        Assert.AreEqual(2331, Service.AtLevel(Monster(0, 43), 40, maxHp: 2331).MaxHp);

    [TestMethod]
    public void AMonsterGivenItsOwnLevelKeepsItsHp() =>
        Assert.AreEqual((int)_stats.GetMaxHp(0, 43), Service.AtLevel(Monster(0, 43), 43).MaxHp);
}
