//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using Moq;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Tests.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Algorithm.SpPerfectionService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.EquipmentService
{
    // These tests defend something that did not happen at all: that what is worn counts.
    // CombatComponent is meant to hold the equipment statistics and nobody ever wrote into it, so
    // weapon and armour were decoration and one always fought as if bare-handed.
    //
    // The catalogue is local rather than the tests' shared one, which has no combat stats: these
    // need pieces with real numbers.
    [TestClass]
    public class EquipmentStatsServiceTests
    {
        private TestWorld World;
        private const short MainWeaponVnum = 900;
        private const short SecondaryWeaponVnum = 901;
        private const short ArmourVnum = 902;
        private const short HatVnum = 903;
        private const short FairyVnum = 904;
        private const short EnchantedGlovesVnum = 905;
        private const short SpecialistVnum = 906;
        private const short NecklaceVnum = 907;
        private const short WingSkinVnum = 908;
        private const short SkillPointMaskVnum = 909;
        private const short SkillPointTitleVnum = 9302;
        private const short TitleVnum = 9301;
        private const short OtherHatVnum = 910;

        private static readonly List<CardDto> ShellCards =
        [
            new() { CardId = 189, WeaponShellOption = WeaponShellOptionType.MinorBleeding },
            new() { CardId = 200, WeaponShellOption = WeaponShellOptionType.Freeze },
        ];

        private static readonly List<ItemDto> Catalog = new()
        {
            new Item
            {
                VNum = MainWeaponVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, DamageMinimum = 40, DamageMaximum = 60, HitRate = 12
            },
            new Item
            {
                VNum = SecondaryWeaponVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.SecondaryWeapon, DamageMinimum = 30, DamageMaximum = 50
            },
            new Item
            {
                VNum = ArmourVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Armor,
                EquipmentSlot = EquipmentType.Armor, CloseDefence = 20, DistanceDefence = 15, MagicDefence = 10
            },
            new Item
            {
                VNum = HatVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Hat, CloseDefence = 6, FireResistance = 12
            },
            new Item
            {
                VNum = OtherHatVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Hat
            },
            new Item
            {
                VNum = SkillPointMaskVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Mask
            },
            new Item
            {
                VNum = FairyVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Fairy, ElementRate = 30, Element = ElementType.Fire
            },
            // A piece with no stats of its own but declaring an effect: it tells the
            // two paths apart, because if the test used a piece with both there would be no telling
            // which of the two produced the number.
            new Item
            {
                VNum = EnchantedGlovesVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Gloves
            },
            new Item
            {
                VNum = SpecialistVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, FireResistance = 4, WaterResistance = 13
            },
            new Item
            {
                VNum = NecklaceVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Necklace, MaxCellon = 3, MaxCellonLvl = 10
            },
            new Item
            {
                VNum = WingSkinVnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.WingSkin
            },
        };

        // The effects are not in the item: NosCore.Data keeps the navigation collections
        // internal, so they arrive flat from the DAOs and the catalogue groups them. It is why
        // the service needs an ICardCatalog and the piece in its hand is not enough.
        private static readonly List<BCardDto> ItemEffects = new()
        {
            new BCardDto
            {
                ItemVNum = EnchantedGlovesVnum,
                Type = BCardEffect.DefenceAllIncreased.Type(),
                SubType = BCardEffect.DefenceAllIncreased.SubType(),
                FirstData = 25
            },
            new BCardDto
            {
                ItemVNum = TitleVnum,
                Type = BCardEffect.DefenceAllIncreased.Type(),
                SubType = BCardEffect.DefenceAllIncreased.SubType(),
                FirstData = 5
            },
            new BCardDto
            {
                ItemVNum = SkillPointTitleVnum,
                Type = BCardEffect.SpCardUpgradeAllSpecialistPointsIncreased.Type(),
                SubType = BCardEffect.SpCardUpgradeAllSpecialistPointsIncreased.SubType(),
                FirstData = 3
            },
            new BCardDto
            {
                ItemVNum = SkillPointMaskVnum,
                Type = BCardEffect.IncreaseSLElement.Type(),
                SubType = BCardEffect.IncreaseSLElement.SubType(),
                FirstData = 10
            },
            new BCardDto
            {
                ItemVNum = SkillPointMaskVnum,
                Type = BCardEffect.DecreaseSLDamage.Type(),
                SubType = BCardEffect.DecreaseSLDamage.SubType(),
                FirstData = 5
            },
            new BCardDto
            {
                ItemVNum = WingSkinVnum,
                Type = BCardEffect.DefenceAllIncreased.Type(),
                SubType = BCardEffect.DefenceAllIncreased.SubType(),
                FirstData = 10
            }
        };

        private static readonly List<EquipmentSetPieceDto> SetPieces = new()
        {
            new EquipmentSetPieceDto { EquipmentSetPieceId = 1, EquipmentSetId = 1, ItemVNum = HatVnum },
            new EquipmentSetPieceDto { EquipmentSetPieceId = 2, EquipmentSetId = 1, ItemVNum = OtherHatVnum },
            new EquipmentSetPieceDto { EquipmentSetPieceId = 3, EquipmentSetId = 1, ItemVNum = SkillPointMaskVnum },
        };

        private static readonly List<BCardDto> SetEffects = new()
        {
            new BCardDto
            {
                EquipmentSetId = 1,
                Type = BCardEffect.ItemAttackIncreased.Type(),
                SubType = BCardEffect.ItemAttackIncreased.SubType(),
                FirstData = 5
            },
        };

        private EquipmentStatsService _service;
        private ClientSession _session;
        private IItemGenerationService _items;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _items = World.CreateItemGenerator(Catalog);
            _service = new EquipmentStatsService(new CardCatalog(ShellCards, ItemEffects, new List<ItemDto>()),
                new EquipmentSetCatalog([new EquipmentSetDto { EquipmentSetId = 1 }], SetPieces, SetEffects, Catalog),
                new SpecialistCardService(new SpecialistPointService()), new SpPerfectionService(), RuneMock.Effects(), ShellMock.Upgrades());

        }

        /// <summary>
        /// Creates a piece with the real generator and puts it in the given slot. Going through the
        /// generator rather than building the instance by hand is the only way to have an object that
        /// behaves as it does in production.
        /// </summary>
        private IItemInstance Wear(EquipmentType slot, short vnum)
        {
            var item = _items.Create(vnum, 1);
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(item, _session.Character.CharacterId),
                NoscorePocketType.Wear, (short)slot);
            return item;
        }

        private static void AddOption(IItemInstance piece, CellonType type, int value) => AddOption(piece, (byte)type, value);

        private static void AddOption(IItemInstance piece, WeaponShellOptionType type, int value) => AddOption(piece, (byte)type, value);

        private static void AddOption(IItemInstance piece, ArmorShellOptionType type, int value) => AddOption(piece, (byte)type, value);

        private static void AddOption(IItemInstance piece, byte type, int value)
        {
            var wearable = (WearableInstance)piece;
            wearable.EquipmentOptions =
            [
                .. wearable.EquipmentOptions ?? [],
                new EquipmentOptionDto { Id = Guid.NewGuid(), WearableInstanceId = piece.Id, Level = 1, Type = type, Value = value },
            ];
        }

        private int SetBonuses() =>
            (_service.Resolve(_session.Character).BCards ?? []).Count(b => b.Effect() == BCardEffect.ItemAttackIncreased);

        [TestMethod]
        [DataRow(HatVnum)]
        [DataRow(OtherHatVnum)]
        public void ASetCountsOnceEverySlotItCoversIsWorn(short hat)
        {
            Wear(EquipmentType.Hat, hat);
            Assert.AreEqual(0, SetBonuses());

            Wear(EquipmentType.Mask, SkillPointMaskVnum);
            Assert.AreEqual(1, SetBonuses());
        }

        [TestMethod]
        public void ASetStopsCountingWhenAPieceComesOff()
        {
            var hat = Wear(EquipmentType.Hat, HatVnum);
            Wear(EquipmentType.Mask, SkillPointMaskVnum);

            _session.Character.Inventory.Remove(hat.Id, out _);

            Assert.AreEqual(0, SetBonuses());
        }

        [TestMethod]
        public void NothingWornMeansNoBonus()
        {
            Assert.AreEqual(EquipmentStats.None, _service.Resolve(_session.Character));
        }

        [TestMethod]
        public void TheTitleWhoseEffectIsActiveAddsItsEffects()
        {
            _session.Character.Titles.Add(new TitleDto { Id = Guid.NewGuid(), TitleType = TitleVnum, Active = true });

            var bcard = _service.Resolve(_session.Character).BCards.Single();

            Assert.AreEqual(TitleVnum, bcard.ItemVNum);
        }

        [TestMethod]
        public void AnOwnedTitleWithoutItsEffectActiveAddsNothing()
        {
            _session.Character.Titles.Add(new TitleDto { Id = Guid.NewGuid(), TitleType = TitleVnum, Visible = true });

            Assert.AreEqual(EquipmentStats.None, _service.Resolve(_session.Character));
        }

        [TestMethod]
        public void TheMainWeaponFeedsTheMeleeProfile()
        {
            Wear(EquipmentType.MainWeapon, MainWeaponVnum);

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(40, stats.MinHit);
            Assert.AreEqual(60, stats.MaxHit);
            Assert.AreEqual(12, stats.HitRate);
        }

        [TestMethod]
        public void TheMainWeaponDoesNotFeedTheRangedProfile()
        {
            // The three profiles do not mix: it is what lets an archer have different numbers
            // from a swordsman at the same level.
            Wear(EquipmentType.MainWeapon, MainWeaponVnum);

            Assert.AreEqual(0, _service.Resolve(_session.Character).MinDistance);
        }

        [TestMethod]
        public void TheSecondaryWeaponFeedsTheRangedProfile()
        {
            Wear(EquipmentType.SecondaryWeapon, SecondaryWeaponVnum);

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(30, stats.MinDistance);
            Assert.AreEqual(50, stats.MaxDistance);
            Assert.AreEqual(0, stats.MinHit, "And it does not touch melee");
        }

        [TestMethod]
        public void ArmourFeedsTheDefences()
        {
            Wear(EquipmentType.Armor, ArmourVnum);

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(20, stats.CloseDefence);
            Assert.AreEqual(15, stats.DistanceDefence);
            Assert.AreEqual(10, stats.MagicDefence);
        }

        [TestMethod]
        public void OtherPiecesAddDefencesAndResistances()
        {
            Wear(EquipmentType.Hat, HatVnum);

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(6, stats.CloseDefence);
            Assert.AreEqual(12, stats.FireResistance);
            Assert.AreEqual(0, stats.MinHit, "A hat deals no damage");
        }

        [TestMethod]
        public void PiecesStack()
        {
            Wear(EquipmentType.Armor, ArmourVnum);
            Wear(EquipmentType.Hat, HatVnum);

            Assert.AreEqual(26, _service.Resolve(_session.Character).CloseDefence);
        }

        [TestMethod]
        public void TheFairyBringsTheElementRate()
        {
            Wear(EquipmentType.Fairy, FairyVnum);

            Assert.AreEqual(30, _service.Resolve(_session.Character).ElementRate);
        }

        // Elemental damage only flows when the attacker has an element, and a character's is its
        // fairy's: without it every element rate, fairy or specialist, was dead weight.
        [TestMethod]
        public void TheFairyGivesTheCharacterItsAttackElement()
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns(new List<BuffInstance>());
            var provider = BattleStats.Provider(buffs.Object, _service);

            Assert.AreEqual(0, provider.GetStats(_session.Character).Element);
            Wear(EquipmentType.Fairy, FairyVnum);

            Assert.AreEqual((byte)ElementType.Fire, provider.GetStats(_session.Character).Element);
        }

        [TestMethod]
        public void AnEffectOnTheFairysElementWaitsForAFairy()
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>
            {
                new(CardId: 4408, BuffType: BuffType.Good, Caster: null,
                    StartedAt: Instant.MinValue, ExpiresAt: Instant.MaxValue,
                    BCards: new[]
                    {
                        new BCardDto
                        {
                            Type = BCardEffect.IncreaseFairyElement.Type(),
                            SubType = BCardEffect.IncreaseFairyElement.SubType(),
                            FirstData = 5,
                        },
                    }),
            });
            var provider = BattleStats.Provider(buffs.Object, _service);

            Assert.AreEqual(0, provider.GetStats(_session.Character).ElementRate);
            Wear(EquipmentType.Fairy, FairyVnum);

            Assert.AreEqual(35, provider.GetStats(_session.Character).ElementRate);
        }

        [TestMethod]
        public void AWeaponInTheBagCountsForNothing()
        {
            var item = _items.Create(MainWeaponVnum, 1);
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(item, _session.Character.CharacterId),
                NoscorePocketType.Equipment);

            Assert.AreEqual(EquipmentStats.None, _service.Resolve(_session.Character));
        }
        [TestMethod]
        public void AWornPieceCarriesItsDeclaredEffects()
        {
            Wear(EquipmentType.Gloves, EnchantedGlovesVnum);

            var effects = _service.Resolve(_session.Character).BCards;

            Assert.AreEqual(1, effects.Count);
            Assert.AreEqual(BCardType.CardType.Defence, effects[0].Type);
            Assert.AreEqual(25, effects[0].FirstData);
        }

        [TestMethod]
        public void AWornWingSkinCarriesItsDeclaredEffects()
        {
            Wear(EquipmentType.WingSkin, WingSkinVnum);

            var effects = _service.Resolve(_session.Character).BCards;

            Assert.AreEqual(1, effects.Count);
            Assert.AreEqual(10, effects[0].FirstData);
        }

        [TestMethod]
        public void NothingWornMeansNoEffects()
        {
            Assert.AreEqual(0, _service.Resolve(_session.Character).BCards.Count);
        }

        // The effects have to reach the combat stats, not just the list. Collecting them and
        // then dropping them is the failure this defends against: it raises nothing, the gloves
        // look right in the inventory, and the 25% defence they promise is never applied.
        [TestMethod]
        public void AWornEffectReachesTheCombatStats()
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns(new List<BuffInstance>());
            var provider = BattleStats.Provider(buffs.Object, _service);

            var bare = provider.GetStats(_session.Character).Defence;
            Wear(EquipmentType.Gloves, EnchantedGlovesVnum);
            var gloved = provider.GetStats(_session.Character).Defence;

            Assert.AreEqual(bare + 25, gloved);
        }

        // This defends the case where being wrong makes no noise: a piece with stats but
        // no effects must not invent any, and a piece with effects but no stats must
        // not vanish from the count. Without this check a badly built catalogue would pass
        // unnoticed, because it raises no exception.
        [TestMethod]
        public void EffectsAndFlatStatsAreSeparateRoads()
        {
            Wear(EquipmentType.Armor, ArmourVnum);
            Wear(EquipmentType.Gloves, EnchantedGlovesVnum);

            var gear = _service.Resolve(_session.Character);

            Assert.AreEqual(20, gear.CloseDefence, "l'armatura porta la sua difesa piatta");
            Assert.AreEqual(1, gear.BCards.Count, "i guanti portano il loro effetto, l'armatura no");
        }

        private SpecialistInstance WearSpecialist()
        {
            var card = (SpecialistInstance)_items.Create(SpecialistVnum, 1);
            card.DamageMinimum = 30;
            card.DamageMaximum = 45;
            card.CloseDefence = 18;
            card.SpWater = 5;
            card.ElementRate = 10;
            card.SpElement = 7;
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(card, _session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.Sp);
            return card;
        }

        [TestMethod]
        public void AWornSpecialistCardCountsForNothingUntilTransformed()
        {
            WearSpecialist();
            _session.Character.TransformBack();

            Assert.AreEqual(EquipmentStats.None, _service.Resolve(_session.Character));
        }

        [TestMethod]
        public void TheSpecialistCardAddsItsStatsOnceTransformed()
        {
            WearSpecialist();
            _session.Character.Transform();

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(30, stats.MinHit);
            Assert.AreEqual(45, stats.MaxHit);
            Assert.AreEqual(30, stats.MinDistance, "The card's skills hit from range too");
            Assert.AreEqual(18, stats.CloseDefence);
            Assert.AreEqual(4, stats.FireResistance);
            Assert.AreEqual(18, stats.WaterResistance, "The card's own 13 plus 5 from perfection");
            Assert.AreEqual(17, stats.SpecialistElementRate);
            Assert.AreEqual(0, stats.ElementRate, "The card's element rate is kept apart from the fairy's");
        }

        [TestMethod]
        public void TheSpecialistElementRateReachesTheCombatStats()
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns(new List<BuffInstance>());
            var provider = BattleStats.Provider(buffs.Object, _service);
            WearSpecialist();
            _session.Character.Transform();

            Assert.AreEqual(17, provider.GetStats(_session.Character).ElementRateSp);
        }

        [TestMethod]
        public void AWornFairysOptionsBecomeEffectsForItsOwner()
        {
            var fairy = Wear(EquipmentType.Fairy, FairyVnum);
            AddOption(fairy, (byte)FairyOptionType.HpIncreased, 500);
            AddOption(fairy, (byte)FairyOptionType.DebuffResistance, 5);
            AddOption(fairy, (byte)FairyOptionType.PvpEnemyResistancesReduced, 8);

            var stats = _service.Resolve(_session.Character);

            CollectionAssert.AreEquivalent(new[]
            {
                (BCardEffect.MaxHpmpMaximumHpIncreased, 500, 0), (BCardEffect.DebuffResistanceNeverBadEffectChance, 4, 5)
            }, stats.BCards.NotNull().Select(b => (b.Effect(), (int)b.FirstData, (int)b.SecondData)).ToArray());
            Assert.AreEqual((-8, -8), (stats.PvpShell.EnemyFireResistance, stats.PvpShell.EnemyDarkResistance));
        }

        [TestMethod]
        [DataRow(FairyOptionType.MpIncreased, BCardEffect.MaxHpmpMaximumMpIncreased)]
        [DataRow(FairyOptionType.HpIncreasedPercent, BCardEffect.MaxHpmpIncreasesMaximumHp)]
        [DataRow(FairyOptionType.MpIncreasedPercent, BCardEffect.MaxHpmpIncreasesMaximumMp)]
        [DataRow(FairyOptionType.CriticalDamageTakenReduced, BCardEffect.CriticalDamageFromCriticalDecreased)]
        [DataRow(FairyOptionType.CriticalChanceTakenReduced, BCardEffect.CriticalReceivingDecreased)]
        [DataRow(FairyOptionType.DefenceIncreased, BCardEffect.DefenceAllIncreased)]
        [DataRow(FairyOptionType.DefenceIncreasedPercent, BCardEffect.DodgeAndDefencePercentDefenceIncreased)]
        [DataRow(FairyOptionType.CriticalDamageIncreased, BCardEffect.CriticalDamageIncreased)]
        [DataRow(FairyOptionType.CriticalChanceIncreased, BCardEffect.CriticalInflictingIncreased)]
        [DataRow(FairyOptionType.ExperienceIncreased, BCardEffect.ItemExpIncreased)]
        [DataRow(FairyOptionType.HeroExperienceIncreased, BCardEffect.IncreaseHeroXpReceived)]
        [DataRow(FairyOptionType.PvpDamageTakenReduced, BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp)]
        [DataRow(FairyOptionType.PvpAttackIncreased, BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp)]
        [DataRow(FairyOptionType.ResistancesIncreased, BCardEffect.ElementResistanceAllIncreased)]
        [DataRow(FairyOptionType.FairyElementIncreased, BCardEffect.IncreaseFairyElement)]
        [DataRow(FairyOptionType.AttackIncreased, BCardEffect.AttackPowerAllAttacksIncreased)]
        [DataRow(FairyOptionType.AttackIncreasedPercent, BCardEffect.IncreaseAllAttack)]
        [DataRow(FairyOptionType.GoldIncreased, BCardEffect.ItemIncreaseEarnedGold)]
        public void EachFairyOptionBecomesItsEffect(FairyOptionType option, BCardEffect effect)
        {
            AddOption(Wear(EquipmentType.Fairy, FairyVnum), (byte)option, 7);

            var card = _service.Resolve(_session.Character).BCards.NotNull().Single();

            Assert.AreEqual((effect, 7), (card.Effect(), (int)card.FirstData));
        }

        [TestMethod]
        public void AFairyBoundToSomeoneElseGivesNoneOfItsOptions()
        {
            var fairy = Wear(EquipmentType.Fairy, FairyVnum);
            fairy.BoundCharacterId = 999;
            AddOption(fairy, (byte)FairyOptionType.HpIncreased, 500);

            Assert.AreEqual(0, _service.Resolve(_session.Character).BCards.NotNull().Count);
        }

        [TestMethod]
        public void AWornJewelsCellonOptionsBecomeEffects()
        {
            var necklace = Wear(EquipmentType.Necklace, NecklaceVnum);
            AddOption(necklace, CellonType.Hp, 300);
            AddOption(necklace, CellonType.Mp, 250);
            AddOption(necklace, CellonType.HpRecovery, 20);
            AddOption(necklace, CellonType.MpRecovery, 25);
            AddOption(necklace, CellonType.CriticalDamageDecrease, 15);

            var effects = _service.Resolve(_session.Character).BCards
                .ToDictionary(b => b.Effect(), b => b.FirstData);

            Assert.AreEqual(300, effects[BCardEffect.MaxHpmpMaximumHpIncreased]);
            Assert.AreEqual(250, effects[BCardEffect.MaxHpmpMaximumMpIncreased]);
            Assert.AreEqual(20, effects[BCardEffect.RecoveryHpRecoveryIncreased]);
            Assert.AreEqual(25, effects[BCardEffect.RecoveryMpRecoveryIncreased]);
            Assert.AreEqual(15, effects[BCardEffect.CriticalDamageFromCriticalDecreased]);
        }

        [TestMethod]
        public void MpConsumptionOptionsAddUpAsAPercentage()
        {
            var necklace = Wear(EquipmentType.Necklace, NecklaceVnum);
            AddOption(necklace, CellonType.MpConsumption, 7);
            var ring = Wear(EquipmentType.Ring, NecklaceVnum);
            AddOption(ring, CellonType.MpConsumption, 5);

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(12, stats.MpConsumptionDecrease);
            Assert.AreEqual(0, stats.BCards.Count, "It is not an effect card");
        }

        [TestMethod]
        public void AJewelInTheBagGivesNoOption()
        {
            var necklace = _items.Create(NecklaceVnum, 1);
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(necklace, _session.Character.CharacterId),
                NoscorePocketType.Equipment);
            AddOption(necklace, CellonType.Hp, 300);

            Assert.AreEqual(0, _service.Resolve(_session.Character).BCards.Count);
        }

        [TestMethod]
        public void ACriticalDamageDecreaseReachesTheCombatStats()
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns(new List<BuffInstance>());
            var provider = BattleStats.Provider(buffs.Object, _service);
            var necklace = Wear(EquipmentType.Necklace, NecklaceVnum);
            AddOption(necklace, CellonType.CriticalDamageDecrease, 15);

            Assert.AreEqual(-15, provider.GetStats(_session.Character).CriticalDamageReceived);
        }

        [TestMethod]
        public void AWornWeaponsShellOptionsBecomeEffects()
        {
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(weapon, WeaponShellOptionType.EnhancedDamage, 80);
            AddOption(weapon, WeaponShellOptionType.IncreasedDamage, 9);
            AddOption(weapon, WeaponShellOptionType.IncreasedCriticalChance, 4);
            AddOption(weapon, WeaponShellOptionType.IncreasedFireElement, 60);
            AddOption(weapon, WeaponShellOptionType.IncreasedGold, 12);
            AddOption(weapon, WeaponShellOptionType.IncreasedCombatExperience, 6);
            AddOption(weapon, WeaponShellOptionType.IncreasedJobExperience, 7);
            AddOption(weapon, WeaponShellOptionType.IncreasedDamageToPlants, 3);

            var effects = _service.Resolve(_session.Character).BCards
                .ToDictionary(b => b.Effect(), b => b.FirstData);

            Assert.AreEqual(80, effects[BCardEffect.AttackPowerAllAttacksIncreased]);
            Assert.AreEqual(9, effects[BCardEffect.IncreaseAllAttack]);
            Assert.AreEqual(4, effects[BCardEffect.CriticalInflictingIncreased]);
            Assert.AreEqual(60, effects[BCardEffect.ElementFireIncreased]);
            Assert.AreEqual(12, effects[BCardEffect.ItemIncreaseEarnedGold]);
            Assert.AreEqual(6, effects[BCardEffect.ItemExpIncreased]);
            Assert.AreEqual(7, effects[BCardEffect.IncreaseJXpGain]);
            Assert.AreEqual(7, effects.Count, "Race damage is not an effect card");
        }

        [TestMethod]
        public void AWornArmoursShellOptionsBecomeEffects()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.EnhancedMeleeDefence, 70);
            AddOption(armour, ArmorShellOptionType.IncreasedOverallDefence, 15);
            AddOption(armour, ArmorShellOptionType.ReducedCriticalChanceReceived, 5);
            AddOption(armour, ArmorShellOptionType.IncreasedWaterResistance, 8);
            AddOption(armour, ArmorShellOptionType.IncreasedAllResistances, 3);

            var effects = _service.Resolve(_session.Character).BCards
                .ToDictionary(b => b.Effect(), b => b.FirstData);

            Assert.AreEqual(70, effects[BCardEffect.DefenceMeleeIncreased]);
            Assert.AreEqual(15, effects[BCardEffect.DodgeAndDefencePercentDefenceIncreased]);
            Assert.AreEqual(5, effects[BCardEffect.CriticalReceivingDecreased]);
            Assert.AreEqual(8, effects[BCardEffect.ElementResistanceWaterIncreased]);
            Assert.AreEqual(3, effects[BCardEffect.ElementResistanceAllIncreased]);
        }

        [TestMethod]
        public void BothWeaponsShellRecoveryOptionsAddUpPerKill()
        {
            var main = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(main, WeaponShellOptionType.HpRecoveryPerKill, 120);
            AddOption(main, WeaponShellOptionType.SpRecoveryPerKill, 30);
            var secondary = Wear(EquipmentType.SecondaryWeapon, SecondaryWeaponVnum);
            AddOption(secondary, WeaponShellOptionType.HpRecoveryPerKill, 80);
            AddOption(secondary, WeaponShellOptionType.MpRecoveryPerKill, 50);

            Assert.AreEqual(new KillRecovery(Hp: 200, Mp: 50, SpPoints: 30), _service.Resolve(_session.Character).KillRecovery);
        }

        [TestMethod]
        public void AWornWeaponsUndisturbedCastingShellOptionIsKept()
        {
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(weapon, WeaponShellOptionType.UndisturbedWhenCasting, 0);

            Assert.IsTrue(_service.Resolve(_session.Character).UninterruptedCasting);
        }

        [TestMethod]
        public void AWornArmoursDignityShellOptionIsKept()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.ReducedDignityLoss, 45);

            Assert.AreEqual(45, _service.Resolve(_session.Character).DignityLossReduction);
        }

        [TestMethod]
        public void AWornArmoursRecoveryShellOptionsRaiseRegeneration()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.IncreasedHpRecoveryWhileResting, 40);
            AddOption(armour, ArmorShellOptionType.IncreasedMpRecoveryWhileResting, 30);
            AddOption(armour, ArmorShellOptionType.IncreasedNaturalHpRecovery, 20);
            AddOption(armour, ArmorShellOptionType.IncreasedNaturalMpRecovery, 10);

            var stats = _service.Resolve(_session.Character);
            var effects = stats.BCards.ToDictionary(b => b.Effect(), b => b.FirstData);

            Assert.AreEqual(40, stats.RestingHpRecovery);
            Assert.AreEqual(30, stats.RestingMpRecovery);
            Assert.AreEqual(20, effects[BCardEffect.RecoveryHpRecoveryIncreased]);
            Assert.AreEqual(10, effects[BCardEffect.RecoveryMpRecoveryIncreased]);
        }

        [TestMethod]
        public void AWornArmoursProductionPointOptionBecomesItsEffect()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.ReducedProductionPointConsumption, 20);

            var effects = _service.Resolve(_session.Character).BCards.ToDictionary(b => b.Effect(), b => b.FirstData);

            Assert.AreEqual(20, effects[BCardEffect.DecreaseProductionPointConsume]);
        }

        [TestMethod]
        public void AWornArmoursFoodRecoveryOptionIsKept()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.IncreasedItemRecovery, 25);

            Assert.AreEqual(25, _service.Resolve(_session.Character).FoodRecoveryPercent);
        }

        [TestMethod]
        public void AWornArmoursPvpShellOptionsAreKeptForPlayerHits()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.PvpIncreasedOverallDefence, 20);
            AddOption(armour, ArmorShellOptionType.PvpDodgeMelee, 5);
            AddOption(armour, ArmorShellOptionType.PvpDodgeAll, 3);
            AddOption(armour, ArmorShellOptionType.PvpProtectionAgainstManaDamage, 0);

            Assert.AreEqual(new PvpShellStats(DefenceIncrease: 20, MeleeDodgeChance: 8, RangedDodgeChance: 3,
                MagicDodgeChance: 3, ProtectedFromManaDrain: true), _service.Resolve(_session.Character).PvpShell);
        }

        [TestMethod]
        public void AWornArmoursNegativeEffectShellOptionsNameTheirDebuffFamily()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.ReducedBleeding, 25);
            AddOption(armour, ArmorShellOptionType.ReducedAllBlackouts, 20);
            AddOption(armour, ArmorShellOptionType.ReducedFreeze, 15);
            AddOption(armour, ArmorShellOptionType.ReducedBind, 10);
            AddOption(armour, ArmorShellOptionType.ReducedHandOfDeath, 12);
            AddOption(armour, ArmorShellOptionType.ReducedBlind, 13);
            AddOption(armour, ArmorShellOptionType.ReducedShock, 14);
            AddOption(armour, ArmorShellOptionType.ReducedAllNegativeEffects, 5);

            var resistances = (_service.Resolve(_session.Character).DebuffFamilyResistances ?? Array.Empty<DebuffFamilyResistance>())
                .Select(r => (r.Family, r.MaxLevel, r.Percent)).ToList();

            CollectionAssert.AreEquivalent(new (DebuffFamily?, byte, int)[]
            {
                (DebuffFamily.Bleeding, 2, 25),
                (DebuffFamily.Blackout, byte.MaxValue, 20),
                (DebuffFamily.Freeze, 2, 15),
                (DebuffFamily.HandOfDeath, byte.MaxValue, 12),
                (DebuffFamily.Blind, byte.MaxValue, 13),
                (DebuffFamily.Shock, byte.MaxValue, 14),
                (null, byte.MaxValue, 5),
            }, resistances);
        }

        [TestMethod]
        public void AWornArmoursMinigameShellOptionRaisesTheRewards()
        {
            var armour = Wear(EquipmentType.Armor, ArmourVnum);
            AddOption(armour, ArmorShellOptionType.IncreasedMinigameRewards, 50);

            Assert.AreEqual(50, _service.Resolve(_session.Character).MinigameRewardPercent);
        }

        [TestMethod]
        public void AWornWeaponsPvpShellOptionsAreKeptForPlayerHits()
        {
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(weapon, WeaponShellOptionType.PvpIncreasedDamage, 8);
            AddOption(weapon, WeaponShellOptionType.PvpReducedEnemyDefence, 5);
            AddOption(weapon, WeaponShellOptionType.PvpReducedEnemyFireResistance, 6);
            AddOption(weapon, WeaponShellOptionType.PvpReducedEnemyAllResistances, 2);
            AddOption(weapon, WeaponShellOptionType.PvpAlwaysHit, 1);
            AddOption(weapon, WeaponShellOptionType.PvpDrainMp, 40);
            AddOption(weapon, WeaponShellOptionType.PvpIgnoreWaterResistance, 1);
            AddOption(weapon, WeaponShellOptionType.PvpDamageAtFifteenPercent, 12);

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(8, stats.BCards.Single(b => b.Effect() == BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp).FirstData);
            Assert.AreEqual(new PvpShellStats(EnemyDefenceReduction: 5, EnemyFireResistance: -8, EnemyWaterResistance: -2,
                EnemyLightResistance: -2, EnemyDarkResistance: -2, AlwaysHits: true, MpDrain: 40,
                IgnoresWaterResistance: true, OccasionalDamagePercent: 12), stats.PvpShell);
        }

        [TestMethod]
        public void AShellsReducedMpConsumptionAddsToTheJewels()
        {
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(weapon, WeaponShellOptionType.ReducedMpConsumption, 9);
            var necklace = Wear(EquipmentType.Necklace, NecklaceVnum);
            AddOption(necklace, CellonType.MpConsumption, 5);

            Assert.AreEqual(14, _service.Resolve(_session.Character).MpConsumptionDecrease);
        }

        [TestMethod]
        public void AShellsEnhancedDamageReachesTheCombatStats()
        {
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>()))
                .Returns(new List<BuffInstance>());
            var provider = BattleStats.Provider(buffs.Object, _service);
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(weapon, WeaponShellOptionType.EnhancedDamage, 80);
            var withShell = provider.GetStats(_session.Character).MinHit;
            ((WearableInstance)weapon).EquipmentOptions = null;

            Assert.AreEqual(80, withShell - provider.GetStats(_session.Character).MinHit);
        }

        [TestMethod]
        public void AShellInTheBagGivesNoOption()
        {
            var weapon = _items.Create(MainWeaponVnum, 1);
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(weapon, _session.Character.CharacterId),
                NoscorePocketType.Equipment);
            AddOption(weapon, WeaponShellOptionType.EnhancedDamage, 80);

            Assert.AreEqual(0, _service.Resolve(_session.Character).BCards.Count);
        }

        [TestMethod]
        public void AWeaponShellsSlOptionsRaiseTheTransformedCard()
        {
            var card = WearSpecialist();
            _session.Character.Transform();
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            var without = _service.Resolve(_session.Character);
            ((WearableInstance)weapon).EquipmentOptions = null;
            AddOption(weapon, WeaponShellOptionType.IncreasedSlDamage, 10);
            AddOption(weapon, WeaponShellOptionType.IncreasedSlAll, 10);

            var with = _service.Resolve(_session.Character);

            var cards = new SpecialistCardService(new SpecialistPointService());
            var raised = cards.GetBonus(card, new SpecialistLevelBoost(20, 10, 10, 10));
            var own = cards.GetBonus(card);
            Assert.AreEqual(without.MinHit + raised.Damage - own.Damage, with.MinHit);
            Assert.AreEqual(without.CloseDefence + raised.Defence - own.Defence, with.CloseDefence);
            Assert.IsTrue(with.MinHit > without.MinHit);
        }

        [TestMethod]
        public void AWornPiecesSkillPointEffectsRaiseTheTransformedCard()
        {
            var card = WearSpecialist();
            _session.Character.Transform();
            card.SlDamage = 20;
            var without = _service.Resolve(_session.Character);
            Wear(EquipmentType.Mask, SkillPointMaskVnum);

            var with = _service.Resolve(_session.Character);

            var cards = new SpecialistCardService(new SpecialistPointService());
            var raised = cards.GetBonus(card, new SpecialistLevelBoost(-5, 0, 10, 0));
            var own = cards.GetBonus(card);
            Assert.AreEqual(without.SpecialistElementRate + raised.ElementRate - own.ElementRate, with.SpecialistElementRate);
            Assert.AreEqual(without.MinHit + raised.Damage - own.Damage, with.MinHit);
            Assert.IsTrue(with.SpecialistElementRate > without.SpecialistElementRate);
            Assert.IsTrue(with.MinHit < without.MinHit);
        }

        [TestMethod]
        public void AnActiveTitlesAllPointsEffectRaisesEveryPointOfTheTransformedCard()
        {
            var card = WearSpecialist();
            _session.Character.Transform();
            card.SlDamage = 20;
            card.SlDefence = 20;
            var without = _service.Resolve(_session.Character);
            _session.Character.Titles.Add(new TitleDto { Id = Guid.NewGuid(), TitleType = SkillPointTitleVnum, Active = true });

            var with = _service.Resolve(_session.Character);

            var cards = new SpecialistCardService(new SpecialistPointService());
            var raised = cards.GetBonus(card, new SpecialistLevelBoost(3, 3, 3, 3));
            var own = cards.GetBonus(card);
            Assert.AreEqual(without.MinHit + raised.Damage - own.Damage, with.MinHit);
            Assert.AreEqual(without.CloseDefence + raised.Defence - own.Defence, with.CloseDefence);
            Assert.IsTrue(with.MinHit > without.MinHit);
        }

        [TestMethod]
        public void AHeldCardsAllPointsEffectRaisesTheTransformedCardsPoints()
        {
            WearSpecialist();
            _session.Character.Transform();
            const short wingsCard = 4277;
            _session.Character.BuffState().NotNull()[wingsCard] = new BuffInstance(wingsCard, BuffType.Good, null,
                Instant.MinValue, Instant.MaxValue,
                [
                    new BCardDto
                    {
                        Type = BCardEffect.SpCardUpgradeAllSpecialistPointsIncreased.Type(),
                        SubType = BCardEffect.SpCardUpgradeAllSpecialistPointsIncreased.SubType(),
                        FirstData = 1
                    }
                ]);

            Assert.AreEqual(new SpecialistLevelBoost(1, 1, 1, 1), _service.SpecialistLevelBoost(_session.Character));
        }

        [TestMethod]
        public void AWeaponShellsRaceOptionsBecomeRaceDamage()
        {
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(weapon, WeaponShellOptionType.IncreasedDamageToPlants, 12);
            AddOption(weapon, WeaponShellOptionType.IncreasedDamageToUndead, 7);

            var bonuses = _service.Resolve(_session.Character).RaceDamage;

            CollectionAssert.AreEquivalent(new[]
            {
                new RaceDamage(MonsterRace.LowLevel, (byte)MonsterRaceType.Plant, 12),
                new RaceDamage(MonsterRace.HighLevel, (byte)MonsterRaceType.Plant, 12),
                new RaceDamage(MonsterRace.Undead, null, 7),
            }, bonuses?.ToArray());
        }

        [TestMethod]
        public void BothWeaponsMapBossOptionsAddUp()
        {
            AddOption(Wear(EquipmentType.MainWeapon, MainWeaponVnum), WeaponShellOptionType.IncreasedDamageToMapBosses, 9);
            AddOption(Wear(EquipmentType.SecondaryWeapon, SecondaryWeaponVnum), WeaponShellOptionType.IncreasedDamageToMapBosses, 4);

            Assert.AreEqual(13, _service.Resolve(_session.Character).MapBossDamagePercent);
        }

        [TestMethod]
        public void AWeaponShellsDebuffOptionsBecomeChancesToInflictTheirCard()
        {
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            AddOption(weapon, WeaponShellOptionType.MinorBleeding, 4);
            AddOption(weapon, WeaponShellOptionType.Freeze, 2);

            var cards = _service.Resolve(_session.Character).BCards
                .Where(c => c.Effect() == BCardEffect.ChanceCausingXBuffOnEnemyOnAttack);

            CollectionAssert.AreEquivalent(new[] { "4 189", "2 200" },
                cards.Select(c => $"{c.FirstData} {c.SecondData}").ToArray());
        }

        [TestMethod]
        public void AnSlOptionStopsAtTheCardsMaximumLevel()
        {
            var card = WearSpecialist();
            card.SlDamage = 1000;
            var cards = new SpecialistCardService(new SpecialistPointService());

            Assert.AreEqual(cards.GetBonus(card).Damage, cards.GetBonus(card, new SpecialistLevelBoost(15, 0, 0, 0)).Damage);
        }

        [TestMethod]
        public void SlOptionsDoNothingUntilTransformed()
        {
            WearSpecialist();
            var weapon = Wear(EquipmentType.MainWeapon, MainWeaponVnum);
            var without = _service.Resolve(_session.Character);
            ((WearableInstance)weapon).EquipmentOptions = null;
            AddOption(weapon, WeaponShellOptionType.IncreasedSlAll, 10);

            Assert.AreEqual(without, _service.Resolve(_session.Character) with { BCards = without.BCards });
        }

        [TestMethod]
        public void SkillPointsSpentOnTheCardAddToTheTransformedStats()
        {
            var card = WearSpecialist();
            card.SlDamage = 10;
            card.SlDefence = 10;
            card.SlElement = 1;
            card.SlHp = 10;
            _session.Character.Transform();

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(30 + 50 + 5 + 10, stats.MinHit, "attack 10 adds 50, its first milestone 5, HP/MP 10 adds 10");
            Assert.AreEqual(18 + 10, stats.CloseDefence, "defence 10 adds 10");
            Assert.AreEqual(5, stats.DefenceDodge, "defence 10 adds 5 dodge");
            Assert.AreEqual(17 + 1 + 2, stats.SpecialistElementRate, "element 1 adds 1, its first milestone 2");
            Assert.AreEqual(10, stats.SpecialistHpMpPercent);
        }

        [TestMethod]
        public void PerfectionPointsAddToTheTransformedStats()
        {
            var card = WearSpecialist();
            card.SpDamage = 5;
            card.SpDefence = 3;
            card.SpHp = 2;
            _session.Character.Transform();

            var stats = _service.Resolve(_session.Character);

            Assert.AreEqual(30 + 50, stats.MinHit, "5 attack points add 50");
            Assert.AreEqual(45 + 50, stats.MaxHit);
            Assert.AreEqual(30 + 50, stats.MinDistance, "The card's skills hit from range too");
            Assert.AreEqual(18 + 30, stats.CloseDefence, "3 defence points add 30");
            Assert.AreEqual(30, stats.DistanceDefence);
            Assert.AreEqual(30, stats.MagicDefence);
            Assert.AreEqual(200, stats.SpecialistHp, "2 HP/MP points add 200 HP");
            Assert.AreEqual(200, stats.SpecialistMp, "and 200 MP");
        }

        [TestMethod]
        public void SkillPointsCountForNothingUntilTransformed()
        {
            var card = WearSpecialist();
            card.SlDamage = 10;
            _session.Character.TransformBack();

            Assert.AreEqual(EquipmentStats.None, _service.Resolve(_session.Character));
        }
    }
}
