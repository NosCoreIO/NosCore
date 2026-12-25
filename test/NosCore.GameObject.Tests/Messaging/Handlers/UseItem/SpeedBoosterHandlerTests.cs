//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class SpeedBoosterHandlerTests
    {
        private TestWorld World;
        private const short BoosterVNum = 5119;
        private const short MountVNum = 1906;
        private const short BoostCardId = 336;

        private ClientSession _session;
        private BuffService _buffs;
        private ISpeedCalculationService _speed;
        private SpeedBoosterHandler _handler;
        private InventoryItemInstance _booster;
        private const short LowDebuff = 900;
        private const short HighDebuff = 901;
        private const short StartCardId = 853;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetItemCard(BoosterVNum)).Returns(new CardDto { CardId = BoostCardId });
            cards.Setup(c => c.GetCardBCards(BoostCardId)).Returns(new List<BCardDto>());
            cards.Setup(c => c.IsGrantedBy(BoostCardId, ItemEffectType.SpeedBooster)).Returns(true);
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _speed = World.Create<SpeedCalculationService>();
            World.Inject(_speed);
            _handler = World.Create<SpeedBoosterHandler>();
        }

        [TestMethod]
        public async Task OnFootTheBoosterIsKept()
        {
            GiveBoosters(1);

            await UseAsync();

            Assert.IsFalse(_buffs.HasBuff(_session.Character, BoostCardId));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
            var refusal = _session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.CanOnlyUseMounted, refusal.Message);
            Assert.AreEqual(SayColorType.Yellow, refusal.Type);
        }

        [TestMethod]
        public async Task AMountWithoutABoostKeepsTheBooster()
        {
            Mount(speed: 21, boost: 0, seconds: 0);
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(21, _session.Character.Speed);
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
        }

        [TestMethod]
        public async Task TheMountRunsFasterForItsBoostTimeAndTheBoosterIsUsedUp()
        {
            Mount(speed: 20, boost: 2, seconds: 3);
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(22, _session.Character.Speed);
            var buff = _buffs.GetActiveBuffs(_session.Character).Single(b => b.CardId == BoostCardId);
            Assert.AreEqual(3, (int)(buff.ExpiresAt - World.Clock.GetCurrentInstant()).TotalSeconds);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(BoosterVNum));
        }

        [TestMethod]
        public async Task ARestoringMountHealsByTheCharactersLevel()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 20, SpeedBoost = 3, SpeedBoostDuration = 5, SpeedBoostRestoresPerLevel = 15 });
            var character = _session.Character;
            character.Hp = 1;
            character.Mp = 1;
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(Math.Min(character.MaxHp, 1 + character.Level * 15), character.Hp);
            Assert.AreEqual(Math.Min(character.MaxMp, 1 + character.Level * 15), character.Mp);
        }

        [TestMethod]
        public async Task AHigherLevelRiderIsHealedMoreButNotPastTheMaximum()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 20, SpeedBoost = 3, SpeedBoostDuration = 5, SpeedBoostRestoresPerLevel = 15 });
            var character = _session.Character;
            character.Level = 10;
            character.Hp = character.MaxHp - 100;
            character.Mp = 1;
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(character.MaxHp, character.Hp);
            Assert.AreEqual(Math.Min(character.MaxMp, 151), character.Mp);
        }

        [TestMethod]
        public async Task AMountThatRestoresHpAloneLeavesMpAsItWas()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 20, SpeedBoost = 3, SpeedBoostDuration = 5, SpeedBoostRestoresHpPerLevel = 10 });
            var character = _session.Character;
            character.Hp = 1;
            character.Mp = 1;
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(Math.Min(character.MaxHp, 1 + character.Level * 10), character.Hp);
            Assert.AreEqual(1, character.Mp);
        }

        [TestMethod]
        public async Task AMountItsBoosterSlowsDownRidesSlowerForItsBoostTime()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 23, SpeedBoost = -4, SpeedBoostDuration = 10 });
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(19, _session.Character.Speed);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(BoosterVNum));
            World.Clock.Advance(Duration.FromSeconds(11));
            await _buffs.TickAsync(_session.Character);
            Assert.AreEqual(23, _speed.CalculateSpeed(_session.Character));
        }

        [TestMethod]
        public async Task AMountWithABuffOfItsOwnGivesItForTheCardsTime()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 21, SpeedBoost = 3, SpeedBoostDuration = 8, SpeedBoostStartCardId = StartCardId });
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetCard(StartCardId))
                .Returns(new CardDto { CardId = StartCardId, BuffType = BuffType.Good, Duration = 50 });
            GiveBoosters(1);

            await UseAsync();

            var buff = _buffs.GetActiveBuffs(_session.Character).Single(b => b.CardId == StartCardId);
            Assert.AreEqual(5, (int)(buff.ExpiresAt - World.Clock.GetCurrentInstant()).TotalSeconds);
            Assert.IsTrue(_buffs.HasBuff(_session.Character, BoostCardId));
        }

        [TestMethod]
        public async Task AMountWithoutABuffOfItsOwnGivesTheBoostAlone()
        {
            Mount(speed: 20, boost: 2, seconds: 3);
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(BoostCardId, _buffs.GetActiveBuffs(_session.Character).Single().CardId);
        }

        [TestMethod]
        public async Task ADodgingMountDodgesForAsLongAsItIsBoosted()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 20, SpeedBoost = 3, SpeedBoostDuration = 9, SpeedBoostDodgeChance = 90 });
            World.UseReal<IEquipmentStatsService, EquipmentStatsService>();
            var stats = World.Create<BattleStatsProvider>();
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(90, stats.GetStats(_session.Character).GuaranteedDodgeChance);
            World.Clock.Advance(Duration.FromSeconds(10));
            await _buffs.TickAsync(_session.Character);
            Assert.AreEqual(0, stats.GetStats(_session.Character).GuaranteedDodgeChance);
        }

        [TestMethod]
        public async Task AMountThatDoesNotDodgeGetsNoDodgeFromItsBoost()
        {
            Mount(speed: 20, boost: 2, seconds: 3);
            World.UseReal<IEquipmentStatsService, EquipmentStatsService>();
            var stats = World.Create<BattleStatsProvider>();
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(0, stats.GetStats(_session.Character).GuaranteedDodgeChance);
        }

        [TestMethod]
        public async Task AUnicornWithNowhereToLandKeepsTheBooster()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 22, SpeedBoostTeleportsRandomly = true });
            var random = World.Freeze<Mock<IRandomProvider>>();
            random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(1);
            _handler = World.Create<SpeedBoosterHandler>();
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
        }

        [TestMethod]
        public async Task ACleansingMountRemovesLowDebuffsOnly()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 21, SpeedBoost = 3, SpeedBoostDuration = 5, SpeedBoostRemovesDebuffsUpToLevel = 4 });
            var cards = World.Freeze<Mock<ICardCatalog>>();
            var low = new CardDto { CardId = LowDebuff, Level = 4, BuffType = BuffType.Bad, Duration = 600 };
            var high = new CardDto { CardId = HighDebuff, Level = 5, BuffType = BuffType.Bad, Duration = 600 };
            cards.Setup(c => c.GetCard(LowDebuff)).Returns(low);
            cards.Setup(c => c.GetCard(HighDebuff)).Returns(high);
            await _buffs.ApplyAsync(_session.Character, low, new List<BCardDto>(), null);
            await _buffs.ApplyAsync(_session.Character, high, new List<BCardDto>(), null);
            GiveBoosters(1);

            await UseAsync();

            Assert.IsFalse(_buffs.HasBuff(_session.Character, LowDebuff));
            Assert.IsTrue(_buffs.HasBuff(_session.Character, HighDebuff));
        }

        [TestMethod]
        public async Task AUnicornSkipsAWallAndLandsOnAWalkableCell()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 22, SpeedBoostTeleportsRandomly = true });
            var random = World.Freeze<Mock<IRandomProvider>>();
            random.SetupSequence(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(1).Returns(1).Returns(0).Returns(1);
            _handler = World.Create<SpeedBoosterHandler>();
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual((short)0, _session.Character.PositionX);
            Assert.AreEqual((short)1, _session.Character.PositionY);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(BoosterVNum));
        }

        [TestMethod]
        public async Task ADashingMountMovesTheRiderForwards()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 21, SpeedBoost = 2, SpeedBoostDuration = 3, SpeedBoostDashCells = 5 });
            await _session.Character.TeleportAsync(4, 0);
            _session.Character.Direction = 2;
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(((short)4, (short)5), (_session.Character.PositionX, _session.Character.PositionY));
        }

        [TestMethod]
        public async Task ADashStopsBeforeAWall()
        {
            Mount(new ItemDto { VNum = MountVNum, Speed = 21, SpeedBoost = 2, SpeedBoostDuration = 3, SpeedBoostDashCells = 5 });
            await _session.Character.TeleportAsync(6, 2);
            _session.Character.Direction = 3;
            GiveBoosters(1);

            await UseAsync();

            Assert.AreEqual(((short)4, (short)2), (_session.Character.PositionX, _session.Character.PositionY));
        }

        [TestMethod]
        public async Task ABoostedMountKeepsTheSecondBooster()
        {
            Mount(speed: 20, boost: 2, seconds: 3);
            GiveBoosters(2);
            await UseAsync();

            await UseAsync();

            Assert.AreEqual(22, _session.Character.Speed);
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CantUseTwice },
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task TheMountIsBackToItsOwnSpeedOnceTheBoostRunsOut()
        {
            Mount(speed: 20, boost: 2, seconds: 3);
            GiveBoosters(1);
            await UseAsync();

            World.Clock.Advance(Duration.FromSeconds(4));
            await _buffs.TickAsync(_session.Character);

            Assert.AreEqual(20, _speed.CalculateSpeed(_session.Character));
        }

        [TestMethod]
        public async Task ABoostWhereTheMountHidesItsRiderHidesThem()
        {
            HidingOn(_session.Character.MapInstance.Map.MapId);
            Mount(speed: 20, boost: 3, seconds: 5);
            GiveBoosters(1);

            await UseAsync();

            Assert.IsTrue(_buffs.HasEffect(_session.Character, BCardEffect.SpecialActionsHide));
        }

        [TestMethod]
        public async Task ABoostElsewhereLeavesTheRiderInSight()
        {
            HidingOn((short)(_session.Character.MapInstance.Map.MapId + 1));
            Mount(speed: 20, boost: 3, seconds: 5);
            GiveBoosters(1);

            await UseAsync();

            Assert.IsTrue(_buffs.HasBuff(_session.Character, BoostCardId));
            Assert.IsFalse(_buffs.HasEffect(_session.Character, BCardEffect.SpecialActionsHide));
        }

        [TestMethod]
        public async Task ATimedBoosterIsKeptAndCountsDownFromItsFirstUse()
        {
            Mount(speed: 20, boost: 2, seconds: 3);
            GiveBoosters(1, validSeconds: 24 * 3600);

            await UseAsync();

            var firstUse = World.Clock.GetCurrentInstant();
            Assert.AreEqual(22, _session.Character.Speed);
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
            Assert.AreEqual(firstUse + Duration.FromDays(1), _booster.ItemInstance.ItemDeleteTime);

            World.Clock.Advance(Duration.FromMinutes(5));
            await _buffs.RemoveAsync(_session.Character, BoostCardId);
            await UseAsync();

            Assert.IsTrue(_buffs.HasBuff(_session.Character, BoostCardId));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(BoosterVNum));
            Assert.AreEqual(firstUse + Duration.FromDays(1), _booster.ItemInstance.ItemDeleteTime);
        }

        [TestMethod]
        public async Task OnFootATimedBoosterDoesNotStartCountingDown()
        {
            GiveBoosters(1, validSeconds: 24 * 3600);

            await UseAsync();

            Assert.IsNull(_booster.ItemInstance.ItemDeleteTime);
        }

        private void HidingOn(short mapId)
        {
            World.Inject(new List<MountMapSpeedDto>
            {
                new() { MountMapSpeedId = 1, ItemVNum = MountVNum, MapId = mapId, Speed = 3, BoostHides = true },
            });
            _speed = World.Create<SpeedCalculationService>();
            World.Inject(_speed);
            _handler = World.Create<SpeedBoosterHandler>();
        }

        private void Mount(byte speed, byte boost, byte seconds) =>
            Mount(new ItemDto { VNum = MountVNum, Speed = speed, SpeedBoost = boost, SpeedBoostDuration = seconds });

        private void Mount(ItemDto mount)
        {
            World.ItemList.RemoveAll(i => i.VNum == MountVNum);
            World.ItemList.Add(mount);
            _speed = World.Create<SpeedCalculationService>();
            World.Inject(_speed);
            _handler = World.Create<SpeedBoosterHandler>();
            var character = _session.Character;
            character.Mount();
            character.VehicleSpeed = mount.Speed;
            character.VehicleVNum = MountVNum;
            character.Speed = _speed.CalculateSpeed(character);
        }

        private void GiveBoosters(short amount, long validSeconds = 0)
        {
            var item = new Item
            {
                VNum = BoosterVNum,
                Type = NoscorePocketType.Main,
                ItemType = ItemType.Special,
                Effect = ItemEffectType.SpeedBooster,
                ItemValidTime = validSeconds,
            };
            var instance = new ItemInstance(item) { Amount = amount };
            _booster = _session.Character.Hold(instance, NoscorePocketType.Main, 5);
        }

        private Task UseAsync() => _handler.HandleRoutedAsync(ItemUse.By(_session, _booster, mode: 1, slot: 5));
    }
}
