//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.ExchangeService;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Observability;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.ClientPackets.Bank;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.Packets.ClientPackets.Bazaar;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading.Tasks;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class WorldPacketHandlingStrategyTests
    {
        private TestWorld World;
        private ClientSession Session;
        private readonly List<string> Handled = new();

        private readonly ConcurrentBag<(string Instrument, KeyValuePair<string, object?>[] Tags)> Measurements = new();
        private MeterListener? Listener;

        [TestCleanup]
        public void Cleanup() => Listener?.Dispose();

        [TestInitialize]
        public async Task SetupAsync()
        {
            var listener = new MeterListener
            {
                InstrumentPublished = (instrument, published) =>
                {
                    if (instrument.Meter.Name == NosCoreTelemetry.MeterName)
                    {
                        published.EnableMeasurementEvents(instrument);
                    }
                },
            };
            listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) => Measurements.Add((instrument.Name, tags.ToArray())));
            listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) => Measurements.Add((instrument.Name, tags.ToArray())));
            listener.Start();
            Listener = listener;

            World = await TestWorld.CreateAsync();
            Handled.Clear();
            Session = await World.CreateSessionAsync(Handlers(), isLoadingIn: true);
            Session.KeepAlive.LastIdentity = 1;
        }

        private List<IPacketHandler> Handlers() =>
        [
            new RecordingHandler<SetMaintenancePacket>(Handled),
            new RecordingHandler<SelectPacket>(Handled),
            new RecordingHandler<ClientGuriPacket>(Handled),
            new RecordingHandler<GboxPacket>(Handled),
            new RecordingHandler<RemovePacket>(Handled),
            new RecordingHandler<SortOpenPacket>(Handled),
            new RecordingHandler<ISortPacket>(Handled),
            new RecordingHandler<BiPacket>(Handled),
            new RecordingHandler<UseItemPacket>(Handled),
            new RecordingHandler<PutPacket>(Handled),
            new RecordingHandler<UpgradePacket>(Handled),
            new RecordingHandler<WearPacket>(Handled),
            new RecordingHandler<NrunPacket>(Handled),
            new RecordingHandler<UseSkillPacket>(Handled),
            new RecordingHandler<SCarrierPacket>(Handled),
            new RecordingHandler<WalkPacket>(Handled),
            new RecordingHandler<RevivalPacket>(Handled),
            new RecordingHandler<ClientSayPacket>(Handled),
            new RecordingHandler<PulsePacket>(Handled),
            new HandlerAskingASilentMaster(),
            new GameStartWithASilentMaster(),
        ];

        [TestMethod]
        public async Task GameMasterCommandRunsForAGameMaster()
        {
            await new Spec("Game master command runs for a game master")
                .Given(AccountAuthorityIs_, AuthorityType.GameMaster)
                .WhenAsync(AGameMasterCommandArrives)
                .Then(Packet_ShouldHaveRun, nameof(SetMaintenancePacket))
                .And(TheCommandShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameMasterCommandIsRefusedForAUser()
        {
            await new Spec("Game master command is refused for a user")
                .Given(AccountAuthorityIs_, AuthorityType.User)
                .WhenAsync(AGameMasterCommandArrives)
                .Then(Packet_ShouldNotHaveRun, nameof(SetMaintenancePacket))
                .And(NoCommandShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameMasterCommandIsRefusedBelowUserAuthority()
        {
            await new Spec("Game master command is refused below user authority")
                .Given(AccountAuthorityIs_, AuthorityType.Banned)
                .WhenAsync(AGameMasterCommandArrives)
                .Then(Packet_ShouldNotHaveRun, nameof(SetMaintenancePacket))
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(AuthorityType.GameMaster, 1)]
        [DataRow(AuthorityType.User, 0)]
        public async Task ACommandWithoutItsArgumentsIsAnsweredWithItsHelp(AuthorityType authority, int answers)
        {
            AccountAuthorityIs_(authority);
            ThePlayerIsInTheGame();

            await FromNetwork(new SetMaintenancePacket { Header = "$SetMaintenance", TypedArguments = 0 });

            Packet_ShouldNotHaveRun(nameof(SetMaintenancePacket));
            NoCommandShouldBeRecorded();
            Assert.AreEqual(answers, Session.LastPackets.OfType<SayPacket>().Count(p => p.Message == new SetMaintenancePacket().Help()));
        }

        [TestMethod]
        [DataRow("$SetGold", AuthorityType.GameMaster, "$SetGold Gold [Name]")]
        [DataRow("$Nothing", AuthorityType.GameMaster, "$Help")]
        [DataRow("$SetGold", AuthorityType.User, null)]
        [DataRow("nothing", AuthorityType.GameMaster, null)]
        public async Task ALineThatCannotBeReadAsACommandIsAnsweredToStaff(string header, AuthorityType authority, string? answer)
        {
            AccountAuthorityIs_(authority);
            ThePlayerIsInTheGame();

            await FromNetwork(new UnresolvedPacket { Header = header });

            Assert.AreEqual(answer, Session.LastPackets.OfType<SayPacket>().SingleOrDefault()?.Message);
        }

        [TestMethod]
        public async Task AHandledPacketIsCountedUnderItsHeader()
        {
            await new Spec("A handled packet is counted under its header")
                .Given(TheSessionIsOnTheCharacterScreen)
                .WhenAsync(ASelectArrives)
                .Then(_ShouldHaveBeenRecordedWith_, "noscore.packets.handled", ("packet.header", (object)"select"))
                .And(_ShouldHaveBeenRecordedWith_, "noscore.packets.duration", ("packet.header", (object)"select"))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedPacketIsCountedUnderItsReason()
        {
            await new Spec("A refused packet is counted under its reason")
                .Given(AccountAuthorityIs_, AuthorityType.User)
                .WhenAsync(AGameMasterCommandArrives)
                .Then(_ShouldHaveBeenRecordedWith_, "noscore.packets.refused", ("reason", (object)"authority"))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerInTheWorldStaysThereWhenTheMasterDoesNotAnswer()
        {
            ThePlayerIsInTheGame();

            await FromNetwork(new CBuyPacket { Header = "c_buy", BazaarId = 1, VNum = 1012, Amount = 1, Price = 50 });

            Assert.IsFalse(Session.IsClosing);
            Assert.AreEqual(Game18NConstString.SorryThisIsCurrentlyUnavailable, Session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AWorldEntryTheMasterDoesNotAnswerFails()
        {
            Assert.AreEqual(SessionState.EnteringGame, Session.Life.State);

            // The connection closes on a failure that gets out of the handler.
            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => FromNetwork(new GameStartPacket { Header = "game_start" }));
        }

        [TestMethod]
        public async Task CharacterScreenPacketIsRefusedWhileMfaIsPending()
        {
            await new Spec("Character screen packet is refused while MFA is pending")
                .Given(AccountHasMfaAndItIsNotValidated)
                .WhenAsync(ASelectArrives)
                .Then(Packet_ShouldNotHaveRun, nameof(SelectPacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CharacterScreenPacketRunsOnceMfaIsValidated()
        {
            await new Spec("Character screen packet runs once MFA is validated")
                .Given(AccountHasMfaAndItIsNotValidated)
                .And(MfaIsValidated)
                .WhenAsync(ASelectArrives)
                .Then(Packet_ShouldHaveRun, nameof(SelectPacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MfaCodeIsAcceptedWhileMfaIsPending()
        {
            await new Spec("MFA code is accepted while MFA is pending")
                .Given(AccountHasMfaAndItIsNotValidated)
                .WhenAsync(AnMfaCodeArrives)
                .Then(Packet_ShouldHaveRun, typeof(ClientGuriPacket).Name)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(nameof(RemovePacket))]
        [DataRow(nameof(SortOpenPacket))]
        [DataRow(nameof(ISortPacket))]
        [DataRow(nameof(BiPacket))]
        [DataRow(nameof(UseItemPacket))]
        [DataRow(nameof(WearPacket))]
        [DataRow(nameof(NrunPacket))]
        [DataRow(nameof(SCarrierPacket))]
        [DataRow(nameof(ClientGuriPacket))]
        [DataRow(nameof(PutPacket))]
        [DataRow(nameof(UpgradePacket))]
        [DataRow(nameof(UseSkillPacket))]
        public async Task PacketOutsideTheTradeScopeIsRefusedDuringAnExchange(string packet)
        {
            await new Spec("A packet the trade scope does not admit is refused during an exchange")
                .Given(TheCharacterIsInAnExchange)
                .WhenAsync(A_Arrives, packet)
                .Then(Packet_ShouldNotHaveRun, packet)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(nameof(RemovePacket))]
        [DataRow(nameof(SortOpenPacket))]
        [DataRow(nameof(ISortPacket))]
        [DataRow(nameof(BiPacket))]
        [DataRow(nameof(UseItemPacket))]
        [DataRow(nameof(WearPacket))]
        [DataRow(nameof(NrunPacket))]
        [DataRow(nameof(SCarrierPacket))]
        [DataRow(nameof(ClientGuriPacket))]
        [DataRow(nameof(PutPacket))]
        [DataRow(nameof(UpgradePacket))]
        [DataRow(nameof(UseSkillPacket))]
        public async Task PacketOutsideTheTradeScopeIsRefusedInAShop(string packet)
        {
            await new Spec("A packet the trade scope does not admit is refused in a shop")
                .Given(TheCharacterIsInAShop)
                .WhenAsync(A_Arrives, packet)
                .Then(Packet_ShouldNotHaveRun, packet)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(nameof(GboxPacket))]
        [DataRow(nameof(RemovePacket))]
        [DataRow(nameof(SortOpenPacket))]
        [DataRow(nameof(ISortPacket))]
        [DataRow(nameof(BiPacket))]
        [DataRow(nameof(UseItemPacket))]
        [DataRow(nameof(WearPacket))]
        [DataRow(nameof(NrunPacket))]
        [DataRow(nameof(UseSkillPacket))]
        [DataRow(nameof(SCarrierPacket))]
        public async Task PacketRunsForAnAliveCharacterOutsideAnyTrade(string packet)
        {
            await new Spec("A packet runs for an alive character who is not trading, mounted or transformed")
                .WhenAsync(A_Arrives, packet)
                .Then(Packet_ShouldHaveRun, packet)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(nameof(UseItemPacket))]
        [DataRow(nameof(GboxPacket))]
        [DataRow(nameof(UseSkillPacket))]
        public async Task PacketNotAdmittedWhileDeadIsRefusedWhileDead(string packet)
        {
            await new Spec("A packet without the while-dead scope is refused while dead")
                .Given(TheCharacterIsDead)
                .WhenAsync(A_Arrives, packet)
                .Then(Packet_ShouldNotHaveRun, packet)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(nameof(ClientSayPacket))]
        [DataRow(nameof(PulsePacket))]
        [DataRow(nameof(RevivalPacket))]
        public async Task PacketAdmittedWhileDeadRunsWhileDead(string packet)
        {
            await new Spec("A packet with the while-dead scope runs while dead")
                .Given(TheCharacterIsDead)
                .WhenAsync(A_Arrives, packet)
                .Then(Packet_ShouldHaveRun, packet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASealedPlayerWalks()
        {
            await new Spec("A player sealed in Glacernon can walk")
                .Given(TheCharacterIsSealed)
                .WhenAsync(A_Arrives, nameof(WalkPacket))
                .Then(Packet_ShouldHaveRun, nameof(WalkPacket))
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(nameof(UseItemPacket))]
        [DataRow(nameof(UseSkillPacket))]
        public async Task ASealedPlayerDoesNothingElse(string packet)
        {
            await new Spec("A player sealed in Glacernon neither fights nor uses items")
                .Given(TheCharacterIsSealed)
                .WhenAsync(A_Arrives, packet)
                .Then(Packet_ShouldNotHaveRun, packet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastWhileSealedIsCancelled()
        {
            await new Spec("A player sealed in Glacernon who casts gets a cancel, or their client would stop walking")
                .Given(ThePlayerIsInTheGame)
                .And(TheCharacterIsSealed)
                .WhenAsync(A_Arrives, nameof(UseSkillPacket))
                .Then(TheCastShouldBeCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastSentJustBeforeAFallIsCancelled()
        {
            await new Spec("A cast that arrives after its player fell gets a cancel")
                .Given(ThePlayerIsInTheGame)
                .And(TheCharacterIsDead)
                .WhenAsync(A_Arrives, nameof(UseSkillPacket))
                .Then(TheCastShouldBeCancelled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameMasterCommandRunsWhileDead()
        {
            await new Spec("Game master command runs while dead")
                .Given(AccountAuthorityIs_, AuthorityType.GameMaster)
                .And(TheCharacterIsDead)
                .WhenAsync(AGameMasterCommandArrives)
                .Then(Packet_ShouldHaveRun, nameof(SetMaintenancePacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketDispatchedByTheServerIsRefusedWhileDead()
        {
            await new Spec("A packet the server dispatches itself is refused while dead too")
                .Given(TheCharacterIsDead)
                .WhenAsync(TheServerDispatches_, nameof(UseItemPacket))
                .Then(Packet_ShouldNotHaveRun, nameof(UseItemPacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketAfterTheCounterWrapsRuns()
        {
            await new Spec("The client follows 65534 with 0, so that packet runs")
                .Given(TheLastPacketWasNumbered_, (ushort)(ushort.MaxValue - 1))
                .WhenAsync(A_Arrives, nameof(PulsePacket))
                .Then(Packet_ShouldHaveRun, nameof(PulsePacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketNumbered65535IsRefused()
        {
            await new Spec("The client never sends 65535, so a packet numbered 65535 is refused")
                .Given(TheLastPacketWasNumbered_, (ushort)(ushort.MaxValue - 1))
                .WhenAsync(APulseNumbered_, ushort.MaxValue)
                .Then(Packet_ShouldNotHaveRun, nameof(PulsePacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketThatSkipsANumberIsRefused()
        {
            await new Spec("A packet that skips a number is refused")
                .WhenAsync(APulseNumbered_, (ushort)3)
                .Then(Packet_ShouldNotHaveRun, nameof(PulsePacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RevivalIsRefusedWhileAlive()
        {
            await new Spec("Revival is refused while alive, without a message")
                .WhenAsync(A_Arrives, nameof(RevivalPacket))
                .Then(Packet_ShouldNotHaveRun, nameof(RevivalPacket))
                .And(NoMessageShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SkillReachesItsHandlerWhileVehicled()
        {
            await new Spec("A skill sent from a vehicle reaches its handler, which answers it with a cancel")
                .Given(TheCharacterIsVehicled)
                .WhenAsync(A_Arrives, nameof(UseSkillPacket))
                .Then(Packet_ShouldHaveRun, nameof(UseSkillPacket))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SpecialistHolderIsRefusedWhileTransformed()
        {
            await new Spec("Storing a specialist is refused while transformed, with the client's message")
                .Given(ThePlayerIsInTheGame)
                .And(TheCharacterIsTransformed)
                .WhenAsync(A_Arrives, nameof(SCarrierPacket))
                .Then(Packet_ShouldNotHaveRun, nameof(SCarrierPacket))
                .And(MessageShouldBe_, Game18NConstString.CantPutSpecialistInHolderWhileTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PacketWithoutARefusalRunsWhileTransformedOrVehicled()
        {
            await new Spec("A packet that declares no refusal runs while transformed and vehicled")
                .Given(TheCharacterIsTransformed)
                .And(TheCharacterIsVehicled)
                .WhenAsync(A_Arrives, nameof(UseItemPacket))
                .Then(Packet_ShouldHaveRun, nameof(UseItemPacket))
                .ExecuteAsync();
        }

        private void TheCharacterIsInAnExchange() => Session.Character.Occupation = OccupationState.Trading;

        private void TheCharacterIsInAShop() => Session.Character.Occupation = OccupationState.KeepingShop;

        private void TheCharacterIsSealed()
        {
            TheCharacterIsDead();
            Session.Character.DownState = LifeState.Sealed;
        }

        private void TheCharacterIsDead() => Session.Character.IsAlive = false;

        private void TheCharacterIsVehicled() => Session.Character.Mount();

        private void ThePlayerIsInTheGame()
        {
            Session.Life.TryFire(SessionTrigger.StartGame);
            Assert.IsTrue(Session.Life.TryFire(SessionTrigger.ShowMap));
            Assert.IsTrue(Session.Life.TryFire(SessionTrigger.Arrive));
        }

        private void TheCharacterIsTransformed() => Session.Character.Transform();

        private Task A_Arrives(string packet) => FromNetwork(PacketNamed(packet));

        private void TheLastPacketWasNumbered_(ushort id) => Session.KeepAlive.LastIdentity = id;

        private Task APulseNumbered_(ushort id)
        {
            var packet = PacketNamed(nameof(PulsePacket));
            packet.KeepAliveId = id;
            return Session.HandlePacketsAsync(new[] { packet }, true);
        }

        private Task TheServerDispatches_(string packet) => Session.HandlePacketsAsync(new[] { PacketNamed(packet) });

        private static IPacket PacketNamed(string name) => name switch
        {
            nameof(GboxPacket) => new GboxPacket { Header = "gbox", Type = BankActionType.DepositGold, Amount = 1 },
            nameof(RemovePacket) => new RemovePacket { Header = "remove", InventorySlot = EquipmentType.MainWeapon },
            nameof(SortOpenPacket) => new SortOpenPacket { Header = "sortopen" },
            nameof(ISortPacket) => new ISortPacket { Header = "isort", PocketType = PocketType.Main },
            nameof(BiPacket) => new BiPacket { Header = "b_i", PocketType = PocketType.Main, Option = RequestDeletionType.Confirmed },
            nameof(UseItemPacket) => new UseItemPacket { Header = "u_i", Type = PocketType.Main },
            nameof(PutPacket) => new PutPacket { Header = "put", PocketType = PocketType.Main, Amount = 1 },
            nameof(UpgradePacket) => new UpgradePacket { Header = "up_gr", UpgradeType = UpgradePacketType.UpgradeItem },
            nameof(ClientGuriPacket) => new ClientGuriPacket { Header = "guri", Type = GuriPacketType.TextInput },
            nameof(WearPacket) => new WearPacket { Header = "wear" },
            nameof(NrunPacket) => new NrunPacket { Header = "n_run", Runner = NrunRunnerType.OpenBankFacilities },
            nameof(UseSkillPacket) => new UseSkillPacket { Header = "u_s", TargetVisualType = VisualType.Monster },
            nameof(SCarrierPacket) => new SCarrierPacket { Header = "s_carrier" },
            nameof(WalkPacket) => new WalkPacket { Header = "walk" },
            nameof(RevivalPacket) => new RevivalPacket { Header = "revival", Type = RevivalType.AtSavePoint },
            nameof(ClientSayPacket) => new ClientSayPacket { Header = "say", Message = "hello" },
            nameof(PulsePacket) => new PulsePacket { Header = "pulse", Tick = 60 },
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        private void TheCastShouldBeCancelled() =>
            Assert.AreEqual(CancelPacketType.CancelCast, Session.LastPackets.OfType<CancelPacket>().Single().Type);

        private void NoMessageShouldBeSent() => Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());

        private void MessageShouldBe_(Game18NConstString message) =>
            Assert.AreEqual(message, Session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void AccountAuthorityIs_(AuthorityType authority) => Session.Account.Authority = authority;

        private void TheCommandShouldBeRecorded() =>
            Assert.AreEqual(1, World.RecordedActions().Count(r => r.CharacterId == Session.Character.CharacterId
                && r.Action.Type == PlayerActionType.CommandUsed));

        private void NoCommandShouldBeRecorded() => Assert.AreEqual(0, World.RecordedActions().Count);

        private void TheSessionIsOnTheCharacterScreen()
        {
            Session = World.SignInAgain(Session, Handlers());
            Session.KeepAlive.LastIdentity = 1;
        }

        private void AccountHasMfaAndItIsNotValidated()
        {
            var account = Session.Account;
            account.MfaSecret = TestMfa.CreateSecret();
            Session = World.Reconnect(Session, Handlers());
            Session.KeepAlive.LastIdentity = 1;
            Session.AwaitCode(account);
        }

        private void MfaIsValidated() => Session.Life.TryFire(SessionTrigger.SignIn);

        private Task AGameMasterCommandArrives() =>
            FromNetwork(new SetMaintenancePacket { Header = "$SetMaintenance" });

        private Task ASelectArrives() => FromNetwork(new SelectPacket { Header = "select", Slot = 1 });

        private Task AnMfaCodeArrives() => FromNetwork(new ClientGuriPacket
        {
            Header = "guri",
            Type = GuriPacketType.TextInputReply,
            Argument = 3,
            VisualId = 0,
            Value = "123456",
        });

        private Task FromNetwork(IPacket packet)
        {
            packet.KeepAliveId = Session.KeepAlive.LastIdentity == ushort.MaxValue - 1
                ? (ushort)0
                : (ushort)((Session.KeepAlive.LastIdentity ?? 0) + 1);
            return Session.HandlePacketsAsync(new[] { packet }, true);
        }

        // Other tests record on the same meter at the same time, so only presence is checked.
        private void _ShouldHaveBeenRecordedWith_(string instrument, (string Key, object Value) tag) =>
            Assert.IsTrue(Measurements.Any(m => m.Instrument == instrument
                && m.Tags.Any(t => t.Key == tag.Key && Equals(t.Value, tag.Value))), instrument);

        private void Packet_ShouldHaveRun(string name) => CollectionAssert.Contains(Handled, name);

        private void Packet_ShouldNotHaveRun(string name) => CollectionAssert.DoesNotContain(Handled, name);

        private sealed class HandlerAskingASilentMaster : PacketHandler<CBuyPacket>, IWorldPacketHandler
        {
            public override Task ExecuteAsync(CBuyPacket packet, ClientSession clientSession) =>
                throw new MasterUnavailableException("GetBazaar", new TimeoutException());
        }

        private sealed class GameStartWithASilentMaster : PacketHandler<GameStartPacket>, IWorldPacketHandler
        {
            public override Task ExecuteAsync(GameStartPacket packet, ClientSession clientSession)
            {
                clientSession.Life.TryFire(SessionTrigger.StartGame);
                throw new MasterUnavailableException("GetHost", new TimeoutException());
            }
        }

        private sealed class RecordingHandler<TPacket>(List<string> handled) : PacketHandler<TPacket>, IWorldPacketHandler
            where TPacket : IPacket
        {
            public override Task ExecuteAsync(TPacket packet, ClientSession clientSession)
            {
                handled.Add(typeof(TPacket).Name);
                return Task.CompletedTask;
            }
        }
    }
}
