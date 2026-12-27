//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using InstantCombat = NosCore.GameObject.Services.InstantCombatService.InstantCombatService;

namespace NosCore.GameObject.Tests.Services.InstantCombatService
{
    [TestClass]
    public class InstantCombatRunTests
    {
        private sealed class OneArena : InstanceScript
        {
            public OneArena() => Definition = InstanceDefinitionBuilder.Named(0, InstantCombat.Script, InstantCombat.Script)
                .WithRoom(TestWorld.TestMapId, out _)
                .Build();
        }

        private TestWorld World;
        private MapInstance _map;
        private Mock<IScriptedInstanceService> _instances;
        private Mock<IMapChangeService> _mapChange;
        private Mock<IFamilyContributionService> _family;
        private ScriptedInstanceRun? _run;
        private OneArena _script;
        private ClientSession _fighter;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _map = World.GetBaseMap(0);
            _script = new OneArena();
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            _instances.Setup(s => s.LoadScriptAsync(InstantCombat.Script)).ReturnsAsync(_script);
            _instances.Setup(s => s.InstantiateAsync(_script, MapInstanceType.InstantCombatInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _run = World.CreateInstanceRun(
                        host,
                        logic,
                        new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map });
                    return _run;
                });
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _family = World.Freeze<Mock<IFamilyContributionService>>();
            World.Inject(new List<InstantCombatMonsterDto>
            {
                new() { LevelMinimum = 1, Wave = 1, NpcMonsterVNum = 333, Amount = 4, IsMoving = true },
                new() { LevelMinimum = 1, Wave = 2, NpcMonsterVNum = 334, Amount = 2 },
                new() { LevelMinimum = 40, Wave = 1, NpcMonsterVNum = 335, Amount = 9 },
            });
            _fighter = await World.CreateSessionAsync();
            _fighter.Character.Level = 10;
        }

        private async Task RunTheSignUpAsync(InstantCombat service, bool signUp = true)
        {
            Assert.IsTrue(service.TryStart(false));
            await Eventually.TrueAsync(() => _fighter.LastPackets.OfType<QnamliPacket>().Any());
            if (signUp)
            {
                await service.SignUpAsync(_fighter);
            }

            await TheSignUpClosesAsync(service);
        }

        private async Task TheSignUpClosesAsync(InstantCombat service)
        {
            for (var i = 0; i < 200 && service.IsRunning; i++)
            {
                World.Clock.AdvanceSeconds(30);
                await Task.Delay(10);
            }

            Assert.IsFalse(service.IsRunning);
        }

        private Task EndAsync(EndStateType state)
        {
            var run = _run.NotNull();
            return run.Host.EndedAsync(run, state);
        }

        private IEnumerable<string> Announcements() => _fighter.LastPackets.OfType<MsgiPacket>()
            .Where(p => p is { Type: MessageType.Default, Message: Game18NConstString.InstantCombatWillBegin })
            .Select(p => string.Join(",", p.Game18NArguments.Take(2)));

        [TestMethod]
        public async Task TheCountdownIsAnnouncedAtFiveMinutesOneMinuteThirtyAndTenSeconds()
        {
            var service = World.Create<InstantCombat>();
            var armed = World.Clock.ArmedTimers;
            Assert.IsTrue(service.TryStart(true));

            foreach (var (announced, wait) in new[] { (1, 4 * 60), (2, 30), (3, 20), (4, 10) })
            {
                await Eventually.TrueAsync(() => Announcements().Count() == announced && World.Clock.ArmedTimers > armed);
                World.Clock.AdvanceSeconds(wait);
            }

            await Eventually.TrueAsync(() => _fighter.LastPackets.OfType<QnamliPacket>().Any());

            Assert.AreEqual(string.Join(" | ",
                    $"{(int)Game18NConstString.InMinutes},5", $"{(int)Game18NConstString.InMinutes},1",
                    $"{(int)Game18NConstString.InSeconds},30", $"{(int)Game18NConstString.InSeconds},10"),
                string.Join(" | ", Announcements()));
            Assert.AreEqual(TimeSpan.FromMinutes(5), InstantCombat.CountdownLength);
        }

        [TestMethod]
        public async Task ASignedUpPlayerIsTakenIntoTheArenaAroundItsStart()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());

            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_fighter, _map.MapInstanceId,
                It.Is<int?>(x => Math.Abs(x.GetValueOrDefault() - _script.Definition.StartX) <= InstantCombat.ArrivalSpread),
                It.Is<int?>(y => Math.Abs(y.GetValueOrDefault() - _script.Definition.StartY) <= InstantCombat.ArrivalSpread)), Times.Once);
            Assert.AreEqual("Instant Combat 1+", _run.NotNull().Host.Name);
        }

        [TestMethod]
        public async Task APlayerWhoFallsWhileAnotherIsTakenInStaysOut()
        {
            var second = await World.CreateSessionAsync();
            second.Character.Level = 10;
            _mapChange.Setup(s => s.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()))
                .Callback((ClientSession moved, Guid _, int? _, int? _) => (moved == second ? _fighter : second).Character.IsAlive = false)
                .Returns(Task.CompletedTask);
            var service = World.Create<InstantCombat>();
            Assert.IsTrue(service.TryStart(false));
            await service.SignUpAsync(second);
            await Eventually.TrueAsync(() => _fighter.LastPackets.OfType<QnamliPacket>().Any());
            await service.SignUpAsync(_fighter);

            await TheSignUpClosesAsync(service);

            _mapChange.Verify(s => s.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), _map.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
        }

        [TestMethod]
        public async Task AFallenPlayerIsToldWhyTheyCannotSignUp()
        {
            var service = World.Create<InstantCombat>();
            Assert.IsTrue(service.TryStart(false));
            await Eventually.TrueAsync(() => _fighter.LastPackets.OfType<QnamliPacket>().Any());
            _fighter.Character.IsAlive = false;

            await service.SignUpAsync(_fighter);

            Assert.IsFalse(service.IsSignedUp(_fighter));
            Assert.AreEqual(Game18NConstString.CannotEnterNow, _fighter.LastPackets.OfType<MsgiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task WhoFallsAfterSigningUpIsToldWhyTheyStayOut()
        {
            var service = World.Create<InstantCombat>();
            Assert.IsTrue(service.TryStart(false));
            await service.SignUpAsync(_fighter);
            _fighter.Character.IsAlive = false;

            await TheSignUpClosesAsync(service);

            Assert.IsNull(_run);
            Assert.ContainsSingle(p => p.Message == Game18NConstString.CannotEnterNow, _fighter.LastPackets.OfType<MsgiPacket>());
        }

        [TestMethod]
        public async Task NobodyIsTakenInWhenNobodySignedUp()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>(), signUp: false);

            Assert.IsNull(_run);
        }

        [TestMethod]
        public async Task SigningUpBeforeTheStartDoesNothing()
        {
            var service = World.Create<InstantCombat>();

            await service.SignUpAsync(_fighter);

            Assert.IsFalse(service.IsSignedUp(_fighter));
        }

        [TestMethod]
        public async Task EachWaveSendsTheBracketsOwnMonsters()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var host = _run.NotNull().Host;

            Assert.AreEqual("333x4 moving", string.Join(" ", host.WaveMonsters(1).Select(m => $"{m.VNum}x{m.Amount}{(m.IsMoving ? " moving" : "")}")));
            Assert.AreEqual("334x2", string.Join(" ", host.WaveMonsters(2).Select(m => $"{m.VNum}x{m.Amount}{(m.IsMoving ? " moving" : "")}")));
            Assert.IsFalse(host.WaveMonsters(3).Any());
        }

        [TestMethod]
        public async Task SurvivorsOfAWonCombatAreRewardedAndTheirFamilyCredited()
        {
            _fighter.Character.Family = new Family { FamilyId = 8 };
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var gold = _fighter.Character.Gold;

            await EndAsync(EndStateType.Success);

            Assert.IsTrue(_fighter.Character.Gold > gold);
            var characterId = _fighter.Character.CharacterId;
            _family.Verify(f => f.InstantCombatWonAsync(8, characterId), Times.Once);
        }

        [TestMethod]
        public async Task ASurvivorAlreadyLeavingGetsNoPartOfTheReward()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var gold = _fighter.Character.Gold;
            await _fighter.Departure.StartAsync(TimeSpan.FromSeconds(5));

            await EndAsync(EndStateType.Success);

            Assert.AreEqual(gold, _fighter.Character.Gold);
        }

        [TestMethod]
        public async Task AFallenPlayerOfAWonCombatGetsNothing()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var gold = _fighter.Character.Gold;
            _fighter.Character.IsAlive = false;

            await EndAsync(EndStateType.Success);

            Assert.AreEqual(gold, _fighter.Character.Gold);
        }

        [TestMethod]
        public async Task ATimedOutCombatSendsEveryoneBackWithTheReason()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var (mapId, mapX, mapY) = (_fighter.Character.MapId, _fighter.Character.MapX, _fighter.Character.MapY);

            await EndAsync(EndStateType.Fail);

            _mapChange.Verify(s => s.ChangeMapAsync(_fighter, mapId, mapX, mapY), Times.Once);
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.InstantCombatOver,
                ArgumentType = 11,
                Game18NArguments = { (int)Game18NConstString.TimeLimitExceeded },
            }, _fighter.LastPackets.OfType<MsgiPacket>().Last());
        }

        [TestMethod]
        public async Task ACombatWithTooFewPlayersSendsEveryoneBackAndSaysSo()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var (mapId, mapX, mapY) = (_fighter.Character.MapId, _fighter.Character.MapX, _fighter.Character.MapY);

            _run.NotNull().Fail(Game18NConstString.NotEnoughPlayerToPlay);
            await EndAsync(EndStateType.Fail);

            _mapChange.Verify(s => s.ChangeMapAsync(_fighter, mapId, mapX, mapY), Times.Once);
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.NotEnoughPlayerToPlay,
            }, _fighter.LastPackets.OfType<MsgiPacket>().Last());
        }

        [TestMethod]
        public async Task APlayerDownWhenTheTimeRunsOutGoesBackOnTheirFeet()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            _fighter.Character.Hp = 0;
            _fighter.Character.IsAlive = false;

            await EndAsync(EndStateType.Fail);

            Assert.IsTrue(_fighter.Character.IsAlive);
            Assert.AreEqual(1, _fighter.Character.Hp);
        }

        [TestMethod]
        [DataRow(false, 1, DisplayName = "back in the game: goes in")]
        [DataRow(true, 0, DisplayName = "still loading in: stays out")]
        public async Task APlayerBackFromADisconnectionTakesPartOnceTheyAreInTheGame(bool isLoadingIn, int timesTaken)
        {
            var service = World.Create<InstantCombat>();
            Assert.IsTrue(service.TryStart(false));
            await Eventually.TrueAsync(() => _fighter.LastPackets.OfType<QnamliPacket>().Any());
            await service.SignUpAsync(_fighter);
            var characterId = _fighter.Character.CharacterId;

            World.SessionRegistry.Unregister(_fighter.ConnectedChannel.Id);
            var back = await World.CreateSessionAsync(isLoadingIn: isLoadingIn);
            back.Character.CharacterId = characterId;
            back.Character.Level = 10;
            for (var i = 0; i < 200 && service.IsRunning; i++)
            {
                World.Clock.AdvanceSeconds(30);
                await Task.Delay(10);
            }

            _mapChange.Verify(s => s.ChangeMapInstanceAsync(back, _map.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Exactly(timesTaken));
        }

        [TestMethod]
        public async Task AnyOtherEndChangesNothing()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var gold = _fighter.Character.Gold;

            await EndAsync(EndStateType.Timeout);

            Assert.AreEqual(gold, _fighter.Character.Gold);
            _mapChange.Verify(s => s.ChangeMapAsync(It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);
        }

        [TestMethod]
        public async Task LeavingTheArenaGoesBackHome()
        {
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var (mapId, mapX, mapY) = (_fighter.Character.MapId, _fighter.Character.MapX, _fighter.Character.MapY);

            await _run.NotNull().Host.ReturnAsync(_fighter);

            _mapChange.Verify(s => s.ChangeMapAsync(_fighter, mapId, mapX, mapY), Times.Once);
        }

        [TestMethod]
        public async Task OnlyAHitSinceTheLastPrizeEarnsTheNextOne()
        {
            TheFirstTwoWavesGive1015();
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var host = _run.NotNull().Host;

            host.PlayerHitMonster(_fighter.Character.CharacterId, 1);
            await host.DropWaveAsync(_map, 0);
            await host.DropWaveAsync(_map, 1);

            Assert.AreEqual(3, _fighter.Character.Inventory.CountItem(1015));
            Assert.AreEqual(Game18NConstString.NotEnoughActionPoints, _fighter.LastPackets.OfType<SayiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task DamageBelowTheWaveRequirementIsRefusedThePrize()
        {
            TheFirstTwoWavesGive1015();
            BothWavesNeed(100);
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var host = _run.NotNull().Host;

            host.PlayerHitMonster(_fighter.Character.CharacterId, 99);
            await host.DropWaveAsync(_map, 0);

            Assert.AreEqual(0, _fighter.Character.Inventory.CountItem(1015));
            Assert.AreEqual(Game18NConstString.NotEnoughActionPoints, _fighter.LastPackets.OfType<SayiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task SeveralBlowsAddUpToTheWaveRequirement()
        {
            TheFirstTwoWavesGive1015();
            BothWavesNeed(100);
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var host = _run.NotNull().Host;

            host.PlayerHitMonster(_fighter.Character.CharacterId, 60);
            host.PlayerHitMonster(_fighter.Character.CharacterId, 40);
            await host.DropWaveAsync(_map, 0);

            Assert.AreEqual(3, _fighter.Character.Inventory.CountItem(1015));
        }

        [TestMethod]
        public async Task DamageFromAnEarlierWaveDoesNotCountTowardsTheNext()
        {
            TheFirstTwoWavesGive1015();
            BothWavesNeed(100);
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var host = _run.NotNull().Host;

            host.PlayerHitMonster(_fighter.Character.CharacterId, 150);
            await host.DropWaveAsync(_map, 0);
            host.PlayerHitMonster(_fighter.Character.CharacterId, 50);
            await host.DropWaveAsync(_map, 1);

            Assert.AreEqual(3, _fighter.Character.Inventory.CountItem(1015));
            Assert.AreEqual(Game18NConstString.NotEnoughActionPoints, _fighter.LastPackets.OfType<SayiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task AWavePrizeNamesTheWaveAndPaysItsGold()
        {
            TheFirstTwoWavesGive1015();
            World.Inject(new List<InstantCombatPrizeRequirementDto>
            {
                new() { InstantCombatPrizeRequirementId = 1, LevelMinimum = 1, Wave = 1, RequiredDamage = 1, Gold = 30_000 },
            });
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var host = _run.NotNull().Host;
            var goldBefore = _fighter.Character.Gold;

            host.PlayerHitMonster(_fighter.Character.CharacterId, 1);
            await host.DropWaveAsync(_map, 1);

            Assert.AreEqual(goldBefore + 30_000, _fighter.Character.Gold);
            var lines = _fighter.LastPackets.OfType<SayiPacket>().ToList();
            PacketAssert.AreEqual(_fighter.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.LevelRewardInInventory, 4, 2), lines[0]);
            PacketAssert.AreEqual(_fighter.Character.GenerateSayi(SayColorType.Green, Game18NConstString.VictoryReceivedGold, 4, 30_000L), lines[1]);
            PacketAssert.AreEqual(_fighter.Character.GenerateSayi(SayColorType.Green, Game18NConstString.ReceivedThisItem, 2, "1015", (short)4), lines[2]);
        }

        [TestMethod]
        [DataRow(2_199, 1)]
        [DataRow(2_200, 0)]
        public async Task APrizeLineWithAChanceComesOnlyWhenItsRollHits(int roll, int boxes)
        {
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(0, 100_000)).Returns(roll);
            World.Inject(new List<InstantCombatDropDto>
            {
                new() { InstantCombatDropId = 1, LevelMinimum = 1, Wave = 0, ItemVNum = 1015, Amount = 3 },
                new() { InstantCombatDropId = 2, LevelMinimum = 1, Wave = 0, ItemVNum = 1012, Amount = 1, Chance = 2_200 },
            });
            await RunTheSignUpAsync(World.Create<InstantCombat>());
            var host = _run.NotNull().Host;

            host.PlayerHitMonster(_fighter.Character.CharacterId, 1);
            await host.DropWaveAsync(_map, 0);

            Assert.AreEqual(3, _fighter.Character.Inventory.CountItem(1015));
            Assert.AreEqual(boxes, _fighter.Character.Inventory.CountItem(1012));
        }

        private void TheFirstTwoWavesGive1015() => World.Inject(new List<InstantCombatDropDto>
        {
            new() { InstantCombatDropId = 1, LevelMinimum = 1, Wave = 0, ItemVNum = 1015, Amount = 3 },
            new() { InstantCombatDropId = 2, LevelMinimum = 1, Wave = 1, ItemVNum = 1015, Amount = 4 },
        });

        private void BothWavesNeed(int damage) => World.Inject(new List<InstantCombatPrizeRequirementDto>
        {
            new() { InstantCombatPrizeRequirementId = 1, LevelMinimum = 1, Wave = 0, RequiredDamage = damage },
            new() { InstantCombatPrizeRequirementId = 2, LevelMinimum = 1, Wave = 1, RequiredDamage = damage },
        });
    }
}
