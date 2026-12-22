//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Data.Enumerations.Battle;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CardActiveSkillLineTests
    {
        private const short SharpLance = 1462;

        private static readonly SkillInfo PiercingDragon = new(SkillVnum: 1731, CastId: 1, Cooldown: 0, AttackAnimation: 0,
            CastEffect: 0, Effect: 0, Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 8, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards:
            [
                Line(BCardEffect.ArmourPiercingCriticalChanceWhileActive, 50, SharpLance),
                Line(BCardEffect.ArmourPiercingCriticalDamageWhileActive, 40, SharpLance),
            ]);

        private static BCardDto Line(BCardEffect effect, int first, int second) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, AppliesToCaster = true };

        private static CombatStats CasterHolding(short cardId) => new()
        {
            CriticalChance = 5,
            CriticalRate = 70,
            Buffs = [new BuffInstance(CardId: cardId, BuffType: BuffType.Good, Caster: null, StartedAt: Instant.MinValue,
                ExpiresAt: Instant.MaxValue, BCards: [])],
        };

        [TestMethod]
        public void TheSkillCritsMoreWhileItsCasterHoldsTheNamedCard()
        {
            var stats = BattleStatsProvider.WithSkillBonuses(CasterHolding(SharpLance), PiercingDragon);

            Assert.AreEqual(55, stats.CriticalChance);
            Assert.AreEqual(110, stats.CriticalRate);
        }

        [TestMethod]
        public void TheSkillCritsAsUsualWithoutTheNamedCard()
        {
            var stats = BattleStatsProvider.WithSkillBonuses(CasterHolding(1), PiercingDragon);

            Assert.AreEqual(5, stats.CriticalChance);
            Assert.AreEqual(70, stats.CriticalRate);
        }
    }
}
