//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.EntityInfoService;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.PacketHandlers.Game;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class ReqInfoPacketHandlerTests
    {
        private TestWorld World;
        private ReqInfoPacketHandler Handler;
        private ClientSession Session;
        private List<NpcMonsterDto> NpcMonsters;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = Session.Channel.NotNull().Id,
                SessionId = Session.SessionId,
                Sender = Session,
                AccountName = Session.Account.Name,
                Disconnect = () => Task.CompletedTask,
                CharacterId = Session.Character.CharacterId,
                MapInstanceId = Session.Character.MapInstance.MapInstanceId,
            });

            NpcMonsters = new List<NpcMonsterDto>
            {
                new()
                {
                    NpcMonsterVNum = 303,
                    Level = 35,
                    MaxHp = 1360,
                    MaxMp = 630,
                    Name = new I18NString(),
                },
            };

            World.Inject(NpcMonsters);
            World.UseReal<IEntityInfoService, EntityInfoService>();
            Handler = World.Create<ReqInfoPacketHandler>();
        }

        [TestMethod]
        public async Task ThePlayerCardCarriesTheIntroductionAndNoFamily()
        {
            await new Spec("tc_info carries the player's introduction, and no family id or tag when the player has no family")
                .Given(ThePlayerHasTheIntroduction_, "Hello there")
                .WhenAsync(RequestingPlayerInfoForSelf)
                .Then(TheCardShouldShowTheIntroduction_, "Hello there")
                .And(TheCardShouldShowNoFamily)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayerReqInfoRepliesWithTcInfoForTheTargetedCharacter()
        {
            await new Spec("Asking about a player replies with that player's card")
                .WhenAsync(RequestingPlayerInfoForSelf)
                .Then(TcInfoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayerReqInfoForUnknownTargetEmitsNothing()
        {
            await new Spec("Asking about an unknown player sends nothing")
                .WhenAsync(RequestingPlayerInfoForUnknownVisualId)
                .Then(NoTcInfoShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcInfoReqResolvesTemplateByVNumFromTheGlobalCatalog()
        {
            // A monster kind is looked up in the catalog, not among the entities on the map, so the
            // reply comes back even if no such monster is spawned nearby.
            await new Spec("Asking about a monster kind replies with its catalog entry")
                .WhenAsync(RequestingNpcInfoByVNum)
                .Then(EInfoForVNum303ShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NpcInfoReqForUnknownVNumEmitsNothing()
        {
            await new Spec("Asking about an unknown monster kind sends nothing")
                .WhenAsync(RequestingNpcInfoForUnknownVNum)
                .Then(NoEInfoNpcMonsterPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MapEntityInfoReqResolvesNpcByVisualIdOnCurrentMap()
        {
            // Official wire: `req_info 6 2 <mapNpcVisualId>` -> `e_info 10 <npcVNum> ...`.
            // Type 6 is live-map lookup discriminated by VisualType in TargetVNum and the
            // VisualId in MateVNum.
            await new Spec("Asking about an npc on the map replies with its entry")
                .Given(NpcIsOnMap)
                .WhenAsync(RequestingMapInfoForNpc)
                .Then(EInfoForVNum909ShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MapEntityInfoReqResolvesMonsterByVisualIdOnCurrentMap()
        {
            // Official wire: `req_info 6 3 <mapMonsterVisualId>` -> `e_info 10 <vnum> ...`.
            await new Spec("Asking about a monster on the map replies with its entry")
                .Given(MonsterIsOnMap)
                .WhenAsync(RequestingMapInfoForMonster)
                .Then(EInfoForVNum25ShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MateInfoReqWithoutMateVNumIsMateLookupNoOp()
        {
            // `req_info 6 <mateTransportId>` single-arg form routes to the mate-lookup
            // branch. There is no runtime Mate collection yet, so this no-ops like an
            // unknown mate id.
            await new Spec("Asking about a mate sends nothing")
                .WhenAsync(RequestingMateInfoForUnknownTransportId)
                .Then(NoEInfoNpcMonsterPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(EquipmentType.MainWeapon, 1)]
        [DataRow(EquipmentType.Armor, 1)]
        [DataRow(EquipmentType.Ring, 0)]
        public async Task TheBetWindowIsFilledForAWeaponOrAnArmour(EquipmentType slot, int answers)
        {
            Session.Character.Hold(new WearableInstance(new Item { VNum = 1, Type = NoscorePocketType.Equipment, EquipmentSlot = slot },
                Mock.Of<ILogger<WearableInstance>>(), World.LogLanguageLocalizer), NoscorePocketType.Equipment, 6);

            await ExecuteAsync(new ReqInfoPacket { ReqType = ReqInfoType.BetOptions, TargetVNum = 6 });

            Assert.AreEqual(answers, Session.LastPackets.OfType<ZiSucPacket>()
                .Count(p => p.State == OptionWindowState.Current && p.OptionCount == 0));
        }

        [TestMethod]
        public async Task MapEntityInfoReqForUnsupportedVisualTypeIsQuietNoOp()
        {
            // VisualType.Player via req_info 6 is currently unwired — the handler drops at
            // Debug level instead of spamming WARN.
            await new Spec("Asking about a player as a map entity sends nothing")
                .WhenAsync(RequestingMapInfoForPlayer)
                .Then(NoEInfoNpcMonsterPacketShouldBeSent)
                .ExecuteAsync();
        }

        // --- Givens ---

        private void NpcIsOnMap()
        {
            Session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto>
                {
                    new()
                    {
                        MapNpcId = 73680,
                        MapId = Session.Character.MapInstance.Map.MapId,
                        MapX = 34,
                        MapY = 122,
                        VNum = 909,
                    }
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new()
                    {
                        NpcMonsterVNum = 909,
                        Level = 71,
                        MaxHp = 21450,
                        MaxMp = 1863,
                        Name = new I18NString(),
                    }
                }));
        }

        private void MonsterIsOnMap()
        {
            Session.Character.MapInstance.LoadMonsters(
                new List<MapMonsterDto>
                {
                    new()
                    {
                        MapMonsterId = 2848,
                        MapId = Session.Character.MapInstance.Map.MapId,
                        MapX = 3,
                        MapY = 3,
                        VNum = 25,
                    }
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new()
                    {
                        NpcMonsterVNum = 25,
                        Level = 2,
                        MaxHp = 175,
                        MaxMp = 15,
                        Name = new I18NString(),
                    }
                }));
        }

        // --- Whens ---

        private Task RequestingPlayerInfoForSelf() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.PlayerInfo,
            TargetVNum = Session.Character.VisualId,
        });

        private Task RequestingPlayerInfoForUnknownVisualId() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.PlayerInfo,
            TargetVNum = 99999,
        });

        private Task RequestingNpcInfoByVNum() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.NpcInfo,
            TargetVNum = 303,
        });

        private Task RequestingNpcInfoForUnknownVNum() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.NpcInfo,
            TargetVNum = 99999,
        });

        private Task RequestingMapInfoForNpc() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.MateInfo,
            TargetVNum = (long)VisualType.Npc,
            MateVNum = 73680,
        });

        private Task RequestingMapInfoForMonster() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.MateInfo,
            TargetVNum = (long)VisualType.Monster,
            MateVNum = 2848,
        });

        private Task RequestingMateInfoForUnknownTransportId() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.MateInfo,
            TargetVNum = 12345,
            MateVNum = null,
        });

        private Task RequestingMapInfoForPlayer() => ExecuteAsync(new ReqInfoPacket
        {
            ReqType = ReqInfoType.MateInfo,
            TargetVNum = (long)VisualType.Player,
            MateVNum = (int)Session.Character.VisualId,
        });

        private Task ExecuteAsync(ReqInfoPacket packet)
        {
            Session.LastPackets.Clear();
            return Handler.ExecuteAsync(packet, Session);
        }

        // --- Thens ---

        private void ThePlayerHasTheIntroduction_(string text) => Session.Character.Biography = text;

        private void TheCardShouldShowTheIntroduction_(string text) =>
            Assert.AreEqual(text, Session.LastPackets.OfType<TcInfoPacket>().Single().Biography);

        private void TheCardShouldShowNoFamily()
        {
            var card = Session.LastPackets.OfType<TcInfoPacket>().Single();
            Assert.IsNull(card.FamilyId);
            Assert.IsNull(card.FamilyName);
        }

        private void TcInfoPacketShouldBeSent() =>
            Assert.IsTrue(Session.LastPackets.Any(p => p is TcInfoPacket));

        private void NoTcInfoShouldBeSent() =>
            Assert.IsFalse(Session.LastPackets.Any(p => p is TcInfoPacket));

        private void EInfoForVNum303ShouldBeSent() =>
            Assert.IsTrue(Session.LastPackets.Any(p => p is EInfoNpcMonsterPacket pkt && pkt.NpcMonsterVNum == 303 && pkt.Level == 35));

        private void EInfoForVNum909ShouldBeSent() =>
            Assert.IsTrue(Session.LastPackets.Any(p => p is EInfoNpcMonsterPacket pkt && pkt.NpcMonsterVNum == 909 && pkt.Level == 71));

        private void EInfoForVNum25ShouldBeSent() =>
            Assert.IsTrue(Session.LastPackets.Any(p => p is EInfoNpcMonsterPacket pkt && pkt.NpcMonsterVNum == 25 && pkt.Level == 2));

        private void NoEInfoNpcMonsterPacketShouldBeSent() =>
            Assert.IsFalse(Session.LastPackets.Any(p => p is EInfoNpcMonsterPacket));
    }
}
