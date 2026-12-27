//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.Packets.ServerPackets.Event;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class PlayerRevivalHandlerTests
    {
        private TestWorld World;
        private PlayerRevivalHandler _handler;
        private ClientSession _session;
        private ClientSession _killerSession;
        private Mock<IFactionWarService> _factionWar;
        private Mock<IQuestService> _quests;
        private Mock<IPlayerRevivalService> _revival;
        private readonly List<DlgiPacket> _questions = [];
        private Mock<IEquipmentStatsService> _equipment;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _killerSession = await World.CreateSessionAsync();
            _factionWar = World.Freeze<Mock<IFactionWarService>>();
            _quests = World.Freeze<Mock<IQuestService>>();
            _revival = World.Freeze<Mock<IPlayerRevivalService>>();
            _revival.Setup(r => r.AskHowToRevive(It.IsAny<PlayerComponentBundle>(), It.IsAny<DlgiPacket>()))
                .Callback((PlayerComponentBundle _, DlgiPacket question) => _questions.Add(question));
            _equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            _equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            World.UseRealHandlersOf<PlayerFellEvent>();
            _handler = World.Create<PlayerRevivalHandler>();
        }

        [TestMethod]
        public async Task AnEnemyKillInGlacernonCountsForTheWarInsteadOfCostingDignity()
        {
            await new Spec("Falling to an enemy in Glacernon costs no dignity and counts toward the faction war")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInGlacernon)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(DignityShouldBe_, (short)0)
                .And(TheKillShouldBeRecorded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallInGlacernonWithoutAnEnemyStillCostsDignity()
        {
            await new Spec("Falling in Glacernon to anything but a player costs dignity as anywhere else")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)70)
                .And(TheCharacterIsInGlacernon)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DignityShouldBe_, (short)-50)
                .And(NoKillShouldBeRecorded)
                .And(TheReviveQuestionShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEnemyKillInGlacernonCountsForTheKillersQuests()
        {
            await new Spec("A kill the faction war counts also counts towards the killer's quests")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInGlacernon)
                .And(TheWarCountsTheKill_, true)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(TheKillerShouldBeCreditedForQuests_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillByASummonInGlacernonCountsForItsPlayer()
        {
            await new Spec("A player who falls to an enemy's summon falls to that enemy")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInGlacernon)
                .And(TheWarCountsTheKill_, true)
                .WhenAsync(PlayerDiesKilledByTheOtherPlayersSummon)
                .Then(TheKillerShouldBeCreditedForQuests_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillBetweenAlliesInGlacernonCountsForNoQuest()
        {
            await new Spec("A kill the faction war does not count does not count towards any quest either")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInGlacernon)
                .And(TheWarCountsTheKill_, false)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(TheKillerShouldBeCreditedForQuests_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailureInTheKillersQuestsStillSealsTheVictim()
        {
            await new Spec("The victim is sealed even when crediting the killer's quests fails")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInGlacernon)
                .And(TheWarCountsTheKill_, true)
                .And(TheKillersQuestsFail)
                .WhenAsync(PlayerDiesKilledByOtherPlayerWhileTheFailureReachesTheBoundary)
                .Then(TheVictimShouldBeSealedInsteadOfAsked)
                .ExecuteAsync();
        }

        private void TheKillersQuestsFail() =>
            _quests.Setup(q => q.OnEnemyPlayerDefeatedAsync(It.IsAny<PlayerComponentBundle>()))
                .ThrowsAsync(new InvalidOperationException());

        private Task PlayerDiesKilledByOtherPlayerWhileTheFailureReachesTheBoundary() =>
            Assert.ThrowsExactlyAsync<InvalidOperationException>(PlayerDiesKilledByOtherPlayer);

        private void TheVictimShouldBeSealedInsteadOfAsked()
        {
            _revival.Verify(r => r.SealUntilReturn(It.IsAny<PlayerComponentBundle>()), Times.Once);
            Assert.IsEmpty(_questions);
        }

        private void TheWarCountsTheKill_(bool counted) =>
            _factionWar.Setup(w => w.RecordKillAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>()))
                .ReturnsAsync(counted);

        private void TheKillerShouldBeCreditedForQuests_(int times)
        {
            var killer = _killerSession.Character.CharacterId;
            _quests.Verify(q => q.OnEnemyPlayerDefeatedAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == killer)), Times.Exactly(times));
        }

        private void TheReviveQuestionShouldBeOpen() => Assert.HasCount(1, _questions);

        private void TheCharacterIsInGlacernon() => _session.Character.MapInstance.IsAct4 = true;

        private void TheKillShouldBeRecorded()
        {
            var killer = _killerSession.Character.CharacterId;
            var victim = _session.Character.CharacterId;
            _factionWar.Verify(w => w.RecordKillAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == killer),
                It.Is<PlayerComponentBundle>(p => p.CharacterId == victim)), Times.Once);
        }

        private void NoKillShouldBeRecorded() =>
            _factionWar.Verify(w => w.RecordKillAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>()), Times.Never);

        [TestMethod]
        public async Task NonPlayerVictimIsIgnored()
        {
            var victim = new Mock<IAliveEntity>();
            victim.SetupGet(v => v.VisualType).Returns(VisualType.Monster);
            await _handler.Handle(new EntityDiedEvent(victim.Object, null));
        }

        [TestMethod]
        public async Task PlayerDeathZeroesHpKeepsMpAndCostsItsLevelInDignity()
        {
            await new Spec("Player death sets HP to 0, keeps MP and costs as much dignity as the character's level")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)12)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(HpShouldBe_, 0)
                .And(MpShouldBe_, 500)
                .And(DignityShouldBe_, (short)-12)
                .And(ThePlayerShouldBeToldTheDignityChangedBy_, -12)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeathThatDropsDignityIntoALowerBandShowsTheNewIconToTheOthers()
        {
            await new Spec("A death that crosses a dignity band sends the others a fresh in with the new icon")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)-95)
                .And(CharacterLevelIs_, (byte)12)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(TheOthersShouldSeeTheIcon_, (ExtendedReputationType)(-(int)DignityType.Dubious))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeathThatStaysInTheSameDignityBandSendsTheOthersNothing()
        {
            await new Spec("A death that keeps the dignity band sends the others no in")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)-120)
                .And(CharacterLevelIs_, (byte)12)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(TheOthersShouldNotBeSentAnIn)
                .ExecuteAsync();
        }

        private void TheOthersShouldSeeTheIcon_(ExtendedReputationType icon)
        {
            var shown = _session.Character.MapInstance.LastPackets.OfType<InPacket>().Single(packet => packet.VisualId == _session.Character.VisualId);
            Assert.AreEqual((short)icon, shown.InCharacterSubPacket.NotNull().ReputIco);
        }

        private void TheOthersShouldNotBeSentAnIn() =>
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<InPacket>().Any(packet => packet.VisualId == _session.Character.VisualId));

        [TestMethod]
        public async Task APlayerKilledWhileSittingIsNoLongerSitting()
        {
            await new Spec("A player killed while sitting at a meal stands up with the meal gone")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsSittingAtAMeal)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(EveryoneShouldSeeTheCharacterStanding)
                .And(TheMealShouldBeGone)
                .ExecuteAsync();
        }

        private void TheCharacterIsSittingAtAMeal()
        {
            _session.Character.IsSitting = true;
            _session.Character.Digestion.Food.Add(50, 50);
        }

        private void TheMealShouldBeGone() => Assert.IsTrue(_session.Character.Digestion.Food.IsEmpty);

        private void EveryoneShouldSeeTheCharacterStanding() =>
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<RestPacket>().Single().IsSitting);

        [TestMethod]
        public async Task DyingBelowLevelTenCostsNoDignity()
        {
            await new Spec("A character below level 10 loses no dignity on death")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)8)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DignityShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnArmourShellCutsTheDignityADeathCosts()
        {
            await new Spec("The armour shell's reduced dignity loss takes its percentage off the death's cost")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)70)
                .And(TheArmourShellsReduceDignityLossBy_, 50)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DignityShouldBe_, (short)-25)
                .And(ThePlayerShouldBeToldTheDignityChangedBy_, -25)
                .ExecuteAsync();
        }

        private void TheArmourShellsReduceDignityLossBy_(int percent) =>
            _equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None with { DignityLossReduction = percent });

        [TestMethod]
        public async Task DeathCostsAtMostFiftyDignity()
        {
            await new Spec("A character above level 50 loses 50 dignity on death")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)70)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DignityShouldBe_, (short)-50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DignityClampsAtMinusOneThousandFloor()
        {
            await new Spec("Dignity never drops below -1000 on repeated deaths")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)-980)
                .And(CharacterLevelIs_, (byte)70)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DignityShouldBe_, (short)-1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallShowsTheDeathEffectAndWaitsForAnAnswer()
        {
            await new Spec("A fall on a normal map sends the death effect and sends the player home if the question goes unanswered")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)70)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(TheDeathEffectShouldBeShown)
                .And(TheDignityShouldBeSentOnce)
                .And(TheUnansweredReviveShouldBeTimed_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnansweredArenaFallGoesToTheSavePoint()
        {
            await new Spec("An arena fall left unanswered is timed like any other")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInAnArena)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(TheUnansweredReviveShouldBeTimed_, 1)
                .ExecuteAsync();
        }

        private void TheDignityShouldBeSentOnce() => Assert.AreEqual(1, _session.LastPackets.OfType<FdPacket>().Count());

        private void TheDeathEffectShouldBeShown() =>
            PacketAssert.AreEqual(new EffObPacket { EffectId = 4269 }, _session.LastPackets.OfType<EffObPacket>().Single());

        private void TheUnansweredReviveShouldBeTimed_(int times) =>
            Assert.HasCount(times, _questions);

        [TestMethod]
        public async Task LevelAtOrBelow20GetsFreeReviveDialog()
        {
            await new Spec("Level<=20 death sends the ContinueHereFree dialog")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)20)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DialogQuestionShouldBe_, Game18NConstString.ContinueHereFree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LevelAbove20GetsTenSeedsReviveDialog()
        {
            await new Spec("Level>20 death sends the ContinueHereTenSeeds dialog")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)21)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DialogQuestionShouldBe_, Game18NConstString.ContinueHereTenSeeds)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KilledByOtherPlayerWithHighReputTransfersPortion()
        {
            await new Spec("PK victim with Reput>=50000 transfers level*50 reputation to the killer")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)10)
                .And(VictimHasReputation_, 60000L)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(VictimReputationShouldBe_, 60000L - 10 * 50L)
                .And(KillerReputationShouldBe_, 10 * 50L)
                .And(TheVictimShouldBeToldItLost_, 10 * 50)
                .And(TheVictimsWindowShouldShowReputation_, 60000L - 10 * 50L)
                .And(TheKillerShouldBeToldItGained_, 10 * 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingTurnsAtDefeatingEachOtherDoesNotClimbTheMonthsRanking()
        {
            await new Spec("Two players defeating each other in turn end the round with no more reputation for the month than one win gives")
                .Given(BothPlayersHaveReputation_, 60000L)
                .WhenAsync(ThePlayersDefeatEachOther_Times, 5)
                .Then(TheMonthsReputationShouldBe_And_, 10 * 50L, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADefeatTakesTheReputationOffTheMonthToo()
        {
            await new Spec("The reputation a killer takes also leaves what the victim earned this month")
                .Given(BothPlayersHaveReputation_, 60000L)
                .AndAsync(TheVictimEarns_ThisMonth, 2000L)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(TheMonthsReputationShouldBe_And_, 2000L - 10 * 50L, 10 * 50L)
                .ExecuteAsync();
        }

        private void BothPlayersHaveReputation_(long reputation)
        {
            foreach (var session in new[] { _session, _killerSession })
            {
                session.Character.Level = 10;
                session.Character.Reputation = reputation;
            }
        }

        private Task TheVictimEarns_ThisMonth(long amount) =>
            _session.Character.SetReputationAsync(_session.Character.Reputation + amount);

        private async Task ThePlayersDefeatEachOther_Times(int rounds)
        {
            for (var round = 0; round < rounds; round++)
            {
                await _handler.Handle(new EntityDiedEvent(_session.Character, _killerSession.Character));
                await _handler.Handle(new EntityDiedEvent(_killerSession.Character, _session.Character));
            }
        }

        private void TheMonthsReputationShouldBe_And_(long victim, long killer)
        {
            Assert.AreEqual(victim, _session.Character.MonthlyReputation);
            Assert.AreEqual(killer, _killerSession.Character.MonthlyReputation);
        }

        [TestMethod]
        public async Task WornGearReducesTheReputationAPvpDeathCosts()
        {
            await new Spec("Gear that reduces the reputation lost on death shrinks the share the killer takes")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)10)
                .And(VictimHasReputation_, 60000L)
                .And(TheVictimWearsGearReducingTheReputationLostBy_, 30)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(VictimReputationShouldBe_, 60000L - 350L)
                .And(KillerReputationShouldBe_, 350L)
                .And(TheVictimShouldBeToldItLost_, 350)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KilledByOtherPlayerWithLowReputDoesNotTransfer()
        {
            await new Spec("PK victim with Reput<50000 does not transfer reputation")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)10)
                .And(VictimHasReputation_, 40000L)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(VictimReputationShouldBe_, 40000L)
                .And(KillerReputationShouldBe_, 0L)
                .And(TheVictimShouldBeToldItLost_, 0)
                .And(TheKillerShouldBeToldNothingAboutReputation)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnArenaFallOffersThePaidRevive()
        {
            await new Spec("Falling in an arena asks whether to revive on the spot (revival 2) or go home (revival 1)")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInAnArena)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(DialogQuestionShouldBe_, Game18NConstString.AskRevive)
                .And(TheDialogShouldAnswerWith_And_, RevivalType.InArena, RevivalType.AtSavePoint)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnArenaFallCostsNeitherDignityNorReputation()
        {
            await new Spec("An arena fall leaves dignity and reputation untouched")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(CharacterLevelIs_, (byte)10)
                .And(VictimHasReputation_, 60000L)
                .And(TheCharacterIsInAnArena)
                .WhenAsync(PlayerDiesKilledByOtherPlayer)
                .Then(DignityShouldBe_, (short)0)
                .And(VictimReputationShouldBe_, 60000L)
                .And(KillerReputationShouldBe_, 0L)
                .And(HpShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallInAnInstantCombatIsOutOfIt()
        {
            await new Spec("Falling in an Instant Combat takes the player out of it without asking, and costs no dignity")
                .Given(CharacterHasHpMpAndDignity_, 1000, 500, (short)0)
                .And(TheCharacterIsInAnInstantCombat)
                .WhenAsync(PlayerDiesWithoutKiller)
                .Then(DignityShouldBe_, (short)0)
                .And(NoRevivalQuestionShouldBeAsked)
                .And(TheReturnFromTheInstantCombatShouldBeScheduled)
                .And(TheFallShouldBeShownWithStat)
                .ExecuteAsync();
        }

        private void TheFallShouldBeShownWithStat() =>
            Assert.AreEqual(0, _session.LastPackets.OfType<StatPacket>().Single().Hp);

        private void TheReturnFromTheInstantCombatShouldBeScheduled()
        {
            var player = _session.Character;
            _revival.Verify(r => r.ReturnFromInstantCombatSoon(player), Times.Once);
        }

        private void TheCharacterIsInAnInstantCombat() =>
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.InstantCombatInstance;

        private void NoRevivalQuestionShouldBeAsked() =>
            Assert.IsEmpty(_questions);

        private void TheCharacterIsInAnArena() =>
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.ArenaInstance;

        private void TheDialogShouldAnswerWith_And_(RevivalType yes, RevivalType no)
        {
            var dlg = _questions.Single();
            Assert.AreEqual(yes, ((RevivalPacket)dlg.YesPacket.NotNull()).Type);
            Assert.AreEqual(no, ((RevivalPacket)dlg.NoPacket.NotNull()).Type);
        }

        private void CharacterHasHpMpAndDignity_(int hp, int mp, short dignity)
        {
            _session.Character.Hp = hp;
            _session.Character.Mp = mp;
            _session.Character.Dignity = dignity;
        }

        private void CharacterLevelIs_(byte level)
        {
            _session.Character.Level = level;
        }

        private void TheVictimWearsGearReducingTheReputationLostBy_(int percent)
        {
            var victim = _session.Character.CharacterId;
            _equipment.Setup(e => e.Resolve(It.Is<IAliveEntity>(entity => entity is PlayerComponentBundle
                    && ((PlayerComponentBundle)entity).CharacterId == victim)))
                .Returns(EquipmentStats.None with
                {
                    BCards = [new BCardDto
                    {
                        Type = BCardEffect.OnDeathReduceRepLost.Type(),
                        SubType = BCardEffect.OnDeathReduceRepLost.SubType(),
                        FirstData = percent,
                    }],
                });
        }

        private void VictimHasReputation_(long reput)
        {
            _session.Character.Reputation = reput;
        }

        private async Task PlayerDiesWithoutKiller()
        {
            await _handler.Handle(new EntityDiedEvent(_session.Character, null));
        }

        private async Task PlayerDiesKilledByOtherPlayer()
        {
            await _handler.Handle(new EntityDiedEvent(_session.Character, _killerSession.Character));
        }

        private async Task PlayerDiesKilledByTheOtherPlayersSummon()
        {
            var summon = World.SpawnNpc(map: _killerSession.Character.MapInstance);
            summon.World.AddComponent(summon.Entity, new SummonerComponent(_killerSession.Character.Entity, true, null));
            await _handler.Handle(new EntityDiedEvent(_session.Character, summon));
        }

        private void HpShouldBe_(int expected) => Assert.AreEqual(expected, _session.Character.Hp);

        private void MpShouldBe_(int expected) => Assert.AreEqual(expected, _session.Character.Mp);

        private void DignityShouldBe_(short expected) => Assert.AreEqual(expected, _session.Character.Dignity);

        private void ThePlayerShouldBeToldTheDignityChangedBy_(int change)
        {
            var say = _session.LastPackets.OfType<SayiPacket>().Single(packet => packet.Message == Game18NConstString.DignityReduced);
            Assert.AreEqual(change, Convert.ToInt32(say.Game18NArguments.Single()));
        }

        private void DialogQuestionShouldBe_(Game18NConstString expected)
        {
            Assert.AreEqual(expected, _questions.Single().Question);
        }

        private void VictimReputationShouldBe_(long expected) => Assert.AreEqual(expected, _session.Character.Reputation);

        private void KillerReputationShouldBe_(long expected) => Assert.AreEqual(expected, _killerSession.Character.Reputation);

        private void TheVictimShouldBeToldItLost_(int amount)
        {
            var say = _session.LastPackets.OfType<SayiPacket>().Single(packet => packet.Message == Game18NConstString.ReputationReduced);
            Assert.AreEqual(amount, Convert.ToInt32(say.Game18NArguments.Single()));
        }

        private void TheVictimsWindowShouldShowReputation_(long reputation) =>
            Assert.AreEqual(reputation, _session.LastPackets.OfType<FdPacket>().Last().Reput);

        private void TheKillerShouldBeToldItGained_(int amount)
        {
            var say = _killerSession.LastPackets.OfType<SayiPacket>().Single(packet => packet.Message == Game18NConstString.ReputationIncreased);
            Assert.AreEqual(amount, Convert.ToInt32(say.Game18NArguments.Single()));
        }

        private void TheKillerShouldBeToldNothingAboutReputation() =>
            Assert.IsFalse(_killerSession.LastPackets.OfType<SayiPacket>().Any(packet => packet.Message == Game18NConstString.ReputationIncreased));
    }
}
