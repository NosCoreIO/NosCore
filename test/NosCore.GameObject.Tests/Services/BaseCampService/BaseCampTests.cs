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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Act4;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BaseCampService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BaseCampService
{
    [TestClass]
    public class BaseCampTests
    {
        private const short AngelFlagVNum = 1446;
        private const short DemonFlagVNum = 1447;
        private const short ScrollVNum = 2311;
        private const short AngelCampVNum = 965;
        private const short DemonCampVNum = 966;

        private TestWorld World;
        private ClientSession _angel;
        private ClientSession _demon;
        private MapInstance _glacernon;
        private Mock<IMapChangeService> _mapChange;
        private BaseFlagHandler _flags;
        private BaseCampTeleportHandler _scrolls;
        private BaseCampFellHandler _fell;
        private GameObject.Services.BaseCampService.BaseCampService _camps;
        private InventoryItemInstance _item;
        private Func<Task> _whileStoring = () => Task.CompletedTask;
        private bool _saveFails;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.WorldConfiguration.Value.Act4Channel = true;
            _angel = await World.CreateSessionAsync();
            _demon = await World.CreateSessionAsync();
            _glacernon = World.GetBaseMap(TestWorld.TestMapId);
            _glacernon.IsAct4 = true;
            _glacernon.MapInstanceType = MapInstanceType.BaseMapInstance;
            _angel.Character.MapInstance = _glacernon;
            _demon.Character.MapInstance = _glacernon;
            _angel.Character.Faction = FactionType.Angel;
            _demon.Character.Faction = FactionType.Demon;
            _angel.Character.PositionX = 12;
            _angel.Character.PositionY = 14;
            World.Inject(new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = AngelCampVNum, MaxHp = 18000, Level = 85 },
                new() { NpcMonsterVNum = DemonCampVNum, MaxHp = 18000, Level = 85 },
            });
            var bag = World.Create<BagTransferService>();
            World.Freeze<Mock<IBagTransferService>>()
                .Setup(b => b.TakeOutAsync(It.IsAny<ClientSession>(), It.IsAny<InventoryItemInstance>(), It.IsAny<short>(), It.IsAny<Func<Task<bool>>>(), 0))
                .Returns((ClientSession session, InventoryItemInstance item, short amount, Func<Task<bool>> store, long _) =>
                    bag.TakeOutAsync(session, item, amount, async () =>
                    {
                        var stored = await store();
                        await _whileStoring();
                        return stored && !_saveFails;
                    }));
            _camps = World.Create<GameObject.Services.BaseCampService.BaseCampService>();
            World.Inject<IBaseCampService>(_camps);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _flags = World.Create<BaseFlagHandler>();
            _scrolls = World.Create<BaseCampTeleportHandler>();
            _fell = World.Create<BaseCampFellHandler>();
        }

        [TestMethod]
        public async Task AFlagBuildsTheCampWhereItsUserStands()
        {
            await new Spec("An angel planting the angel flag in Glacernon builds the angel camp at their feet")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .WhenAsync(TheAngelUsesIt)
                .Then(AnAngelCampShouldStandAt_, (short)12, (short)14)
                .And(TheItemShouldBeUsedUp)
                .And(TheDemonShouldBeTold_, Game18NConstString.AngelCampBuilt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlagOnlyWorksInGlacernon()
        {
            await new Spec("A flag used outside Glacernon builds nothing")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .And(TheAngelIsOutsideGlacernon)
                .WhenAsync(TheAngelUsesIt)
                .Then(TheAngelShouldBeTold_, Game18NConstString.OnlyGlacernon2)
                .And(NoCampShouldStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheFlagsSideCanPlantIt()
        {
            await new Spec("An angel cannot plant the demon flag")
                .Given(TheAngelHasA_, DemonFlagVNum)
                .WhenAsync(TheAngelUsesIt)
                .Then(TheAngelShouldBeTold_, Game18NConstString.OnlyYouCanCampFlag)
                .And(NoCampShouldStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondFlagAsksBeforeReplacingTheCamp()
        {
            await new Spec("A side that already has a camp is asked before a second flag replaces it")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, AngelFlagVNum)
                .WhenAsync(TheAngelUsesIt)
                .Then(TheAngelShouldBeAsked_, Game18NConstString.BuildCampAfterRemovingTheLast)
                .And(_CampsShouldStand, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmingReplacesTheCamp()
        {
            await new Spec("Confirming the second flag tears the old camp down and builds the new one")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, AngelFlagVNum)
                .And(TheAngelMovesTo_, (short)20, (short)22)
                .WhenAsync(TheAngelConfirms)
                .Then(_CampsShouldStand, 1)
                .And(AnAngelCampShouldStandAt_, (short)20, (short)22)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((byte)0, true, DisplayName = "asked first")]
        [DataRow((byte)1, false, DisplayName = "already confirmed")]
        public async Task TwoOfOneSideCannotPlantTheirCampAtOnce(byte mode, bool asked)
        {
            _demon.Character.Faction = FactionType.Angel;
            TheAngelHasA_(AngelFlagVNum);
            var second = _demon.Character.Hold(new ItemInstance(_item.ItemInstance.Item) { Amount = 1 }, _item.Type, 0);
            _whileStoring = () =>
            {
                _whileStoring = () => Task.CompletedTask;
                return _flags.HandleRoutedAsync(ItemUse.By(_demon, second, mode: mode, type: second.Type.ToPocketType()));
            };

            await TheAngelUsesIt();

            Assert.AreEqual(asked, _demon.LastPackets.OfType<QnaiPacket>().Any());
            Assert.IsNotNull(_demon.Character.Inventory.LoadBySlotAndType(0, second.Type), "the second flag is kept");
            _CampsShouldStand(1);
            await TheServerRestarts();
            _CampsShouldStand(1);
        }

        [TestMethod]
        [DataRow(false, 1, DisplayName = "the new camp is paid for")]
        [DataRow(true, 0, DisplayName = "the new camp could not be paid for")]
        public async Task ACampThatFallsWhileItsReplacementIsPlantedLeavesOnlyTheReplacement(bool saveFails, int standing)
        {
            TheAngelHasA_(AngelFlagVNum);
            await TheAngelUsesIt();
            TheAngelHasA_(AngelFlagVNum);
            (_whileStoring, _saveFails) = (TheCampFalls, saveFails);

            await TheAngelConfirms();

            _CampsShouldStand(standing);
            await TheServerRestarts();
            _CampsShouldStand(standing);
        }

        [TestMethod]
        public async Task ACampOnAnOrdinaryChannelLeavesTheStoredOneAlone()
        {
            World.WorldConfiguration.Value.Act4Channel = false;
            var stored = new BaseCampDto { Id = Guid.NewGuid(), Faction = FactionType.Angel, MonsterVNum = AngelCampVNum };
            Assert.IsNotNull(await World.BaseCampDao.TryInsertOrUpdateAsync(stored));

            TheAngelHasA_(AngelFlagVNum);
            await TheAngelUsesIt();
            _CampsShouldStand(1);
            await TheCampFalls();

            Assert.AreEqual(stored.Id, (await World.BaseCampDao.LoadAllAsync()).Single().Id);
        }

        [TestMethod]
        public async Task AFlagThatCouldNotBePaidForCanBeUsedAgain()
        {
            TheAngelHasA_(AngelFlagVNum);
            _saveFails = true;
            await TheAngelUsesIt();
            TheItemShouldBeKept();
            _saveFails = false;

            await TheAngelUsesIt();

            _CampsShouldStand(1);
        }

        [TestMethod]
        public async Task TheScrollNeedsAFinishedCamp()
        {
            await new Spec("The teleport scroll does nothing while the side's camp is still being built")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, ScrollVNum)
                .And(_MinutesPass, 29)
                .WhenAsync(TheAngelUsesIt)
                .Then(TheAngelShouldBeTold_, Game18NConstString.NoBaseCamp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheScrollTakesItsUserToTheFinishedCamp()
        {
            await new Spec("Thirty minutes after the flag, the scroll takes its user to the camp after its bar")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, ScrollVNum)
                .And(TheAngelMovesTo_, (short)30, (short)31)
                .And(_MinutesPass, 30)
                .AndAsync(TheAngelUsesIt)
                .And(_SecondsPass, 5)
                .WhenAsync(TheAngelConfirms)
                .Then(TheAngelShouldHaveBeenTakenTo_, (short)12, (short)14)
                .And(TheItemShouldBeUsedUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACampOutlivesARestart()
        {
            await new Spec("After a restart the camp stands where it stood and is finished when it would have been")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(_MinutesPass, 20)
                .WhenAsync(TheServerRestarts)
                .Then(AnAngelCampShouldStandAt_, (short)12, (short)14)
                .And(TheAngelCampShouldBeFinished_, false)
                .When(_MinutesPass, 10)
                .Then(TheAngelCampShouldBeFinished_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheLastCampOutlivesARestart()
        {
            await new Spec("After a restart a rebuilt camp stands at its new place only")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, AngelFlagVNum)
                .And(TheAngelMovesTo_, (short)20, (short)22)
                .AndAsync(TheAngelConfirms)
                .WhenAsync(TheServerRestarts)
                .Then(_CampsShouldStand, 1)
                .And(AnAngelCampShouldStandAt_, (short)20, (short)22)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenCampStaysDownAfterARestart()
        {
            await new Spec("A camp torn down before a restart does not come back")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .AndAsync(TheCampFalls)
                .WhenAsync(TheServerRestarts)
                .Then(NoCampShouldStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenCampTakesNobodyAnywhere()
        {
            await new Spec("Once its camp is torn down, the side's scroll has nowhere to go")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .AndAsync(TheCampFalls)
                .And(TheAngelHasA_, ScrollVNum)
                .And(_MinutesPass, 30)
                .WhenAsync(TheAngelUsesIt)
                .Then(TheAngelShouldBeTold_, Game18NConstString.NoBaseCamp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyEnemiesCanAttackACamp()
        {
            await new Spec("Only the other side can attack a camp")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .WhenAsync(TheAngelUsesIt)
                .Then(_CanAttackTheCamp, "angel", false)
                .And(_CanAttackTheCamp, "demon", true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PetsFightForTheirOwnersSide()
        {
            await new Spec("A pet cannot attack its owner's camp but can attack the other side's")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .WhenAsync(BothSidesCallAPet)
                .Then(_sPetCanAttackTheCamp, "angel", false)
                .And(_sPetCanAttackTheCamp, "demon", true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlagOnlyWorksOnTheGlacernonBaseMap()
        {
            await new Spec("A flag used in an Act 4 instance builds nothing")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .And(GlacernonIsAnInstance)
                .WhenAsync(TheAngelUsesIt)
                .Then(TheAngelShouldBeTold_, Game18NConstString.OnlyGlacernon2)
                .And(NoCampShouldStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadCharacterCannotPlantAFlag()
        {
            await new Spec("A dead character's flag builds nothing")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .And(TheAngelIsDead)
                .WhenAsync(TheAngelUsesIt)
                .Then(NoCampShouldStand)
                .And(TheItemShouldBeKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlagNoLongerInTheBagIsNotPlanted()
        {
            await new Spec("A flag that has left its slot builds nothing")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .And(TheItemLeavesTheBag)
                .WhenAsync(TheAngelUsesIt)
                .Then(NoCampShouldStand)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheScrollOnlyWorksInGlacernon()
        {
            await new Spec("The teleport scroll used outside Glacernon takes nobody anywhere")
                .Given(TheAngelHasA_, ScrollVNum)
                .And(TheAngelIsOutsideGlacernon)
                .WhenAsync(TheAngelUsesIt)
                .Then(TheAngelShouldBeTold_, Game18NConstString.OnlyGlacernon2)
                .And(TheAngelShouldNotHaveMoved)
                .And(TheItemShouldBeKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheScrollStartsABarFirst()
        {
            await new Spec("Using the scroll towards a finished camp starts a five second bar and keeps the scroll")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, ScrollVNum)
                .And(_MinutesPass, 30)
                .WhenAsync(TheAngelUsesIt)
                .Then(AFiveSecondBarShouldStart)
                .And(TheAngelShouldNotHaveMoved)
                .And(TheItemShouldBeKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheScrollCannotSkipItsBar()
        {
            await new Spec("Confirming the scroll before its bar has run takes nobody anywhere")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, ScrollVNum)
                .And(_MinutesPass, 30)
                .AndAsync(TheAngelUsesIt)
                .And(_SecondsPass, 2)
                .WhenAsync(TheAngelConfirms)
                .Then(TheAngelShouldNotHaveMoved)
                .And(TheItemShouldBeKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheScrollCannotBeConfirmedWithoutABar()
        {
            await new Spec("Confirming the scroll without having started its bar takes nobody anywhere")
                .Given(TheAngelHasA_, AngelFlagVNum)
                .AndAsync(TheAngelUsesIt)
                .And(TheAngelHasA_, ScrollVNum)
                .And(_MinutesPass, 30)
                .WhenAsync(TheAngelConfirms)
                .Then(TheAngelShouldNotHaveMoved)
                .And(TheItemShouldBeKept)
                .ExecuteAsync();
        }

        private async Task TheServerRestarts()
        {
            foreach (var camp in Camps().ToList())
            {
                var gone = camp;
                gone.IsAlive = false;
            }

            _camps = World.Create<GameObject.Services.BaseCampService.BaseCampService>();
            await _camps.RestoreAsync();
        }

        private void TheAngelCampShouldBeFinished_(bool finished) =>
            Assert.AreEqual(finished, _camps.FinishedCamp(FactionType.Angel) != null);

        private void GlacernonIsAnInstance() => _glacernon.MapInstanceType = MapInstanceType.NormalInstance;

        private void TheAngelIsDead() => _angel.Character.Hp = 0;

        private void TheItemLeavesTheBag() => _angel.Character.Inventory.Remove(_item.ItemInstanceId);

        private void TheItemShouldBeKept() =>
            Assert.AreEqual(_item.ItemInstanceId, _angel.Character.Inventory.LoadBySlotAndType(0, _item.Type)?.ItemInstanceId);

        private void TheAngelShouldBeToldNothing() =>
            Assert.IsFalse(_angel.LastPackets.OfType<MsgiPacket>().Any() || _angel.LastPackets.OfType<QnaiPacket>().Any());

        private void TheAngelShouldNotHaveMoved() =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<System.Guid>(),
                It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);

        private void AFiveSecondBarShouldStart()
        {
            var bar = _angel.LastPackets.OfType<DelayPacket>().Single();
            Assert.AreEqual(5000, bar.Delay);
            Assert.AreEqual(DelayPacketType.ItemInUse, bar.Type);
        }

        private async Task BothSidesCallAPet()
        {
            foreach (var session in new[] { _angel, _demon })
            {
                var pet = TestMates.Pet(session.Character.CharacterId);
                session.Character.Mates[pet.MateTransportId] = pet;
                await pet.SpawnAsync(session.Character, _glacernon, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            }
        }

        private void _sPetCanAttackTheCamp(string who, bool expected)
        {
            if ((who == "angel" ? _angel : _demon).Character.Mates.Values.Single().Entity is not { } pet)
            {
                Assert.Fail("The pet did not spawn.");
                return;
            }

            Assert.AreEqual(expected, GameObject.Services.BattleService.Hostility.CanAttack(pet, Camps().Single()));
        }

        private void TheAngelHasA_(short vnum)
        {
            var item = vnum switch
            {
                AngelFlagVNum => new Item { VNum = vnum, Type = NoscorePocketType.Main, Effect = ItemEffectType.AngelBaseFlag, EffectValue = AngelCampVNum },
                DemonFlagVNum => new Item { VNum = vnum, Type = NoscorePocketType.Main, Effect = ItemEffectType.DemonBaseFlag, EffectValue = DemonCampVNum },
                _ => new Item { VNum = vnum, Type = NoscorePocketType.Etc, Effect = ItemEffectType.Teleport, EffectValue = (short)TeleportEffectValue.BaseCamp },
            };
            var instance = new ItemInstance(item) { Amount = 1 };
            _item = _angel.Character.Hold(instance, item.Type, 0);
        }

        private void TheAngelIsOutsideGlacernon() => _glacernon.IsAct4 = false;

        private void TheAngelMovesTo_(short x, short y)
        {
            _angel.Character.PositionX = x;
            _angel.Character.PositionY = y;
        }

        private void _MinutesPass(int minutes) => World.Clock.AdvanceMinutes(minutes);

        private void _SecondsPass(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private Task TheAngelUsesIt() => Use(0);

        private Task TheAngelConfirms() => Use(1);

        private async Task Use(byte mode)
        {
            _angel.LastPackets.Clear();
            _demon.LastPackets.Clear();
            var evt = ItemUse.By(_angel, _item, mode: mode, type: _item.Type.ToPocketType());
            await _flags.HandleRoutedAsync(evt);
            await _scrolls.HandleRoutedAsync(evt);
        }

        private IEnumerable<MonsterComponentBundle> Camps() => _glacernon.EnumerateMonsters()
            .Where(m => m.IsAlive && m.VNum is AngelCampVNum or DemonCampVNum);

        private async Task TheCampFalls()
        {
            var camp = Camps().Single();
            camp.IsAlive = false;
            await _fell.Handle(new EntityDiedEvent(camp, _demon.Character));
        }

        private void AnAngelCampShouldStandAt_(short x, short y)
        {
            var camp = Camps().Single();
            Assert.AreEqual(AngelCampVNum, camp.VNum);
            Assert.AreEqual(FactionType.Angel, camp.Faction);
            Assert.AreEqual((x, y), (camp.PositionX, camp.PositionY));
        }

        private void NoCampShouldStand() => Assert.IsFalse(Camps().Any());

        private void _CampsShouldStand(int count) => Assert.AreEqual(count, Camps().Count());

        private void TheItemShouldBeUsedUp() =>
            Assert.IsNull(_angel.Character.Inventory.LoadBySlotAndType(0, _item.Type));

        private void TheAngelShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_angel.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == message));

        private void TheDemonShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_demon.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == message));

        private void TheAngelShouldBeAsked_(Game18NConstString question) =>
            Assert.AreEqual(question, _angel.LastPackets.OfType<QnaiPacket>().Single().Question);

        private void TheAngelShouldHaveBeenTakenTo_(short x, short y) =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(_angel, _glacernon.MapInstanceId, x, y), Times.Once);

        private void _CanAttackTheCamp(string who, bool expected) =>
            Assert.AreEqual(expected, GameObject.Services.BattleService.Hostility.CanAttack(
                (who == "angel" ? _angel : _demon).Character, Camps().Single()));
    }
}
