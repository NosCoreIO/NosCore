//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Tests.Services.BattleService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.GameObject.Services.FairyBeadService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.GameObject.Services.SpecialistHolderService;
using NodaTime;
using NodaTime.Testing;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Algorithm.FairyExperienceService;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.ItemInfoService
{
    [TestClass]
    public class ItemInfoServiceTests
    {
        private readonly List<EquipmentOptionDto> _options = new();
        private readonly List<SkillDto> _skills = new();
        private readonly Mock<ISpecialistHolderService> _holders = new();
        private readonly Mock<IFairyBeadService> _beads = new();
        private readonly Mock<IPartnerSkillCatalog> _partnerCards = new();
        private readonly FakeClock _clock = new(Instant.FromUtc(2026, 1, 1, 0, 0));
        private GameObject.Services.ItemInfoService.ItemInfoService _service;

        [TestInitialize]
        public void Setup()
        {
            var pointService = new SpecialistPointService();
            _service = new GameObject.Services.ItemInfoService.ItemInfoService(_skills,
                new SpExperienceService(), pointService, new SpecialistCardService(pointService),
                _holders.Object, _beads.Object, new FairyExperienceService(), RuneMock.Effects(), ShellMock.Upgrades(), _partnerCards.Object, new MateExperienceService(), _clock);
        }

        private static WearableInstance Wearable(Item item) =>
            new(item, new Mock<ILogger<WearableInstance>>().Object, TestLocalizers.Log);

        private T Info<T>(IItemInstance instance) where T : class
        {
            if (instance is WearableInstance wearable)
            {
                wearable.EquipmentOptions = _options.Where(o => o.WearableInstanceId == wearable.Id).ToList();
            }

            return _service.GenerateInfo(instance) as T ?? throw new AssertFailedException($"Expected a {typeof(T).Name}.");
        }

        [TestMethod]
        public void AWeaponShowsItsDamageWithTheInstanceBonusAdded()
        {
            var sword = Wearable(new Item
            {
                VNum = 21, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, Class = 2,
                LevelMinimum = 29, DamageMinimum = 86, DamageMaximum = 104, HitRate = 95, CriticalLuckRate = 6, Price = 12180
            });
            sword.Rare = 3;
            sword.Upgrade = 5;
            sword.DamageMinimum = 37;
            sword.DamageMaximum = 45;
            sword.HitRate = 41;

            PacketAssert.AreEqual(new EInfoWeaponPacket
            {
                Type = EInfoPacketType.WeaponDefault,
                ItemVNum = 21,
                Rare = 3,
                Upgrade = 5,
                LevelMinimum = 29,
                DamageMinimum = 123,
                DamageMaximum = 149,
                HitRate = 136,
                CriticalLuckRate = 6,
                Price = 12180,
                ShellOptions = [],
            }, Info<EInfoWeaponPacket>(sword));
        }

        [TestMethod]
        public void ALimitedCostumeHatIsShownAsLimited()
        {
            var hat = Wearable(new Item
            {
                VNum = 4115, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeHat
            });
            hat.IsLimited = true;

            var info = Info<EInfoCostumeHatPacket>(hat);

            Assert.AreEqual((short)4115, info.ItemVNum);
            Assert.IsTrue(info.IsLimited);
        }

        [TestMethod]
        public void AnOrdinaryWeaponIsNotShownAsLimited()
        {
            var sword = Wearable(new Item
            {
                VNum = 21, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, Class = 2
            });

            Assert.IsFalse(Info<EInfoWeaponPacket>(sword).IsLimited);
        }

        [TestMethod]
        public void AWeaponShowsItsPityGaugeLast()
        {
            var sword = Wearable(new Item
            {
                VNum = 21, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, Class = 2
            });
            sword.Upgrade = 10;
            sword.PityGauge = 35;

            Assert.AreEqual(35, Info<EInfoWeaponPacket>(sword).PityGauge);
        }

        [TestMethod]
        public void AnArmourShowsItsPityGaugeLast()
        {
            var armour = Wearable(new Item
            {
                VNum = 97, ItemType = ItemType.Armor, EquipmentSlot = EquipmentType.Armor
            });
            armour.Upgrade = 11;
            armour.PityGauge = 420;

            Assert.AreEqual(420, Info<EInfoArmorPacket>(armour).PityGauge);
        }

        [TestMethod]
        public void ABowIsShownAsARangedWeapon()
        {
            var bow = Wearable(new Item
            {
                VNum = 41, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, Class = 4, MaximumAmmo = 100
            });

            Assert.AreEqual(EInfoPacketType.MainWeaponArcher, Info<EInfoWeaponPacket>(bow).Type);
        }

        [TestMethod]
        public void AnArmourShowsItsDefences()
        {
            var armour = Wearable(new Item
            {
                VNum = 97, ItemType = ItemType.Armor, EquipmentSlot = EquipmentType.Armor, LevelMinimum = 27,
                CloseDefence = 58, DistanceDefence = 53, MagicDefence = 36, DefenceDodge = 118, Price = 11340
            });
            armour.Rare = 3;
            armour.Upgrade = 5;
            armour.CloseDefence = 25;
            armour.DistanceDefence = 23;
            armour.MagicDefence = 16;
            armour.BoundCharacterId = 7;

            PacketAssert.AreEqual(new EInfoArmorPacket
            {
                ItemVNum = 97,
                Rare = 3,
                Upgrade = 5,
                LevelMinimum = 27,
                CloseDefence = 83,
                DistanceDefence = 76,
                MagicDefence = 52,
                DefenceDodge = 118,
                Price = 11340,
                BoundCharacterId = 7,
                ShellOptions = [],
            }, Info<EInfoArmorPacket>(armour));
        }

        [TestMethod]
        public void GlovesShowTheirResistances()
        {
            var gloves = Wearable(new Item
            {
                VNum = 412, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.Gloves, LevelMinimum = 76,
                CloseDefence = 7, DistanceDefence = 12, MagicDefence = 5, DefenceDodge = 8, FireResistance = 42,
                LightResistance = 42, Price = 37468
            });
            gloves.Upgrade = 5;

            PacketAssert.AreEqual(new EInfoAccessoryPacket
            {
                Type = EInfoPacketType.Hat,
                ItemVNum = 412,
                LevelMinimum = 76,
                CloseDefence = 7,
                DistanceDefence = 12,
                MagicDefence = 5,
                DefenceDodge = 8,
                FireResistance = 42,
                LightResistance = 42,
                Price = 37468,
                Upgrade = 5,
            }, Info<EInfoAccessoryPacket>(gloves));
        }

        [TestMethod]
        public void AFairyShowsItsElementRateAndExperience()
        {
            var fairy = Wearable(new Item
            {
                VNum = 884, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Fairy, Element = ElementType.Fire, ElementRate = 30, MaxElementRate = 110, RequireBinding = true, IsTradable = true, Price = 500
            });
            fairy.ElementRate = 54;
            fairy.Xp = 2000;

            PacketAssert.AreEqual(new EInfoFairyPacket
            {
                ItemVNum = 884,
                Element = ElementType.Fire,
                ElementRate = 84,
                Experience = 2000,
                Price = 500,
                TradeRestriction = TradeRestriction.TradableUntilEquipped,
                Growth = FairyGrowth.MonstersToNextLevel,
                ExperienceLeft = 19318,
            }, Info<EInfoFairyPacket>(fairy));
        }

        [TestMethod]
        public void AFairyAtTheHighestLevelStillShowsItsExperience()
        {
            var fairy = Wearable(new Item { VNum = 884, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Fairy, ElementRate = 80, MaxElementRate = 110, IsTradable = true });
            fairy.ElementRate = 30;
            fairy.Xp = 88;

            PacketAssert.AreEqual(new EInfoFairyPacket
            {
                ItemVNum = 884,
                ElementRate = 110,
                Experience = 88,
                Growth = FairyGrowth.HighestLevelReached,
                ExperienceLeft = 36362,
            }, Info<EInfoFairyPacket>(fairy));
        }

        [TestMethod]
        public void AnUpgradedFairyListsItsOptionsNewestFirst()
        {
            var fairy = Wearable(new Item { VNum = 884, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Fairy });
            fairy.BoundCharacterId = 7;
            fairy.IsOvercharged = true;
            _options.Add(new EquipmentOptionDto { WearableInstanceId = fairy.Id, Position = 1, Level = 5, Type = 1, Value = 5000, IsLocked = true });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = fairy.Id, Position = 2, Level = 2, Type = 6, Value = 9 });

            PacketAssert.AreEqual(new EInfoFairyPacket
            {
                ItemVNum = 884,
                TradeRestriction = TradeRestriction.NotTradable,
                Growth = FairyGrowth.HighestLevelReached,
                ExperienceLeft = 50,
                BoundCharacterId = 7,
                IsOvercharged = true,
                OptionCount = 2,
                Options =
                [
                    new EInfoFairyOptionSubPacket { Level = 2, Type = 6, Value = 9 },
                    new EInfoFairyOptionSubPacket { Level = 5, IsLocked = true, Type = 1, Value = 5000 },
                ],
            }, Info<EInfoFairyPacket>(fairy));
        }

        [TestMethod]
        public void ARingListsItsCellonOptions()
        {
            var ring = Wearable(new Item
            {
                VNum = 511, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Ring, LevelMinimum = 30,
                MaxCellonLvl = 3, MaxCellon = 1, Price = 27300
            });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = ring.Id, Level = 2, Type = 1, Value = 120 });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = Guid.NewGuid(), Level = 1, Type = 3, Value = 9 });

            PacketAssert.AreEqual(new EInfoJewelryPacket
            {
                ItemVNum = 511,
                LevelMinimum = 30,
                MaxCellonLevel = 3,
                MaxCellon = 1,
                CellonOptionCount = 1,
                Price = 27300,
                CellonOptions = [new EInfoCellonOptionSubPacket { Type = 1, Level = 2, Value = 120 }],
            }, Info<EInfoJewelryPacket>(ring));
        }

        [TestMethod]
        public void ARingWithoutCellonsListsNone()
        {
            var ring = Wearable(new Item
            {
                VNum = 511, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Ring, LevelMinimum = 30,
                MaxCellonLvl = 3, MaxCellon = 1, Price = 27300
            });

            PacketAssert.AreEqual(new EInfoJewelryPacket
            {
                ItemVNum = 511,
                LevelMinimum = 30,
                MaxCellonLevel = 3,
                MaxCellon = 1,
                Price = 27300,
                CellonOptions = [],
            }, Info<EInfoJewelryPacket>(ring));
        }

        [TestMethod]
        public void AnItemWithoutADetailWindowGetsNoAnswer()
        {
            var potion = new ItemInstance(new Item { VNum = 1012, ItemType = ItemType.Potion });

            Assert.IsNull(_service.GenerateInfo(potion));
        }

        [TestMethod]
        public void AHatIsShownLikeGloves()
        {
            var hat = Wearable(new Item { VNum = 200, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.Hat, LevelMinimum = 1, CloseDefence = 1, Price = 40 });

            PacketAssert.AreEqual(new EInfoAccessoryPacket { ItemVNum = 200, LevelMinimum = 1, CloseDefence = 1, Price = 40 },
                Info<EInfoAccessoryPacket>(hat));
        }

        [TestMethod]
        public void AnUnwornCostumeShowsItsWholeValidityAndCanBeTraded()
        {
            var suit = Wearable(new Item
            {
                VNum = 187, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeSuit, LevelMinimum = 20,
                Price = 2400, ItemValidTime = 2592000, IsTradable = true
            });

            PacketAssert.AreEqual(new EInfoCostumePacket
            {
                ItemVNum = 187, LevelMinimum = 20, Price = 2400, TradeRestriction = TradeRestriction.None, RemainingHours = 720,
            }, Info<EInfoCostumePacket>(suit));
        }

        [TestMethod]
        public void ACostumeThatBindsOnWearSaysItCanBeTradedUntilEquipped()
        {
            var suit = Wearable(new Item
            {
                VNum = 187, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeSuit, IsTradable = true,
                RequireBinding = true
            });

            Assert.AreEqual(TradeRestriction.TradableUntilEquipped, Info<EInfoCostumePacket>(suit).TradeRestriction);
        }

        [TestMethod]
        public void AWornCostumeCountsDownAndIsBound()
        {
            var hat = Wearable(new Item
            {
                VNum = 186, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeHat, ItemValidTime = 2592000, IsTradable = true
            });
            hat.BoundCharacterId = 1;
            hat.ItemDeleteTime = _clock.GetCurrentInstant().Plus(Duration.FromHours(5)).Plus(Duration.FromMinutes(30));

            var info = Info<EInfoCostumeHatPacket>(hat);

            Assert.AreEqual(5, info.RemainingHours);
            Assert.AreEqual(TradeRestriction.NotTradable, info.TradeRestriction);
        }

        [TestMethod]
        public void AFusedCostumeNamesTheOneItLooksLike()
        {
            var suit = Wearable(new Item { VNum = 189, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeSuit });
            var hat = Wearable(new Item { VNum = 972, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.CostumeHat });
            suit.AppearanceVNum = 628;
            hat.AppearanceVNum = 988;

            Assert.AreEqual((short)628, Info<EInfoCostumePacket>(suit).AppearanceVNum);
            Assert.AreEqual((short)988, Info<EInfoCostumeHatPacket>(hat).AppearanceVNum);
        }

        [TestMethod]
        [DataRow(30L * 24 * 3600, 720)]
        [DataRow(0L, null)]
        public void AMaskShowsTheHoursItHasLeft(long validSeconds, int? hours)
        {
            var mask = Wearable(new Item { VNum = 4601, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.Mask, ItemValidTime = validSeconds });

            Assert.AreEqual(hours, Info<EInfoAccessoryPacket>(mask).RemainingHours);
        }

        [TestMethod]
        public void APermanentSkinShowsNoRemainingTime()
        {
            var skin = Wearable(new Item { VNum = 4270, ItemType = ItemType.Fashion, EquipmentSlot = EquipmentType.WeaponSkin });

            Assert.IsNull(Info<EInfoCostumeHatPacket>(skin).RemainingHours);
        }

        [TestMethod]
        public void AnAmuletShowsItsRemainingTimeInTenthsOfASecond()
        {
            var amulet = Wearable(new Item
            {
                VNum = 180, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Amulet, LevelMinimum = 10, ItemValidTime = 1800, Price = 3300
            });

            PacketAssert.AreEqual(new EInfoAmuletPacket { ItemVNum = 180, LevelMinimum = 10, RemainingTime = 18000, Price = 3300 },
                Info<EInfoAmuletPacket>(amulet));
        }

        [TestMethod]
        public void AMiniPetShowsItsRemainingHours()
        {
            var miniPet = Wearable(new Item
            {
                VNum = 8589, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.MiniPet, ItemValidTime = 7 * 24 * 3600, Price = 500
            });

            PacketAssert.AreEqual(new EInfoAmuletPacket { ItemVNum = 8589, RemainingHours = 168, Price = 500 },
                Info<EInfoAmuletPacket>(miniPet));
        }

        [TestMethod]
        public void AnEmptyHolderOnlySaysItIsEmpty()
        {
            var holder = new BoxInstance(new Item { VNum = 287, ItemType = ItemType.Box });
            _holders.Setup(h => h.IsSpecialistHolder(holder)).Returns(true);

            PacketAssert.AreEqual(new EInfoSpecialistHolderPacket { ItemVNum = 287 }, Info<EInfoSpecialistHolderPacket>(holder));
        }

        [TestMethod]
        public void AFullHolderShowsTheCardItKeeps()
        {
            var holder = new BoxInstance(new Item { VNum = 287, ItemType = ItemType.Box }) { HoldingVNum = 901 };
            _holders.Setup(h => h.IsSpecialistHolder(holder)).Returns(true);
            _holders.Setup(h => h.TakeOut(holder)).Returns(new SpecialistInstance(new Item
            {
                VNum = 901, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp, Morph = 1, FireResistance = 4
            })
            {
                SpLevel = 40, Xp = 1000, SlDamage = 30, SpDamage = 10,
            });

            var info = Info<EInfoSpecialistHolderPacket>(holder);

            Assert.IsTrue(info.IsFull);
            Assert.AreEqual((short)901, info.HoldingVNum);
            Assert.AreEqual((byte)40, info.SpLevel);
            Assert.AreEqual(19, info.SlHit);
            Assert.AreEqual((short)4, info.FireResistance);
            Assert.AreEqual((short)10, info.AttackPoints);
        }

        [TestMethod]
        public void AFairyBeadShowsItsFairyWithTheFairysGrowth()
        {
            var bead = new BoxInstance(new Item { VNum = 4194, ItemType = ItemType.Box }) { HoldingVNum = 254 };
            _beads.Setup(b => b.IsFairyBead(bead)).Returns(true);
            var fairy = Wearable(new Item { VNum = 254, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Fairy, ElementRate = 10 });
            fairy.ElementRate = 20;
            _beads.Setup(b => b.TakeOut(bead)).Returns(fairy);

            PacketAssert.AreEqual(new EInfoFairyBeadPacket { ItemVNum = 4194, IsFull = true, HoldingVNum = 254, ElementRate = 30,
                    IsRestored = false, IsOvercharged = false, OptionCount = 0, Options = [] },
                Info<EInfoFairyBeadPacket>(bead));
        }

        [TestMethod]
        public void AnEmptyPetBeadOnlyNamesItself()
        {
            var bead = new BoxInstance(new Item { VNum = 285, ItemType = ItemType.Box, ItemSubType = 0, Effect = (short)BoxItemEffectType.NosMateHolder });

            PacketAssert.AreEqual(new EInfoNosMateHolderPacket { ItemVNum = 285 }, Info<EInfoNosMateHolderPacket>(bead));
        }

        [TestMethod]
        public void AFullPetBeadShowsItsPetWithItsRating()
        {
            var bead = new BoxInstance(new Item { VNum = 285, ItemType = ItemType.Box, ItemSubType = 0, Effect = (short)BoxItemEffectType.NosMateHolder })
            {
                HoldingVNum = 2105, SpLevel = 35, SpDamage = 3, SpDefence = 2, HoldingStarRating = 4,
            };

            PacketAssert.AreEqual(new EInfoNosMateHolderPacket
            {
                ItemVNum = 285, IsFull = true, HoldingVNum = 2105, Level = 35, Xp = 0,
                XpMaximum = new MateExperienceService().GetPetExperience(35), AttackLevel = 3, DefenceLevel = 2, StarRating = 4,
            }, Info<EInfoNosMateHolderPacket>(bead));
        }

        [TestMethod]
        public void AFullPartnerBeadHasNoRating()
        {
            var bead = new BoxInstance(new Item { VNum = 286, ItemType = ItemType.Box, ItemSubType = 1, Effect = (short)BoxItemEffectType.NosMateHolder })
            {
                HoldingVNum = 2557, SpLevel = 42,
            };

            var info = Info<EInfoNosMateHolderPacket>(bead);

            Assert.AreEqual(new MateExperienceService().GetPartnerExperience(42), info.XpMaximum);
            Assert.IsNull(info.StarRating);
        }

        [TestMethod]
        public void AnEmptyPartnerHolderOnlySaysItIsEmpty()
        {
            var holder = new BoxInstance(new Item { VNum = 4801, ItemType = ItemType.Box, ItemSubType = 6 });
            _holders.Setup(h => h.IsPartnerSpecialistHolder(holder)).Returns(true);

            PacketAssert.AreEqual(new EInfoPartnerSpecialistHolderPacket { ItemVNum = 4801 },
                Info<EInfoPartnerSpecialistHolderPacket>(holder));
        }

        [TestMethod]
        public void AFullPartnerHolderShowsTheCardsSkillRanks()
        {
            var holder = new BoxInstance(new Item { VNum = 4801, ItemType = ItemType.Box, ItemSubType = 6 }) { HoldingVNum = 4324 };
            _holders.Setup(h => h.IsPartnerSpecialistHolder(holder)).Returns(true);
            var card = new SpecialistInstance(new Item
            {
                VNum = 4324, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp, ItemSubType = 4, Element = ElementType.Fire
            })
            {
                Upgrade = 2, SpDamage = 3, SpDark = 1,
                FirstPartnerSkillRank = SpPartnerRank.B, SecondPartnerSkillRank = SpPartnerRank.S,
            };
            _holders.Setup(h => h.TakeOut(holder)).Returns(card);
            _partnerCards.Setup(p => p.CardSkills(card))
                .Returns([new SkillDto { SkillVNum = 1235 }, new SkillDto { SkillVNum = 1236 }, new SkillDto { SkillVNum = 1237 }]);

            PacketAssert.AreEqual(new EInfoPartnerSpecialistHolderPacket
            {
                ItemVNum = 4801, IsFull = true, HoldingVNum = 4324, Element = ElementType.Fire,
                Skill1VNum = 1235, Skill1Rank = (byte)SpPartnerRank.B,
                Skill2VNum = 1236, Skill2Rank = (byte)SpPartnerRank.S,
                Skill3VNum = 1237, Skill3Rank = (byte)SpPartnerRank.NotIdentifiedYet,
                Upgrade = 2, AttackPoints = 3, DefencePoints = 0, CriticalDamageReductionPoints = 0, HpMpPoints = 0,
                FirePoints = 0, WaterPoints = 0, LightPoints = 0, DarkPoints = 1,
            }, Info<EInfoPartnerSpecialistHolderPacket>(holder));
        }

        [TestMethod]
        public void APartnerCardListsItsSkillsAndPoints()
        {
            var card = new SpecialistInstance(new Item
            {
                VNum = 4324, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp, ItemSubType = 4, LevelMinimum = 30, Speed = 2
            })
            {
                Upgrade = 1, SpDamage = 2, SpHp = 5,
            };
            _partnerCards.Setup(p => p.CardSkills(card)).Returns([new SkillDto { SkillVNum = 1235 }, new SkillDto { SkillVNum = 1237 }]);

            var info = Info<PslInfoPacket>(card);

            Assert.AreEqual((byte)30, info.LevelMinimum);
            Assert.AreEqual(1235, info.Skill1?.SkillId);
            Assert.AreEqual(1237, info.Skill2?.SkillId);
            Assert.IsNull(info.Skill3);
            Assert.AreEqual((byte)1, info.Upgrade);
            Assert.AreEqual((short)2, info.AttackPoints);
            Assert.AreEqual((short)5, info.HpMpPoints);
        }

        [TestMethod]
        public void ASpecialistCardShowsItsSkillsLevelAndSkillPoints()
        {
            for (short vnum = 822; vnum <= 833; vnum++)
            {
                _skills.Add(new SkillDto { SkillVNum = vnum, Class = 34, UpgradeType = 3, LevelMinimum = vnum == 833 ? (byte)50 : (byte)1 });
            }
            var card = new SpecialistInstance(new Item
            {
                VNum = 902, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp, Morph = 3,
                LevelJobMinimum = 35, ReputationMinimum = 7, SpType = 3, FireResistance = 3, WaterResistance = 11, LightResistance = 8
            })
            {
                SpLevel = 40,
                Upgrade = 3,
                Xp = 1234,
                SlDamage = 30,
            };

            PacketAssert.AreEqual(new SlInfoPacket
            {
                InventoryType = PocketType.Equipment,
                ItemVnum = 902,
                ItemMorph = 3,
                SpLevel = 40,
                LevelJobMinimum = 35,
                ReputationMinimum = 7,
                SpType = 3,
                FireResistance = 3,
                WaterResistance = 11,
                LightResistance = 8,
                Xp = 1234,
                SpXpData = 554000,
                Skills = [823, 824, 825, 826, 827, 828, 829, 830, 831, 832],
                TransportId = card.TransportId,
                FreeSpPoints = 45,
                SlHit = 19,
                Upgrade = 3,
            }, Info<SlInfoPacket>(card));
        }

        [TestMethod]
        public void ASpecialistCardShowsTheLevelsTheViewersGearAdds()
        {
            var card = new SpecialistInstance(new Item { VNum = 900, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp, Morph = 1 })
            {
                SpLevel = 1,
            };

            var info = _service.GenerateInfo(card, new SpecialistLevelBoost(2, 8, 13, 5)) as SlInfoPacket;

            Assert.AreEqual((2, 8, 13, 5), (info?.ShellHit, info?.ShellDefense, info?.ShellElement, info?.ShellHpMp));
        }

        [TestMethod]
        public void ASpecialistCardWithoutSkillsSendsNone()
        {
            var card = new SpecialistInstance(new Item { VNum = 900, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp, Morph = 1 })
            {
                SpLevel = 1,
            };

            Assert.IsEmpty(Info<SlInfoPacket>(card).Skills);
        }

        [TestMethod]
        public void AWeaponListsItsShellOptions()
        {
            var sword = Wearable(new Item
            {
                VNum = 299, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, LevelMinimum = 70, Price = 100
            });
            sword.ShellRarity = 5;
            sword.BoundCharacterId = 1;
            _options.Add(new EquipmentOptionDto { WearableInstanceId = sword.Id, Level = 2, Type = 15, Value = 12 });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = sword.Id, Level = 1, Type = 1, Value = 50 });

            PacketAssert.AreEqual(new EInfoWeaponPacket
            {
                ItemVNum = 299,
                LevelMinimum = 70,
                Price = 100,
                ShellRarity = 5,
                BoundCharacterId = 1,
                ShellOptionCount = 2,
                ShellOptions =
                [
                    new EInfoShellOptionSubPacket { Level = 1, Type = 1, Value = 50 },
                    new EInfoShellOptionSubPacket { Level = 2, Type = 15, Value = 12 },
                ],
            }, Info<EInfoWeaponPacket>(sword));
        }

        [TestMethod]
        public void AWeaponWithShellOptionsMatchesTheTracedInfo()
        {
            var dagger = Wearable(new Item
            {
                VNum = 4466, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.SecondaryWeapon, Class = 4,
                LevelMinimum = 10, DamageMinimum = 495, DamageMaximum = 560, HitRate = 480, CriticalLuckRate = 18,
                MaximumAmmo = 100, Price = 10000
            });
            dagger.Rare = 4;
            dagger.DamageMinimum = 56;
            dagger.DamageMaximum = 56;
            dagger.HitRate = 26;
            dagger.CriticalRate = 330;
            _options.Add(new EquipmentOptionDto { WearableInstanceId = dagger.Id, Level = 1, Type = 1, Value = 85 });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = dagger.Id, Level = 1, Type = 17, Value = 100 });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = dagger.Id, Level = 2, Type = 13, Value = 9 });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = dagger.Id, Level = 2, Type = 4, Value = 3 });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = dagger.Id, Level = 6, Type = 33, Value = 7 });
            _options.Add(new EquipmentOptionDto { WearableInstanceId = dagger.Id, Level = 10, Type = 38, Value = 3 });

            PacketAssert.AreEqual(new EInfoWeaponPacket
            {
                Type = EInfoPacketType.WeaponDefault,
                ItemVNum = 4466,
                Rare = 4,
                LevelMinimum = 10,
                DamageMinimum = 551,
                DamageMaximum = 616,
                HitRate = 506,
                CriticalLuckRate = 18,
                CriticalRate = 330,
                MaximumAmmo = 100,
                Price = 10000,
                ShellOptionCount = 6,
                ShellOptions =
                [
                    new EInfoShellOptionSubPacket { Level = 1, Type = 1, Value = 85 },
                    new EInfoShellOptionSubPacket { Level = 1, Type = 17, Value = 100 },
                    new EInfoShellOptionSubPacket { Level = 2, Type = 13, Value = 9 },
                    new EInfoShellOptionSubPacket { Level = 2, Type = 4, Value = 3 },
                    new EInfoShellOptionSubPacket { Level = 6, Type = 33, Value = 7 },
                    new EInfoShellOptionSubPacket { Level = 10, Type = 38, Value = 3 },
                ],
            }, Info<EInfoWeaponPacket>(dagger));
        }

        [TestMethod]
        public void AnArmourWithShellOptionsMatchesTheTracedInfo()
        {
            var armour = Wearable(new Item
            {
                VNum = 4635, ItemType = ItemType.Armor, EquipmentSlot = EquipmentType.Armor, LevelMinimum = 65,
                CloseDefence = 596, DistanceDefence = 669, MagicDefence = 667, DefenceDodge = 641, Price = 1400000
            });
            armour.Rare = 7;
            armour.CloseDefence = 102;
            armour.DistanceDefence = 74;
            armour.MagicDefence = 34;
            armour.DefenceDodge = 22;
            var options = new (byte Level, byte Type, int Value)[]
            {
                (1, 2, 39), (1, 18, 48), (2, 24, 7), (2, 10, 29), (3, 19, 82),
                (3, 1, 188), (4, 4, 19), (7, 31, 83), (12, 33, 31), (12, 37, 15),
            };
            foreach (var (level, type, value) in options)
            {
                _options.Add(new EquipmentOptionDto { WearableInstanceId = armour.Id, Level = level, Type = type, Value = value });
            }

            PacketAssert.AreEqual(new EInfoArmorPacket
            {
                ItemVNum = 4635,
                Rare = 7,
                LevelMinimum = 65,
                CloseDefence = 698,
                DistanceDefence = 743,
                MagicDefence = 701,
                DefenceDodge = 663,
                Price = 1400000,
                ShellOptionCount = 10,
                ShellOptions = options
                    .Select(o => new EInfoShellOptionSubPacket { Level = o.Level, Type = o.Type, Value = o.Value, IsArmor = true })
                    .ToList(),
            }, Info<EInfoArmorPacket>(armour));
        }

        [TestMethod]
        public void AShellShowsItsLevelRarityAndOptions()
        {
            var shell = Wearable(new Item
            {
                VNum = 565, ItemType = ItemType.Shell, EquipmentSlot = EquipmentType.MainWeapon, Price = 200
            });
            shell.Upgrade = 60;
            shell.Rare = 5;
            _options.Add(new EquipmentOptionDto { WearableInstanceId = shell.Id, Level = 1, Type = 1, Value = 50 });

            PacketAssert.AreEqual(new EInfoShellPacket
            {
                ItemVNum = 565,
                Level = 60,
                Rare = 5,
                Price = 200,
                ShellOptionCount = 1,
                ShellOptions = [new EInfoShellOptionSubPacket { Level = 1, Type = 1, Value = 50 }],
            }, Info<EInfoShellPacket>(shell));
        }
    }
}
