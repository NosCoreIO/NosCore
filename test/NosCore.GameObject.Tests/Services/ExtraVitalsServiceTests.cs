//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Battle;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.ExtraVitalsService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Tests.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services
{
    [TestClass]
    public class ExtraVitalsServiceTests
    {
        private const short SnackVNum = 2132;

        private TestWorld World;
        private ClientSession _session;
        private IExtraVitalsService _service;

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var player = Player;
            player.MaxHp = 680;
            player.Hp = 680;
            player.MaxMp = 630;
            player.Mp = 630;
            World.UseReal<IExtraVitalsService, ExtraVitalsService>();
            _service = World.Create<IExtraVitalsService>();
        }

        private static BCardDto Gives(BCardEffect effect, int amount, int percent) => new()
        {
            Type = effect.Type(), SubType = effect.SubType(), FirstData = amount, SecondData = percent,
        };

        private Task<bool> EatHp(int amount, int percent) => _service.FillAsync(Player, [Gives(BCardEffect.HpmpReceiveAdditionalHp, amount, percent)]);

        private Task<bool> EatMp(int amount, int percent) => _service.FillAsync(Player, [Gives(BCardEffect.HpmpReceiveAdditionalMp, amount, percent)]);

        private void Hold(int hp, int mp)
        {
            var player = Player;
            player.ExtraHp = hp;
            player.ExtraMp = mp;
        }

        [TestMethod]
        [DataRow(680, 680, 200, 20, 120)]
        [DataRow(5000, 5000, 200, 20, 200)]
        [DataRow(680, 45, 200, 20, 45)]
        public async Task ExtraHpIsHeldToAShareOfTheMaximumAndToTheHpLeft(int maxHp, int hp, int amount, int percent, int expected)
        {
            var player = Player;
            player.MaxHp = maxHp;
            player.Hp = hp;

            Assert.IsTrue(await EatHp(amount, percent));

            Assert.AreEqual(expected, player.ExtraHp);
            Assert.AreEqual(hp, player.Hp);
        }

        [TestMethod]
        [DataRow(256, 51)]
        [DataRow(630, 126)]
        [DataRow(4000, 200)]
        public async Task ExtraMpIsHeldToAShareOfTheMaximum(int maxMp, int expected)
        {
            var player = Player;
            player.MaxMp = maxMp;

            Assert.IsTrue(await EatMp(200, 20));

            Assert.AreEqual(expected, player.ExtraMp);
        }

        [TestMethod]
        public async Task ASnackTopsUpAPoolButAFullPoolTurnsItAway()
        {
            Hold(8, 0);

            Assert.IsTrue(await EatHp(200, 20));
            Assert.AreEqual(120, Player.ExtraHp);
            Assert.IsFalse(await EatHp(200, 20));
        }

        [TestMethod]
        public async Task ASnackNeverLowersThePool()
        {
            Hold(120, 0);
            var player = Player;
            player.Hp = 30;

            Assert.IsFalse(await EatHp(200, 20));

            Assert.AreEqual(120, player.ExtraHp);
        }

        [TestMethod]
        [DataRow(120, 42, 42, 70)]
        [DataRow(70, 52, 52, 8)]
        [DataRow(8, 89, 7, 0)]
        public async Task ABlowIsPaidOutOfTheExtraHpFirst(int pool, int damage, int covered, int left)
        {
            Hold(pool, 0);

            Assert.AreEqual(covered, await _service.CoverHpAsync(Player, damage));

            Assert.AreEqual(left, Player.ExtraHp);
        }

        [TestMethod]
        [DataRow(126, 10, 10, 114)]
        [DataRow(6, 10, 5, 0)]
        [DataRow(126, 0, 0, 126)]
        public async Task ASkillIsPaidOutOfTheExtraMpFirst(int pool, int cost, int covered, int left)
        {
            Hold(0, pool);

            Assert.AreEqual(covered, await _service.CoverMpAsync(Player, cost));

            Assert.AreEqual(left, Player.ExtraMp);
        }

        [TestMethod]
        public async Task WithoutAPoolNothingIsCoveredOrSent()
        {
            _session.LastPackets.Clear();

            Assert.AreEqual(0, await _service.CoverHpAsync(Player, 100));
            Assert.AreEqual(0, await _service.CoverMpAsync(Player, 100));

            Assert.IsEmpty(_session.LastPackets.OfType<GuriPacket>());
        }

        [TestMethod]
        public async Task ThePlayerIsToldWhatIsLeftOfBothPools()
        {
            Hold(120, 30);
            _session.LastPackets.Clear();

            await _service.CoverHpAsync(Player, 42);

            PacketAssert.AreEqual(new GuriPacket { Type = GuriPacketType.HPMPBonus, Argument = 70, SecondArgument = 30, EntityId = null },
                _session.LastPackets.OfType<GuriPacket>().Single());
        }

        [TestMethod]
        [DataRow(false, 70)]
        [DataRow(true, 45)]
        public async Task ABlowOnAPoolShowsItsFullDamageAndLeavesTheHp(bool onyxDragon, int left)
        {
            Hold(120, 0);
            World.Freeze<Mock<IBattleStatsProvider>>().Setup(s => s.GetStats(It.IsAny<IAliveEntity>())).Returns(new CombatStats());
            World.Freeze<Mock<IDamageCalculator>>()
                .Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
                .Returns(new DamageResult(42, SuPacketHitMode.SuccessAttack, onyxDragon));
            World.Inject(ManaShieldMock.Shieldless());
            World.Inject(ManaShieldMock.Armourless());

            var outcome = await World.Create<HitQueue>().EnqueueAsync(new HitRequest(World.SpawnMonster(1000, maxHp: 1000), Player,
                new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                    Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
                    Element: 0, MpCost: 0, BCards: []),
                IsPrimaryTarget: true, new TaskCompletionSource<HitOutcome>(), default));

            Assert.AreEqual(42, outcome.Damage);
            Assert.AreEqual(680, Player.Hp);
            Assert.AreEqual(left, Player.ExtraHp);
        }

        [TestMethod]
        public async Task ASkillsCostLeavesTheMpWhileThePoolLasts()
        {
            Hold(0, 6);

            await World.Create<SkillCastService>().SpendAsync(Player, new CharacterSkill
            {
                SkillVNum = 1,
                Skill = new SkillDto { SkillVNum = 1, CastId = 1 },
            }, 10);

            Assert.AreEqual(625, Player.Mp);
        }

        [TestMethod]
        [DataRow(12, SkillCastRefusal.None)]
        [DataRow(4, SkillCastRefusal.NotEnoughMp)]
        public void ExtraMpCountsTowardsWhatASkillCosts(int pool, SkillCastRefusal expected)
        {
            Hold(0, pool);
            var player = Player;
            player.Mp = 0;
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(It.IsAny<short>())).Returns([]);

            Assert.AreEqual(expected, World.Create<SkillCastService>().Check(player, new CharacterSkill
            {
                SkillVNum = 1,
                Skill = new SkillDto { SkillVNum = 1, CastId = 1, MpCost = 10 },
            }, out _));

            Assert.AreEqual(pool, Player.ExtraMp);
        }

        [TestMethod]
        [DataRow(0, 1)]
        [DataRow(120, 2)]
        public async Task ASnackIsUsedUpOnlyWhenThereIsRoom(int pool, int left)
        {
            Hold(pool, 0);
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetItemBCards(SnackVNum))
                .Returns([Gives(BCardEffect.HpmpReceiveAdditionalHp, 200, 20)]);
            var item = new Item { VNum = SnackVNum, Type = NoscorePocketType.Etc, ItemType = ItemType.Food };
            var snack = Player.Hold(new ItemInstance(item) { Amount = 2 }, NoscorePocketType.Etc, 0);

            await World.Create<ExtraVitalsFoodHandler>().HandleRoutedAsync(ItemUse.By(_session, snack, mode: 1, type: PocketType.Etc));

            Assert.AreEqual(left, Player.Inventory.CountItem(SnackVNum));
        }
    }
}
