//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Algorithm.DignityService;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PacketHandlerService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using SpecLight;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Services.NpcDialogService
{
    [TestClass]
    public class NpcRequestTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.NpcDialogService.NpcRequestService _requests;
        private ClientSession _session;
        private readonly Mock<IGameEventDispatcher> GameEvents = new();
        private readonly MinilandRegistry _minilands = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Inject<IMinilandRegistry>(_minilands);
            _session = await World.CreateSessionAsync();
            _requests = NewService(World.Create<NosCore.GameObject.Services.ShopService.ShopOpeningService>());
        }

        private NosCore.GameObject.Services.NpcDialogService.NpcRequestService NewService(NosCore.GameObject.Services.ShopService.IShopOpeningService shopOpening) =>
            new(NullLogger<NosCore.GameObject.Services.NpcDialogService.NpcRequestService>.Instance,
                World.LogLanguageLocalizer,
                World.SessionRegistry,
                GameEvents.Object, World.NpcDialogService,
                World.Create<NosCore.GameObject.Services.MapTeleporterService.MapTeleporterService>(),
                World.Create<MinilandSignpostService>(),
                shopOpening, World.Clock);

        [TestMethod]
        public async Task TalkingToASignpostSendsTheCharacterIntoItsOwnersMiniland()
        {
            await new Spec("req_npc on a signpost sends the character into its owner's Miniland and opens no dialog")
                .Given(ASignpostOfAnOpenMinilandStandsBesideTheCharacter)
                .WhenAsync(TheCharacterTalksToTheSignpost)
                .Then(TheCharacterShouldBeInTheMiniland)
                .And(NoDialogShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(2, true)]
        [DataRow(3, false)]
        public async Task ASkillJustUsedKeepsNpcsFromAnswering(int secondsAgo, bool refused)
        {
            ASignpostOfAnOpenMinilandStandsBesideTheCharacter();
            _session.Character.LastSkillUse = World.Clock.GetCurrentInstant() - NodaTime.Duration.FromSeconds(secondsAgo);

            await TheCharacterTalksToTheSignpost();

            Assert.AreEqual(refused, _session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.CanNotUseInCombat));
            Assert.AreEqual(!refused, _session.Character.MapInstanceId == World.MinilandId);
        }

        private const long SignpostOwnerId = 999;
        private int _signpostId;

        private void ASignpostOfAnOpenMinilandStandsBesideTheCharacter()
        {
            _minilands.Register(SignpostOwnerId, new NosCore.GameObject.Services.MinilandService.Miniland
            {
                OwnerId = SignpostOwnerId, MapInstanceId = World.MinilandId, State = MinilandState.Open
            });
            var map = _session.Character.MapInstance;
            var signpost = map.PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = 921, MaxHp = 18000 },
                _session.Character.PositionX, _session.Character.PositionY);
            signpost.World.SetComponent(signpost.Entity, new SignpostComponent(SignpostOwnerId, "Owner",
                World.Clock.GetCurrentInstant() + SignpostSystem.Lifetime));
            _signpostId = (int)signpost.VisualId;
        }

        private Task TheCharacterTalksToTheSignpost() =>
            _requests.RequestAsync(_session, new RequestNpcPacket { Type = VisualType.Npc, TargetId = _signpostId });

        private void TheCharacterShouldBeInTheMiniland() => Assert.AreEqual(World.MinilandId, _session.Character.MapInstanceId);

        [TestMethod]
        public async Task RequestNpcWithNonExistentNpcShouldNotThrow()
        {
            await new Spec("Request NPC with non-existent NPC should not throw")
                .WhenAsync(ExecutingRequestNpcPacketWithNonExistentNpc)
                .Then(SessionShouldRemainValid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestNpcWithUnknownVisualTypeShouldNotThrow()
        {
            await new Spec("Request NPC with unknown visual type should not throw")
                .WhenAsync(ExecutingRequestNpcPacketWithUnknownType)
                .Then(SessionShouldRemainValid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestNpcWithExistingNpcShouldNotThrow()
        {
            await new Spec("Request NPC with existing NPC should not throw")
                .Given(NpcWithDialogExistsOnMap)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(SessionShouldRemainValid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestNpcOnShopWithNoDialogOpensShopDirectly()
        {
            // Grocer/weapon NPCs have a Shop but Dialog=0 — clicking them
            // must open the shop tab directly instead of replying with npc_req ... 0 (a
            // no-op on the client). Regression from #271bad47 era.
            await new Spec("req_npc on a shop-only NPC opens the shop (n_inv) without a dialog round-trip")
                .Given(ShopOnlyNpcExistsOnMap)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(NInvPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestNpcRaisesThatTheNpcWasTalkedTo()
        {
            await new Spec("Opening an NPC raises that the character talked to it, for quest objectives")
                .Given(NpcWithDialogExistsOnMap)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(NpcTalkedEventShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeldQuestAnswersWithItsInterimDialog()
        {
            await new Spec("Talking to the NPC a held quest names answers with the quest's interim dialog")
                .Given(NpcWithDialogExistsOnMap)
                .And(TheCharacterHoldsAQuestWhoseInterimDialogWithTheNpcIs_, 6317)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(TheCharacterShouldBeAnsweredWithDialog_, 6317)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATalkThatMeetsAQuestOpensNoDialog()
        {
            await new Spec("A talk that meets a quest's objectives answers with the quest and no dialog")
                .Given(NpcWithDialogExistsOnMap)
                .And(TheCharacterHoldsAQuestWhoseInterimDialogWithTheNpcIs_, 6317)
                .And(TalkingToTheNpcMeetsTheQuest)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(NoDialogShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATalkThatHandsInPartOfAQuestOpensNoDialog()
        {
            await new Spec("A talk that hands in some of a quest's items answers with the quest and no dialog")
                .Given(NpcWithDialogExistsOnMap)
                .And(TheCharacterHoldsAQuestWhoseInterimDialogWithTheNpcIs_, 6317)
                .And(TalkingToTheNpcHandsInPartOfTheQuest)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(NoDialogShouldBeSent)
                .ExecuteAsync();
        }

        private readonly List<CharacterQuest> _heldQuests = [];

        private void TheCharacterHoldsAQuestWhoseInterimDialogWithTheNpcIs_(int dialog)
        {
            var heldQuest = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                QuestId = 2001,
                Quest = new NosCore.GameObject.Services.QuestService.Quest { QuestId = 2001, QuestType = QuestType.CollectInRaid, InterimNpcVNum = 1, InterimDialogId = dialog, QuestObjectives = [] },
            };
            _heldQuests.Add(heldQuest);
            _session.Character.Quests.TryAdd(heldQuest.Id, heldQuest);
        }

        private void TalkingToTheNpcMeetsTheQuest() =>
            GameEvents.Setup(g => g.RaiseAsync(It.IsAny<NpcTalkedEvent>()))
                .Callback(() => _heldQuests.ForEach(q => q.ObjectivesCompletedOn = World.Clock.GetCurrentInstant()))
                .Returns(Task.CompletedTask);

        private void TalkingToTheNpcHandsInPartOfTheQuest() =>
            GameEvents.Setup(g => g.RaiseAsync(It.IsAny<NpcTalkedEvent>()))
                .Callback(() => _heldQuests.ForEach(q => q.ObjectiveProgress[Guid.NewGuid()] = 1))
                .Returns(Task.CompletedTask);

        private void TheCharacterShouldBeAnsweredWithDialog_(int dialog) =>
            PacketAssert.AreEqual(new RequestNpcPacket { Type = VisualType.Player, TargetId = _session.Character.VisualId, Data = dialog },
                _session.LastPackets.OfType<RequestNpcPacket>().Single());

        private void NoDialogShouldBeSent() => Assert.IsFalse(_session.LastPackets.OfType<RequestNpcPacket>().Any());

        [TestMethod]
        public async Task TalkingToAMonsterAnswersWithNoDialog()
        {
            await new Spec("Talking to a monster answers with dialog 0")
                .Given(AMonsterStandsBesideTheCharacter)
                .WhenAsync(TheCharacterTalksToTheMonster)
                .Then(TheMonsterAnswersWithNoDialog)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingToAMonsterRaisesThatItWasTalkedTo()
        {
            await new Spec("Talking to a monster raises that the character talked to it, for quests that name a map object")
                .Given(AMonsterStandsBesideTheCharacter)
                .WhenAsync(TheCharacterTalksToTheMonster)
                .Then(TheMonsterShouldHaveBeenTalkedTo)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingToADeadMonsterDoesNothing()
        {
            await new Spec("A dead monster waiting to respawn cannot be talked to")
                .Given(AMonsterStandsBesideTheCharacter)
                .And(TheMonsterIsDead)
                .WhenAsync(TheCharacterTalksToTheMonster)
                .Then(TheMonsterShouldNotHaveBeenTalkedTo)
                .And(TheMonsterShouldNotAnswer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATalkWithAMonsterThatMeetsAQuestOpensNoTalk()
        {
            await new Spec("A talk with a monster that meets a quest's objectives answers with the quest and no talk")
                .Given(AMonsterStandsBesideTheCharacter)
                .And(TheCharacterHoldsAQuestWhoseInterimDialogWithTheNpcIs_, 6317)
                .And(TalkingToTheNpcMeetsTheQuest)
                .WhenAsync(TheCharacterTalksToTheMonster)
                .Then(TheMonsterShouldNotAnswer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingToAMonsterThatCarriesATalkAnswersWithIt()
        {
            await new Spec("Talking to a monster that carries a talk answers with that talk")
                .Given(AMonsterStandsBesideTheCharacter)
                .And(TheMonsterCarriesTalk_, (short)6028)
                .WhenAsync(TheCharacterTalksToTheMonster)
                .Then(TheMonsterAnswersWithTalk_, (short)6028)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TalkingToAShopNpcEndsOnlyOnceItsShopIsListed()
        {
            await new Spec("req_npc on a shop NPC finishes only once the shop list it opens is done")
                .GivenAsync(TheShopListIsHeldBack)
                .And(ShopOnlyNpcExistsOnMap)
                .When(TheHeldCharacterStartsTalkingToTheNpc)
                .Then(TheRequestShouldStillBeRunning)
                .AndAsync(TheRequestShouldEndOnceTheShopListIsDone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailingShopListReachesTheRequest()
        {
            await new Spec("An error while listing the shop of an NPC is thrown by req_npc")
                .GivenAsync(TheShopListIsHeldBack)
                .And(ShopOnlyNpcExistsOnMap)
                .When(TheHeldCharacterStartsTalkingToTheNpc)
                .AndAsync(TheShopListFails)
                .Then(TheRequestShouldHaveThrownTheError)
                .ExecuteAsync();
        }

        private readonly TaskCompletionSource _shopList = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private ClientSession _heldSession;
        private Task _request = Task.CompletedTask;
        private Exception? _requestFailure;

        private async Task TheShopListIsHeldBack()
        {
            _heldSession = await World.CreateSessionAsync();
            var held = new Mock<NosCore.GameObject.Services.ShopService.IShopOpeningService>();
            held.Setup(s => s.OpenAsync(It.IsAny<ClientSession>(), It.IsAny<ShoppingPacket>())).Returns(_shopList.Task);
            _requests = NewService(held.Object);
        }

        private void TheHeldCharacterStartsTalkingToTheNpc() =>
            _request = _requests.RequestAsync(_heldSession, new RequestNpcPacket { Type = VisualType.Npc, TargetId = 100 });

        private void TheRequestShouldStillBeRunning() => Assert.IsFalse(_request.IsCompleted);

        private async Task TheRequestShouldEndOnceTheShopListIsDone()
        {
            _shopList.SetResult();
            await _request.WaitAsync(TimeSpan.FromSeconds(5));
        }

        private async Task TheShopListFails()
        {
            _shopList.SetException(new InvalidOperationException("shop list"));
            try
            {
                await _request.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (InvalidOperationException e)
            {
                _requestFailure = e;
            }
        }

        private void TheRequestShouldHaveThrownTheError() => Assert.AreEqual("shop list", _requestFailure?.Message);


        private void AMonsterStandsBesideTheCharacter() =>
            _session.Character.MapInstance.LoadMonsters(
                new List<MapMonsterDto>
                {
                    new()
                    {
                        MapMonsterId = 200, VNum = 2, MapId = _session.Character.MapInstance.Map.MapId,
                        MapX = _session.Character.PositionX, MapY = _session.Character.PositionY
                    }
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2 } }));

        private async Task TheCharacterTalksToTheMonster() =>
            await _requests.RequestAsync(_session, new RequestNpcPacket { Type = VisualType.Monster, TargetId = 200 });

        private void TheMonsterAnswersWithNoDialog() => TheMonsterAnswersWithTalk_(0);

        private void TheMonsterCarriesTalk_(short dialog)
        {
            var monster = _session.Character.MapInstance.GetMonsterById(200).NotNull();
            monster.Dialog = dialog;
        }

        private void TheMonsterAnswersWithTalk_(short dialog) =>
            PacketAssert.AreEqual(new NpcReqPacket { Type = VisualType.Monster, TargetId = 200, Data = dialog },
                _session.LastPackets.OfType<NpcReqPacket>().Single());

        private void TheMonsterShouldNotAnswer() => Assert.IsFalse(_session.LastPackets.OfType<NpcReqPacket>().Any());

        private void TheMonsterIsDead() => _session.Character.MapInstance.GetMonsterById(200).NotNull().IsAlive = false;

        private void TheMonsterShouldNotHaveBeenTalkedTo() =>
            Assert.IsFalse(GameEvents.Invocations
                .Where(i => i.Method.Name == nameof(IGameEventDispatcher.RaiseAsync))
                .Select(i => i.Arguments[0])
                .OfType<NosCore.GameObject.Messaging.Events.NpcTalkedEvent>()
                .Any());

        private void TheMonsterShouldHaveBeenTalkedTo() =>
            Assert.AreEqual(2, GameEvents.Invocations
                .Where(i => i.Method.Name == nameof(IGameEventDispatcher.RaiseAsync))
                .Select(i => i.Arguments[0])
                .OfType<NosCore.GameObject.Messaging.Events.NpcTalkedEvent>()
                .Single().Npc.NpcMonster.NpcMonsterVNum);

        private void NpcTalkedEventShouldBeRaised()
        {
            var published = GameEvents.Invocations
                .Where(i => i.Method.Name == nameof(IGameEventDispatcher.RaiseAsync))
                .Select(i => i.Arguments[0])
                .OfType<NosCore.GameObject.Messaging.Events.NpcTalkedEvent>()
                .Single();
            Assert.AreEqual(_session.Character.VisualId, published.Character.VisualId);
            Assert.AreEqual(1, published.Npc.NpcMonster.NpcMonsterVNum);
        }

        [TestMethod]
        public async Task RequestNpcFromTooFarIsIgnored()
        {
            await new Spec("req_npc on a shop NPC the character is not standing next to opens nothing")
                .Given(ShopOnlyNpcExistsOnMap)
                .And(CharacterWalksTo_, (short)20, (short)20)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(NoNInvPacketShouldBeSent)
                .And(NoDialogShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestNpcOnAKilledNpcOpensNothing()
        {
            await new Spec("req_npc on an NPC that monsters killed opens no dialog")
                .Given(NpcWithDialogExistsOnMap)
                .And(TheNpcIsDead)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(NoDialogShouldBeRecorded)
                .ExecuteAsync();
        }

        private void TheNpcIsDead() => _session.Character.MapInstance.GetNpcById(100).NotNull().IsAlive = false;

        [TestMethod]
        public async Task RequestNpcNearbyRecordsTheDialog()
        {
            await new Spec("req_npc on an NPC next to the character records the dialog with it")
                .Given(NpcWithDialogExistsOnMap)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(TheDialogWithNpc_ShouldBeRecorded, 100L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestNpcOnACollectableStartsTheCollectWithoutADialog()
        {
            await new Spec("req_npc on a collectable map object raises the talk for the collect and opens no dialog")
                .Given(CollectableNpcWithDialogExistsOnMap)
                .WhenAsync(ExecutingRequestNpcPacketWithNpcType)
                .Then(NpcTalkedEventShouldBeRaised)
                .And(NoDialogShouldBeRecorded)
                .ExecuteAsync();
        }

        private void CollectableNpcWithDialogExistsOnMap()
        {
            var npc = new MapNpcDto
            {
                MapNpcId = 100,
                Dialog = 1,
                MapId = _session.Character.MapInstance.Map.MapId,
                MapX = 1,
                MapY = 1,
                VNum = 1
            };
            _session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto> { npc },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1, CanCollect = true } }));
        }

        private void CharacterWalksTo_(short x, short y) => _session.WalkTo(x, y);

        private void NoNInvPacketShouldBeSent() => Assert.IsFalse(_session.LastPackets.Any(p => p is NInvPacket));

        private void NoDialogShouldBeRecorded() => Assert.IsNull(_session.Character.NpcDialog);

        private void TheDialogWithNpc_ShouldBeRecorded(long npcId)
        {
            Assert.AreEqual(VisualType.Npc, _session.Character.NpcDialog?.OwnerType);
            Assert.AreEqual(npcId, _session.Character.NpcDialog?.OwnerId);
        }

        private void NpcWithDialogExistsOnMap()
        {
            var npc = new MapNpcDto
            {
                MapNpcId = 100,
                Dialog = 100,
                MapId = _session.Character.MapInstance.Map.MapId,
                MapX = 1,
                MapY = 1,
                VNum = 1
            };
            _session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto> { npc },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1 } }));
        }

        [TestMethod]
        public void AShopWithItsOwnNameShowsIt()
        {
            var bundle = ShopNpcNamed("zts1782e", "Heroes of Fire");

            Assert.AreEqual("Heroes of Fire", bundle.Shop.NotNull().Name[RegionType.EN]);
        }

        [TestMethod]
        public void AShopWithoutItsOwnNameShowsItsDialogTitle()
        {
            var bundle = ShopNpcNamed(string.Empty, "Heroes of Fire");

            Assert.AreEqual("Dialog title", bundle.Shop.NotNull().Name[RegionType.EN]);
        }

        [TestMethod]
        public void AShopWhoseDialogTitleHasNoTextShowsItsNpcName()
        {
            var bundle = ShopNpcNamed(string.Empty, string.Empty, title: null);

            Assert.AreEqual("Tailor", bundle.Shop.NotNull().Name[RegionType.EN]);
        }

        private NpcComponentBundle ShopNpcNamed(string key, string name, string? title = "Dialog title")
        {
            ShopOnlyNpcExistsOnMap();
            var bundle = _session.Character.MapInstance.GetNpcById(100).NotNull();
            var shop = new ShopDto { ShopId = 2, MapNpcId = 100, NameI18NKey = key };
            if (key.Length > 0)
            {
                shop.Name[RegionType.EN] = name;
            }
            var talk = new NpcTalkDto { DialogId = 100, NameI18NKey = "zts1e" };
            if (title != null)
            {
                talk.Name[RegionType.EN] = title;
            }

            bundle.InitializeShop(new List<ShopDto> { shop }, talk, new List<ShopItemDto>(), World.GenerateItemProvider());
            return bundle;
        }

        private void ShopOnlyNpcExistsOnMap()
        {
            var npc = new MapNpcDto
            {
                MapNpcId = 100,
                Dialog = 0,
                MapId = _session.Character.MapInstance.Map.MapId,
                MapX = 1,
                MapY = 1,
                VNum = 1
            };
            var kind = new NpcMonsterDto { NpcMonsterVNum = 1 };
            kind.Name[RegionType.EN] = "Tailor";
            _session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto> { npc },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { kind }));
            var bundle = _session.Character.MapInstance.GetNpcById(100).NotNull();
            bundle.InitializeShop(
                new List<ShopDto> { new() { ShopId = 1, MapNpcId = 100, MenuType = 0, ShopType = 0 } },
                null,
                new List<ShopItemDto>
                {
                    new() { ShopItemId = 1, ShopId = 1, ItemVNum = 1012, Slot = 0, Type = 0 }
                },
                World.GenerateItemProvider());
        }

        private void NInvPacketShouldBeSent()
        {
            // ShoppingPacketHandler emits the n_inv; if the dialog-first branch fires
            // instead we won't see it on the session.
            Assert.IsTrue(_session.LastPackets.Any(p => p is NInvPacket),
                "expected an n_inv packet after clicking a shop-only NPC");
        }

        private async Task ExecutingRequestNpcPacketWithNpcType()
        {
            var packet = new RequestNpcPacket
            {
                Type = VisualType.Npc,
                TargetId = 100
            };
            await _requests.RequestAsync(_session, packet);
        }

        private async Task ExecutingRequestNpcPacketWithNonExistentNpc()
        {
            var packet = new RequestNpcPacket
            {
                Type = VisualType.Npc,
                TargetId = 99999
            };
            await _requests.RequestAsync(_session, packet);
        }

        private async Task ExecutingRequestNpcPacketWithUnknownType()
        {
            var packet = new RequestNpcPacket
            {
                Type = VisualType.Monster,
                TargetId = 1
            };
            await _requests.RequestAsync(_session, packet);
        }

        private void SessionShouldRemainValid()
        {
            Assert.IsNotNull(_session);
        }
    }
}
