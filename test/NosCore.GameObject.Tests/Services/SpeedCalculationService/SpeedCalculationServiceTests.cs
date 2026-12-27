//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Extensions.Logging;
using Moq;
using NosCore.Algorithm.SpeedService;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.SpeedCalculationService
{
    [TestClass]
    public class SpeedCalculationServiceTests
    {
        private TestWorld World;
        private GameObject.Services.SpeedCalculationService.SpeedCalculationService SpeedCalculationService;
        private Mock<ISpeedService> SpeedService;
        private Mock<IBuffService> Buffs;
        private Mock<ICardCatalog> Catalog;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            SpeedService = World.Freeze<Mock<ISpeedService>>();
            SpeedService.SetupGet(s => s.MaxSpeedOnFoot).Returns(new SpeedService().MaxSpeedOnFoot);
            Buffs = World.Freeze<Mock<IBuffService>>();
            Buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(Array.Empty<BuffInstance>());
            Catalog = World.Freeze<Mock<ICardCatalog>>();
            Catalog.Setup(c => c.GetItemBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            SpeedCalculationService = World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>();
        }

        [TestMethod]
        [DataRow((int)CharacterClassType.Archer)]
        [DataRow((int)CharacterClassType.Mage)]
        [DataRow((int)CharacterClassType.Swordsman)]
        [DataRow((int)CharacterClassType.MartialArtist)]
        [DataRow((int)CharacterClassType.Adventurer)]
        public async Task DefaultSpeedIsClassSpeed(int characterClassInt)
        {
            var characterClass = (CharacterClassType)characterClassInt;
            SpeedService.Setup(x => x.GetSpeed(characterClass)).Returns((byte)characterClassInt);

            var character = (await World.CreateSessionAsync()).Character;
            character.Class = characterClass;

            var speed = SpeedCalculationService.CalculateSpeed(character);
            Assert.AreEqual((byte)characterClassInt, speed);
        }

        [TestMethod]
        [DataRow((int)CharacterClassType.Archer)]
        [DataRow((int)CharacterClassType.Mage)]
        [DataRow((int)CharacterClassType.Swordsman)]
        [DataRow((int)CharacterClassType.MartialArtist)]
        [DataRow((int)CharacterClassType.Adventurer)]
        public async Task VehicleSpeedOverridesDefaultSpeed(int characterClassInt)
        {
            var characterClass = (CharacterClassType)characterClassInt;
            SpeedService.Setup(x => x.GetSpeed(characterClass)).Returns((byte)characterClassInt);

            var character = (await World.CreateSessionAsync()).Character;
            character.Class = characterClass;
            // Both, because a mount sets both. Setting only VehicleSpeed described a state that
            // cannot happen, and the old null check happened to answer it correctly.
            character.Mount();
            character.VehicleSpeed = 50;

            var speed = SpeedCalculationService.CalculateSpeed(character);
            Assert.AreEqual(50, speed);
        }

        [TestMethod]
        [DataRow(MapInstanceType.SheepFarmInstance, 5)]
        [DataRow(MapInstanceType.DodgeMeteorInstance, 11)]
        [DataRow(MapInstanceType.BushiKingDefenceInstance, 13)]
        public async Task AMiniRaidGivesEveryoneItsOwnSpeed(MapInstanceType map, int expected)
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            character.MapInstance.MapInstanceType = map;
            Catalog.Setup(c => c.GetItemBCards(It.IsAny<short>())).Throws<InvalidOperationException>();

            Assert.AreEqual((byte)expected, SpeedCalculationService.CalculateSpeed(character));
        }

        // On foot VehicleSpeed is 0, not null - the component declares it as a plain byte. Reading
        // it whenever it "is not null" therefore answered 0 for everyone, and it went unnoticed
        // because nothing called this service.
        [TestMethod]
        public async Task OnFootTheVehicleSpeedIsIgnoredRatherThanReturnedAsZero()
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);

            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            character.Dismount();
            character.VehicleSpeed = (byte)0;

            Assert.AreEqual(12, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task HasteAddsItsSpeedAndASlowTakesItsAway()
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            Buffs.Setup(b => b.GetActiveBuffs(character)).Returns(new[]
            {
                Buff(28, Move(BCardEffect.MoveMovementSpeedIncreased, 2)),
                Buff(70, Move(BCardEffect.MoveMovementSpeedDecreased, 3)),
            });

            Assert.AreEqual(11, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task RainbowBlessingSpeedsUpOnlyInTheRainbowBattle()
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            Buffs.Setup(b => b.GetActiveBuffs(character)).Returns(new[]
            {
                Buff(739, new BCardDto
                {
                    Type = BCardEffect.RainbowBattleDamageAndSpeedBoost.Type(),
                    SubType = BCardEffect.RainbowBattleDamageAndSpeedBoost.SubType(), FirstData = 10, SecondData = 2,
                }),
            });

            Assert.AreEqual(12, SpeedCalculationService.CalculateSpeed(character));

            character.MapInstance.MapInstanceType = MapInstanceType.RainbowBattleInstance;

            Assert.AreEqual(14, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        [DataRow(BCardEffect.SummonedMonsterAttackMovementSpeedCapped, 0, 12)]
        [DataRow(BCardEffect.SummonedMonsterAttackMovementSpeedCapped, 4, 14)]
        [DataRow(BCardEffect.SummonedMonsterAttackMovementSpeedCapped, 20, 15)]
        [DataRow(BCardEffect.SummonedMonsterAttackMovementSpeedCappedNegated, 4, 10)]
        public async Task ASpeedCardGrowsAtEachIntervalUpToItsMaximum(BCardEffect effect, int seconds, int expected)
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            var buff = Buff(4329, new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = 1, SecondData = 3, ThirdData = 1 });
            Buffs.Setup(b => b.GetActiveBuffs(character)).Returns([buff with { PulsedUntil = buff.StartedAt + NodaTime.Duration.FromSeconds(seconds) }]);

            Assert.AreEqual(expected, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task APercentSlowCutsTheSpeedByItsShare()
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            Buffs.Setup(b => b.GetActiveBuffs(character)).Returns(new[]
            {
                Buff(9, Move(BCardEffect.MoveMoveSpeedDecreased, 50)),
            });

            Assert.AreEqual(6, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task APercentSlowLeavesTheFlatBonusesWhole()
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            Buffs.Setup(b => b.GetActiveBuffs(character)).Returns(new[]
            {
                Buff(9, Move(BCardEffect.MoveMoveSpeedDecreased, 50)),
                Buff(72, Move(BCardEffect.MoveMovementSpeedIncreased, 4)),
            });

            Assert.AreEqual(10, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task ARootedCharacterKeepsTheirSpeed()
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            Buffs.Setup(b => b.HasEffect(character, BCardEffect.MoveMovementImpossible)).Returns(true);

            Assert.AreEqual(12, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task AWornCostumeWithASpeedBonusRaisesTheSpeed()
        {
            const short costumeVNum = 4245;
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            Catalog.Setup(c => c.GetItemBCards(costumeVNum))
                .Returns(new[] { Move(BCardEffect.MoveMovementSpeedIncreased, 2) });
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            var item = new Item
            {
                VNum = costumeVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.CostumeSuit,
            };
            character.Hold(new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
                {
                    Amount = 1,
                    ItemVNum = costumeVNum,
                }, NoscorePocketType.Wear, (short)EquipmentType.CostumeSuit);

            Assert.AreEqual(14, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        [DataRow(false, 12)]
        [DataRow(true, 14)]
        public async Task ATitleAddsItsSpeedOnlyWhileItsEffectIsOn(bool active, int expected)
        {
            const short titleVNum = 13068;
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            Catalog.Setup(c => c.GetItemBCards(titleVNum))
                .Returns(new[] { Move(BCardEffect.MoveMovementSpeedIncreased, 2) });
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            character.Titles = [new TitleDto { TitleType = titleVNum, Visible = true, Active = active }];

            Assert.AreEqual(expected, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        [DataRow(false, 12)]
        [DataRow(true, 15)]
        public async Task TheDesertRobeOnlySpeedsUpAHiddenCharacter(bool hidden, int expected)
        {
            const short robeVNum = 4321;
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            Catalog.Setup(c => c.GetItemBCards(robeVNum))
                .Returns(new[] { Move(BCardEffect.MoveSpeedWhileHiddenIncreased, 3) });
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            Buffs.Setup(b => b.HasEffect(character, BCardEffect.SpecialActionsHide)).Returns(hidden);
            var item = new Item
            {
                VNum = robeVNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.CostumeSuit,
            };
            character.Hold(new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
                {
                    Amount = 1,
                    ItemVNum = robeVNum,
                }, NoscorePocketType.Wear, (short)EquipmentType.CostumeSuit);

            Assert.AreEqual(expected, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        [DataRow(true, 13)]
        [DataRow(false, 12)]
        public async Task AWornSpecialistCardAddsItsSpeedOnlyWhileTransformed(bool transformed, int expected)
        {
            SpeedService.Setup(x => x.GetSpeed(CharacterClassType.Archer)).Returns((byte)12);
            var character = (await World.CreateSessionAsync()).Character;
            character.Class = CharacterClassType.Archer;
            var item = new Item
            {
                VNum = 903, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, Speed = 1,
            };
            character.Hold(new SpecialistInstance(item) { Amount = 1, ItemVNum = 903 },
                NoscorePocketType.Wear, (short)EquipmentType.Sp);
            if (transformed)
            {
                character.Transform();
            }

            Assert.AreEqual(expected, SpeedCalculationService.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task AMountRidesFasterOnAMapOfItsRegion()
        {
            const short mountVNum = 5232;
            var character = (await World.CreateSessionAsync()).Character;
            World.Inject(new List<MountMapSpeedDto>
            {
                new() { MountMapSpeedId = 1, ItemVNum = mountVNum, MapId = character.MapInstance.Map.MapId, Speed = 2 },
            });
            var service = World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>();
            character.Mount();
            character.VehicleVNum = mountVNum;
            character.VehicleSpeed = 21;

            Assert.AreEqual(23, service.CalculateSpeed(character));
        }

        [TestMethod]
        public async Task AMountRidesAtItsOwnSpeedOutsideItsRegion()
        {
            const short mountVNum = 5232;
            var character = (await World.CreateSessionAsync()).Character;
            World.Inject(new List<MountMapSpeedDto>
            {
                new() { MountMapSpeedId = 1, ItemVNum = mountVNum, MapId = (short)(character.MapInstance.Map.MapId + 1), Speed = 2 },
                new() { MountMapSpeedId = 2, ItemVNum = 5234, MapId = character.MapInstance.Map.MapId, Speed = 2 },
            });
            var service = World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>();
            character.Mount();
            character.VehicleVNum = mountVNum;
            character.VehicleSpeed = 21;

            Assert.AreEqual(21, service.CalculateSpeed(character));
        }

        private static BCardDto Move(BCardEffect effect, int value) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = value };

        private static BuffInstance Buff(short cardId, BCardDto bCard) =>
            new(cardId, BuffType.Good, null, NodaTime.Instant.MinValue, NodaTime.Instant.MaxValue, new[] { bCard });

        [TestMethod]
        public void DefaultMonsterSpeedIsNpcMonsterSpeed()
        {
            new Spec("Default monster speed is npc monster speed")
                .Then(MonsterSpeedShouldMatchNpcMonsterDto)
                .Execute();
        }

        private void MonsterSpeedShouldMatchNpcMonsterDto()
        {
            var charMock = new Mock<INonPlayableEntity>();
            charMock.SetupGet(x => x.NpcMonster).Returns(new NpcMonsterDto
            {
                Speed = 50
            });
            var speed = SpeedCalculationService.CalculateSpeed(charMock.Object);
            Assert.AreEqual(50, speed);
        }

        [TestMethod]
        [DataRow((byte)3, (short)0, 14, DisplayName = "transformed")]
        [DataRow((byte)0, (short)1100, 13, DisplayName = "in a skin")]
        [DataRow((byte)3, (short)1100, 16, DisplayName = "transformed over a skin")]
        [DataRow((byte)0, (short)1199, 11, DisplayName = "in a skin of another partner")]
        public async Task APartnerWalksTwoFasterThanItsDataAndItsCardAndSkinAddTheirSpeed(byte cardSpeed, short skin, int expected)
        {
            World.Inject<IItemCatalog>(new ItemCatalog(
            [
                new Item { VNum = 1103, ItemType = ItemType.Special, Effect = ItemEffectType.ApplySkinPartner, EffectValue = 317, Morph = 1100, Speed = 2 },
                new Item { VNum = 1141, ItemType = ItemType.Special, Effect = ItemEffectType.ApplySkinPartner, EffectValue = 318, Morph = 1199, Speed = 2 }
            ]));
            var character = (await World.CreateSessionAsync()).Character;
            var partner = TestMates.Partner(character.CharacterId);
            partner.NpcMonster.Speed = 9;
            partner.SpecialistSpeed = cardSpeed;
            partner.Skin = skin;
            await partner.SpawnAsync(character, character.MapInstance, 5, 5, World.Create<GameObject.Services.MateService.PartnerSkillCatalog>());

            var speed = World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>()
                .CalculateSpeed(partner.Entity.NotNull());

            Assert.AreEqual((byte)expected, speed);
        }
    }
}
