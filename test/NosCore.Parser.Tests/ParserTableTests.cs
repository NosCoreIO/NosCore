//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Items;
using NosCore.Parser.Parsers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class ParserTableTests
    {
        [TestMethod]
        public void EverySealedTarotCardOpensIntoATarotCard()
        {
            var sealedCards = ItemEffects.ByVNum.Where(e => e.Value == ItemEffectType.SealedTarotCard).Select(e => e.Key).ToList();

            Assert.AreEqual(10, sealedCards.Count);
            foreach (var vnum in sealedCards)
            {
                Assert.AreEqual(ItemEffectType.TarotCard, ItemEffects.ByVNum[(short)ItemEffectValues.ByVNum[vnum]]);
            }
        }

        [TestMethod]
        public void ARangeOverlappingAListedItemIsRefused()
        {
            Assert.ThrowsExactly<ArgumentException>(() => new Dictionary<short, int> { [3] = 1 }.WithRange(1, 5, 0));
        }

        [TestMethod]
        public void EveryRaidGateRunsAScriptThatExists()
        {
            var folder = InstancesFolder();

            foreach (var (gate, script) in RaidGateScripts.All)
            {
                Assert.IsTrue(File.Exists(Path.Combine(folder, script + ".csx")), $"{gate} runs {script}, which has no script");
            }
        }

        [TestMethod]
        public void NoTwoRaidGatesRunTheSameScript()
        {
            Assert.AreEqual(RaidGateScripts.All.Count, RaidGateScripts.All.Values.Distinct().Count());
        }

        [TestMethod]
        public void ASingleFamilyBonusValueHoldsAtEveryLevel()
        {
            foreach (byte level in new byte[] { 0, 1, 4, 9 })
            {
                Assert.AreEqual((BCardEffect.MaxHpmpMaximumHpIncreased, 2500, 0), FamilyBonusCards.Of(FamilyBonus.MaxHp, level).Single());
            }
        }

        [TestMethod]
        [DataRow((byte)0, 3)]
        [DataRow((byte)1, 8)]
        [DataRow((byte)2, 12)]
        public void AFamilyBonusWithOneValuePerLevelGivesThatLevelsValue(byte level, int percent)
        {
            Assert.AreEqual((BCardEffect.DodgeAndDefencePercentDefenceIncreased, percent, 0),
                FamilyBonusCards.Of(FamilyBonus.ExplorerDefence, level).Single());
        }

        [TestMethod]
        public void AFamilyBonusLevelPastItsListGrantsNothing()
        {
            Assert.IsFalse(FamilyBonusCards.Of(FamilyBonus.ExplorerAttack, 3).Any());
        }

        [TestMethod]
        public void TheChampionXpBoostRaisesChampionExperienceReceived()
        {
            Assert.AreEqual((BCardEffect.IncreaseHeroXpReceived, 3, 0), FamilyBonusCards.Of(FamilyBonus.ChampionExperience, 0).Single());
        }

        [TestMethod]
        public void TheNosMateBoostRaisesResistancesAndHp()
        {
            CollectionAssert.AreEquivalent(
                new[] { (BCardEffect.ElementResistanceAllIncreased, 10, 0), (BCardEffect.MaxHpmpIncreasesMaximumHp, 10, 0) },
                FamilyBonusCards.Of(FamilyBonus.NosMateResistanceAndHp, 0).ToArray());
        }

        [TestMethod]
        [DataRow((byte)0, 10)]
        [DataRow((byte)1, 20)]
        public void TheAngelPreservationBonusGivesItsChanceAsTheItemsEffectValue(byte level, int percent)
        {
            Assert.AreEqual(percent, FamilyBonusCards.EffectValueOf(FamilyBonus.GuardianAngelPreservation, level));
        }

        [TestMethod]
        public void AFamilyBonusWithCardsHasNoEffectValue()
        {
            Assert.IsNull(FamilyBonusCards.EffectValueOf(FamilyBonus.MaxHp, 0));
        }

        [TestMethod]
        public void AFamilyBonusWithNoCardsGrantsNothing()
        {
            Assert.IsFalse(FamilyBonusCards.Of(FamilyBonus.CatacombsGold, 0).Any());
        }

        [TestMethod]
        [DataRow(FamilyBonus.DamageToDemons, BCardEffect.IncreaseDamageToDemon, 3)]
        [DataRow(FamilyBonus.DamageToAngels, BCardEffect.IncreaseDamageToAngel, 3)]
        [DataRow(FamilyBonus.DamageToHighLevelDragons, BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased, 2)]
        [DataRow(FamilyBonus.DamageToHighLevelDragonsFromAlzanor, BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased, 2)]
        public void ADamageBonusNamesTheMonstersItWorksOn(FamilyBonus bonus, BCardEffect effect, int percent)
        {
            Assert.AreEqual((effect, percent, 0), FamilyBonusCards.Of(bonus, 0).Single());
        }

        [TestMethod]
        public void AFamilyBonusKeepsItsSecondData()
        {
            Assert.AreEqual((BCardEffect.DebuffResistanceNeverBadEffectChance, 4, 3),
                FamilyBonusCards.Of(FamilyBonus.DebuffProtection, 0).Single());
        }

        [TestMethod]
        public void AFamilyBonusGrantsEveryCardItLists()
        {
            CollectionAssert.AreEquivalent(
                new[] { BCardEffect.CriticalInflictingIncreased, BCardEffect.AttackPowerMagicalAttacksIncreased },
                FamilyBonusCards.Of(FamilyBonus.CriticalChanceAndMagicAttack, 0).Select(c => c.Effect).ToArray());
        }

        [TestMethod]
        public void EveryFamilyBonusCardHasAValueForEachLevel()
        {
            foreach (var (bonus, cards) in FamilyBonusCards.All)
            {
                Assert.IsTrue(cards.Length > 0, $"{bonus} lists no card");
                Assert.IsTrue(cards.All(c => c.FirstDataByLevel.Length > 0), $"{bonus} has a card with no value");
            }
        }

        [TestMethod]
        public void AMedalGrantsOnlyTheBonusesItHas()
        {
            Assert.AreEqual((BCardEffect.ItemExpIncreased, 15), Medals.Bonuses(new Medal(Days: 30, Experience: 15)).Single());
            CollectionAssert.AreEqual(
                new[] { (BCardEffect.ItemExpIncreased, 30), (BCardEffect.ItemIncreaseEarnedGold, 20), (BCardEffect.IncreaseFameReceived, 20) },
                Medals.Bonuses(new Medal(Days: 3, Experience: 30, Gold: 20, Reputation: 20)).ToArray());
            Assert.IsFalse(Medals.Bonuses(new Medal(Days: 1, Experience: 0)).Any());
        }

        [TestMethod]
        public void EveryMedalLastsAndGrantsSomething()
        {
            foreach (var (vnum, medal) in Medals.All)
            {
                Assert.IsTrue(medal.Days > 0, $"medal {vnum} lasts no day");
                Assert.IsTrue(Medals.Bonuses(medal).Any(), $"medal {vnum} grants nothing");
            }
        }

        [TestMethod]
        public void UnlistedQuestPrizesTakeIdsBelowZeroThatNeverClash()
        {
            var ids = UnlistedQuestPrizes.All.Select(p => p.QuestRewardId).ToList();

            Assert.IsTrue(ids.All(id => id < 0));
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            Assert.AreEqual((short)-2007, new UnlistedQuestPrize(2007, default, 900).QuestRewardId);
        }

        [TestMethod]
        public void EverySummonDrawCanPickEachOfItsMonsters()
        {
            foreach (var (skill, draw) in SkillSummons.All)
            {
                Assert.IsTrue(draw.Length > 0 && draw.All(d => d.Weight > 0), $"skill {skill} has a monster it can never call");
                Assert.AreEqual(draw.Length, draw.Select(d => d.Monster).Distinct().Count(), $"skill {skill} lists a monster twice");
            }

            foreach (var (item, monsters) in ItemSummons.All)
            {
                Assert.IsTrue(monsters.Length > 0, $"item {item} summons nothing");
                Assert.AreEqual(monsters.Length, monsters.Distinct().Count(), $"item {item} lists a monster twice");
            }
        }

        [TestMethod]
        public void TheSealedVesselsReleaseThePinkJellyToTheSladeGolem()
        {
            var monsters = ItemSummons.All[1945];

            Assert.AreEqual(20, monsters.Length);
            Assert.AreEqual((short)1386, monsters.Min());
            Assert.AreEqual((short)1405, monsters.Max());
            CollectionAssert.AreEqual(monsters, ItemSummons.All[9057]);
        }

        [TestMethod]
        public void EveryMountScrollDrawsFromAtLeastOneMount()
        {
            foreach (var (vnum, scroll) in MountScrolls.All)
            {
                Assert.IsTrue(scroll.Mounts.Length > 0, $"scroll {vnum} has no mount");
                Assert.AreEqual(scroll.Mounts.Length, scroll.Mounts.Distinct().Count(), $"scroll {vnum} lists a mount twice");
            }
        }

        [TestMethod]
        public void EveryFullRestorePotionFillsABar()
        {
            Assert.IsTrue(FullRestorePotions.All.Values.All(p => p.Hp || p.Mp));
        }

        [TestMethod]
        public void EverySpecialPotionDoesMoreThanAddPoints()
        {
            Assert.IsTrue(SpecialPotions.All.Values.All(p => p.RestoresPercent > 0 || p.RemovesDebuffsUpToLevel > 0));
        }

        [TestMethod]
        public void EveryFamilyExperiencePrizeGrantsExperience()
        {
            Assert.IsTrue(FamilyExperiencePrizes.All.Values.All(fxp => fxp > 0));
        }

        [TestMethod]
        public void EveryRangedWeaponReloadsFromADifferentBox()
        {
            Assert.AreEqual(WeaponAmmunition.ByWeapon.Count, WeaponAmmunition.ByWeapon.Values.Distinct().Count());
        }

        private static string InstancesFolder()
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                var instances = Path.Combine(directory.FullName, "instances");
                if (Directory.Exists(instances) && Directory.EnumerateFiles(instances, "raid-*.csx").Any())
                {
                    return instances;
                }
            }

            throw new AssertFailedException("No instances folder above " + AppContext.BaseDirectory);
        }
    }
}
