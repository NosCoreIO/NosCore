//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Ecs.Extensions;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SkillUseTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.BattleService.SkillUseService Skills;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<IBattleService> BattleService;
        private BuffService Buffs;
        private readonly ILogger<NosCore.GameObject.Services.BattleService.SkillUseService> Logger = new Mock<ILogger<NosCore.GameObject.Services.BattleService.SkillUseService>>().Object;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            BattleService = new Mock<IBattleService>();
            Gear.Setup(g => g.Resolve(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>())).Returns(EquipmentStats.None);
            BattleService.Setup(x => x.Hit(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), It.IsAny<HitArguments>())).ReturnsAsync(true);

            Buffs = World.Create<BuffService>();
            Skills = new NosCore.GameObject.Services.BattleService.SkillUseService(
                Logger,
                World.LogLanguageLocalizer,
                BattleService.Object,
                World.SessionRegistry,
                new SkillCastService(World.InventoryService, World.Clock, Effects.Lasting(Gear.Object), Effects.Held(Buffs, Gear.Object), Buffs, new Mock<NosCore.GameObject.Services.BattleService.IRandomProvider>().Object, Mock.Of<NosCore.GameObject.Services.BattleService.INpcCombatCatalog>(c => c.GetSkillBCards(It.IsAny<short>()) == System.Array.Empty<NosCore.Data.StaticEntities.BCardDto>()), World.Create<NosCore.GameObject.Services.SpecialistGaugeService.ISpecialistGaugeService>(), new Mock<NosCore.GameObject.Services.ExtraVitalsService.IExtraVitalsService>().Object, Effects.Terms(Buffs, Gear.Object)),
                World.DistanceCalculator,
                World.Create<WalkService>(),
                World.Create<NosCore.GameObject.Services.RainbowBattleService.RainbowBattleFieldService>(),
                World.Create<NosCore.GameObject.Services.FishingService.IFishingService>(),
                Effects.Terms(Buffs, Gear.Object));
        }

        private readonly Mock<IEquipmentStatsService> Gear = new();

        [TestMethod]
        public async Task UsingSkillOnUnknownVisualTypeShouldBeCancelled()
        {
            await new Spec("Using skill on unknown visual type should be cancelled")
                .Given(CharacterIsOnMap)
                .WhenAsync(UsingSkillOnUnknownVisualType)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillUsedOnTheSheepFarmIsRefused()
        {
            await new Spec("On the Sheep Farm a skill is refused with a line saying it cannot be used here")
                .Given(CharacterIsOnMap)
                .And(TheMapIsASheepFarm)
                .WhenAsync(UsingSkillOnATargetThatIsGone, VisualType.Player)
                .Then(TheSkillShouldBeRefusedHere)
                .ExecuteAsync();
        }

        private void TheMapIsASheepFarm() =>
            Session.Character.MapInstance.MapInstanceType = NosCore.Data.Enumerations.Map.MapInstanceType.SheepFarmInstance;

        private void TheSkillShouldBeRefusedHere()
        {
            Assert.IsTrue(Session.LastPackets.OfType<NosCore.Packets.ServerPackets.UI.MsgiPacket>()
                .Any(p => p.Message == Game18NConstString.CanNotBeUsedHere));
            Assert.AreEqual(CancelPacketType.CancelCast, Session.LastPackets.OfType<CancelPacket>().Single().Type);
        }

        [TestMethod]
        [DataRow(VisualType.Player)]
        [DataRow(VisualType.Npc)]
        [DataRow(VisualType.Monster)]
        public async Task UsingSkillOnATargetThatIsGoneShouldBeCancelled(VisualType target)
        {
            await new Spec("Using a skill on a target that is no longer on the map should be cancelled")
                .Given(CharacterIsOnMap)
                .WhenAsync(UsingSkillOnATargetThatIsGone, target)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingSkillOnExistingPlayerShouldCallBattleService()
        {
            await new Spec("Using skill on existing player should call battle service")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ASkillReachesANosMateOnTheSameMap(bool own)
        {
            var owner = (own ? Session : TargetSession).Character;
            var pet = TestMates.Pet(owner.CharacterId);
            owner.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(owner, owner.MapInstance, owner.PositionX, owner.PositionY, World.Create<PartnerSkillCatalog>());

            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = 1,
                TargetVisualType = VisualType.Npc,
                TargetId = pet.MateTransportId,
            });

            BattleService.Verify(x => x.Hit(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(),
                It.Is<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(e => e.VisualId == pet.MateTransportId),
                It.IsAny<HitArguments>()), Times.Once);
        }

        [TestMethod]
        public async Task UsingSkillWhileSittingStandsTheCharacterUpFirst()
        {
            await new Spec("A skill cast while sitting triggers RestAsync (IsSitting flips to false) before the Hit call")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterIsSitting)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(CharacterShouldNoLongerBeSitting)
                .And(BattleServiceShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingKnownSkillConsumesMpAndStampsLastUse()
        {
            await new Spec("A learned skill with MpCost>0 debits Mp and updates LastUse only after a successful Hit")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)1)
                .And(CharacterHasMp_, 50)
                .And(HitTakes_Seconds, 2)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .And(CharacterMpShouldBe_, 35)
                .And(LastUseShouldBeWhenHitFinished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWornMpConsumptionDecreaseLowersTheCost()
        {
            await new Spec("A 20% MP consumption decrease on the gear makes a 15 MP skill cost 12")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)1)
                .And(CharacterHasMp_, 50)
                .And(GearDecreasesMpConsumptionBy_, 20)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .And(CharacterMpShouldBe_, 38)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(60, 16, 51)]
        [DataRow(150, 16, 126)]
        [DataRow(100, 1, 99)]
        [DataRow(150, 1, 149)]
        public async Task AReducedMpCostIsRoundedUp(int cost, int percent, int spent)
        {
            await new Spec("What is left of a skill's MP cost after a decrease is rounded up")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)cost, (short)1)
                .And(CharacterHasMp_, 200)
                .And(GearDecreasesMpConsumptionBy_, percent)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(CharacterMpShouldBe_, 200 - spent)
                .ExecuteAsync();
        }

        private void GearDecreasesMpConsumptionBy_(int percent) =>
            Gear.Setup(g => g.Resolve(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>()))
                .Returns(EquipmentStats.None with { MpConsumptionDecrease = percent });

        [TestMethod]
        public async Task ARefusedCastSpendsNeitherMpNorCooldown()
        {
            await new Spec("A cast that BattleService refuses leaves Mp and LastUse untouched so the player can retry")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)1)
                .And(CharacterHasMp_, 50)
                .And(BattleServiceRefusesTheCast)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .And(CharacterMpShouldBe_, 50)
                .And(LastUseShouldNotHaveBeenStamped)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingKnownSkillOnCooldownSendsCancelAndSkipsBattleService()
        {
            await new Spec("A skill whose cooldown has not elapsed since LastUse only cancels the cast and does not call Hit")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)300)
                .And(CharacterHasMp_, 50)
                .And(SkillWasUsedJustNow)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheCastShouldBeCancelled)
                .And(NoLineShouldBeSent)
                .And(BattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HolyTotemWithoutHolyEnergyCancelsTheCastWithoutSpendingMp()
        {
            CharacterIsOnMap();
            CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_(6, 10, 700);
            Assert.IsNotNull(_learnedSkill.Skill);
            _learnedSkill.Skill.SkillVNum = 872;
            CharacterHasMp_(50);

            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = 6, TargetVisualType = VisualType.Player, TargetId = Session.Character.VisualId,
            });

            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = 6 },
                Session.LastPackets.OfType<CancelPacket>().Single());
            BattleServiceShouldNotBeCalled();
            Assert.AreEqual(50, Session.Character.Mp);
            Assert.IsNull(_learnedSkill.LastUse);
        }

        [TestMethod]
        public async Task UsingKnownSkillWithInsufficientMpSendsCancelAndSkipsBattleService()
        {
            await new Spec("A skill whose MpCost exceeds the character's Mp sends a cancel, the not-enough-MP line and its sound, and does not call Hit")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)100, (short)1)
                .And(CharacterHasMp_, 20)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheCancelTheNotEnoughMpLineAndItsSoundShouldBeSent)
                .And(BattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastOnCooldownSendsNoNotEnoughMpLine()
        {
            await new Spec("A skill still on cooldown is cancelled without the not-enough-MP line")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)300)
                .And(CharacterHasMp_, 50)
                .And(SkillWasUsedJustNow)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheCastShouldBeCancelled)
                .And(NoSayiShouldBeSent)
                .ExecuteAsync();
        }

        private void TheCancelTheNotEnoughMpLineAndItsSoundShouldBeSent()
        {
            var sent = Session.LastPackets.Where(p => p is CancelPacket or SayiPacket or GuriPacket).ToList();
            Assert.AreEqual(3, sent.Count);
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = Session.Character.Skills.Values.Single().Skill.SkillVNum },
                sent[0] as CancelPacket);
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = Session.Character.VisualId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.NotEnoughMpForSpell,
            }, sent[1] as SayiPacket);
            PacketAssert.AreEqual(Session.Character.GenerateSound(1323), sent[2] as GuriPacket);
        }

        private void NoLineShouldBeSent() =>
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());

        private void NoSayiShouldBeSent() => Assert.IsFalse(Session.LastPackets.OfType<SayiPacket>().Any());

        [TestMethod]
        public async Task ALearnedSkillOutOfReachSendsCancelAndSpendsNothing()
        {
            await new Spec("A target beyond the skill's range plus one cell gets a cancel, no Hit, and no mana spent")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterHasMp_, 50)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)5)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .And(CharacterMpShouldBe_, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(3, 0, true)]
        [DataRow(4, 0, false)]
        [DataRow(5, 2, true)]
        [DataRow(6, 2, false)]
        public async Task ALargeMonsterIsStruckFromFurtherAway(int x, int size, bool struck)
        {
            await new Spec("A monster is struck from as many cells further away as its size, however slow its own blow")
                .Given(CharacterIsOnMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .WhenAsync(UsingSkillOnAMonsterOfSize_WithASlowBlowAt_, size, (short)x)
                .Then(TheMonsterShouldBeStruck_, struck)
                .ExecuteAsync();
        }

        private async Task UsingSkillOnAMonsterOfSize_WithASlowBlowAt_(int size, short x)
        {
            var monster = World.GetBaseMap(1).SpawnMonster(
                new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, CellSize = (byte)size, BasicArea = 90 }, x, 0, false);
            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = 1,
                TargetVisualType = VisualType.Monster,
                TargetId = monster.VisualId
            });
        }

        private void TheMonsterShouldBeStruck_(bool struck) =>
            BattleService.Verify(s => s.Hit(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), It.IsAny<HitArguments>()), struck ? Times.Once : Times.Never);

        [TestMethod]
        public async Task ACellThatBlocksSightBetweenTheCasterAndItsTargetCancelsTheCast()
        {
            await new Spec("A sight-blocking cell on the line to a target in range gets a cancel, no Hit, and no mana spent")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)1)
                .And(SkillHasRange_, (byte)5)
                .And(CharacterHasMp_, 50)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)4)
                .And(TheCellAt_BlocksSight, (short)2)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .And(CharacterMpShouldBe_, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASightBlockingCellOffTheLineLeavesTheCastAlone()
        {
            await new Spec("A sight-blocking cell beside the line to the target does not stop the cast")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)5)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)4)
                .And(TheCellAt_OnTheNextRowBlocksSight, (short)2)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .ExecuteAsync();
        }

        private void TheCellAt_BlocksSight(short x) => BlockSight(x, 0);

        private void TheCellAt_OnTheNextRowBlocksSight(short x) => BlockSight(x, 1);

        private void BlockSight(short x, short y)
        {
            var map = Session.Character.MapInstance.Map;
            map.Data[4 + y * map.Width + x] = 2;
        }

        [TestMethod]
        public async Task ALearnedUpgradeThatLengthensTheSkillBringsAFurtherTargetIntoReach()
        {
            await new Spec("A learned upgrade of a skill adds its range to the skill's")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)6)
                .And(CharacterHasAnUpgradeLengtheningTheSkillBy_, (byte)4)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatLengthensTheAttackRangeBringsAFurtherTargetIntoReach()
        {
            await new Spec("A card adding 4 cells to the attack range lets a range 1 skill hit a target 6 cells away")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)6)
                .AndAsync(CharacterBearsACardChangingTheAttackRangeBy_, 4)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatShortensTheAttackRangePutsATargetOutOfReach()
        {
            await new Spec("A card taking 2 cells from the attack range stops a range 3 skill reaching a target 4 cells away")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)3)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)4)
                .AndAsync(CharacterBearsACardChangingTheAttackRangeBy_, -2)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShortenedRangeStillReachesTheNextCell()
        {
            await new Spec("A card taking 2 cells from a melee skill's range still lets it hit the cell next to the caster")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)0)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)1)
                .AndAsync(CharacterBearsACardChangingTheAttackRangeBy_, -2)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .ExecuteAsync();
        }

        private Task CharacterBearsACardChangingTheAttackRangeBy_(int cells)
        {
            var effect = cells < 0 ? BCardEffect.FearSkillAttackRangedDecreased : BCardEffect.FearSkillAttackRangedIncreased;
            return Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 74, BuffType = BuffType.Good, Duration = 3000 },
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = Math.Abs(cells) }], null);
        }

        [TestMethod]
        public async Task AReportedCellOneStepAwayIsWhereTheCastIsMeasuredFrom()
        {
            await new Spec("A reported cell within one walk step is taken, which brings the target into reach")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)6)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .Then(BattleServiceShouldBeCalled)
                .And(CharacterShouldBeAt_, (short)5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADashLandsOnTheReportedCellWithinItsRange()
        {
            await new Spec("A dash takes its caster to a cell further than a walk step but within the skill's range")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillIsADashWithRange_, (byte)7)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)2)
                .And(TargetIsAt_, (short)6)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .Then(TheCastShouldLandAt_, (short?)5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADashOutOfItsRangeLeavesItsCasterInPlace()
        {
            await new Spec("A dash reporting a cell out of the skill's range does not move its caster")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillIsADashWithRange_, (byte)4)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)20)
                .And(TargetIsAt_, (short)4)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)6)
                .Then(TheCastShouldLandAt_, (short?)null)
                .And(CharacterShouldBeAt_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADashIsMeasuredFromWhereItStarts()
        {
            await new Spec("A dash can't bring its target into reach by reporting a cell next to it")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillIsADashWithRange_, (byte)4)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)20)
                .And(TargetIsAt_, (short)8)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .And(CharacterShouldBeAt_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReportedCellBeyondOneStepIsIgnored()
        {
            await new Spec("A reported cell further than one walk step is ignored, so the cast stays out of reach")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)2)
                .And(TargetIsAt_, (short)5)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)4)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .And(CharacterShouldBeAt_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedCastDoesNotKeepTheReportedCell()
        {
            await new Spec("A reported cell is dropped again when the cast is refused, so refused casts can't move the character")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)20)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .Then(TheAutoAttackShouldBeStopped)
                .And(CharacterShouldBeAt_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastBattleServiceRefusesDoesNotKeepTheReportedCell()
        {
            await new Spec("A reported cell is dropped again when BattleService refuses the cast")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)6)
                .And(BattleServiceRefusesTheCast)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .Then(BattleServiceShouldBeCalled)
                .And(CharacterShouldBeAt_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACastRefusedAfterATeleportKeepsTheTeleportsCell()
        {
            await new Spec("A character teleported during the wind-up stays there when the cast is then refused")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)1)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)6)
                .And(BattleServiceRefusesTheCastAfterATeleportTo_, (short)9)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .Then(CharacterShouldBeAt_, (short)9)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReportedCellsAreNotTakenFasterThanTheCharacterCanWalk()
        {
            await new Spec("A second cast reporting a cell the character could not have walked to yet keeps the earlier cell")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(PlayersFightOnTheMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)10)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)6)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .AndAsync(UsingSkillOnExistingPlayerReportingCell_After_Milliseconds, (short)0, 200)
                .Then(CharacterShouldBeAt_, (short)5)
                .ExecuteAsync();
        }

        private void PlayersFightOnTheMap() => Session.Character.MapInstance.IsPvp = true;

        [TestMethod]
        public async Task ReportedCellsAtWalkingPaceAreTaken()
        {
            await new Spec("Casts while walking at the character's pace each take the reported cell")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)10)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)6)
                .WhenAsync(UsingSkillOnExistingPlayerReportingCell_, (short)5)
                .AndAsync(UsingSkillOnExistingPlayerReportingCell_After_Milliseconds, (short)0, 1250)
                .Then(CharacterShouldBeAt_, (short)0)
                .ExecuteAsync();
        }

        private Task UsingSkillOnExistingPlayerReportingCell_After_Milliseconds(short x, int milliseconds)
        {
            World.Clock.AdvanceMilliseconds(milliseconds);
            return UsingSkillOnExistingPlayerReportingCell_(x);
        }

        [TestMethod]
        public async Task CastingInterruptsABarInProgress()
        {
            await new Spec("A skill cast during a delay bar cancels it")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .AndAsync(ADelayBarIsRunning)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheBarShouldNotCompleteAfterFiveSeconds)
                .ExecuteAsync();
        }

        private static readonly System.Guid BarTarget = System.Guid.NewGuid();

        private Task ADelayBarIsRunning()
        {
            return Session.Character.StartDelayAsync(new NosCore.Packets.ServerPackets.UI.DelayPacket
            {
                Delay = 5000,
                Type = NosCore.Packets.Enumerations.DelayPacketType.Locomotion,
            }, BarTarget, World.Clock.GetCurrentInstant());
        }

        private void TheBarShouldNotCompleteAfterFiveSeconds()
        {
            World.Clock.AdvanceSeconds(5);
            Assert.IsFalse(Session.Character.TryCompleteDelay(NosCore.Packets.Enumerations.DelayPacketType.Locomotion,
                BarTarget, World.Clock.GetCurrentInstant()));
        }

        [TestMethod]
        public async Task ASkillCarryingAnUpgradeLinkWithoutBeingAnUpgradeSpendsMpAndCooldown()
        {
            await new Spec("A learned skill with a non-zero UpgradeSkill that is not an upgrade, such as Capture, spends its mana and cooldown")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)50)
                .And(SkillCarriesAnUpgradeLinkWithoutBeingAnUpgrade)
                .And(CharacterHasMp_, 50)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .And(CharacterMpShouldBe_, 35)
                .And(LastUseShouldBeWhenHitFinished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillCarryingAnUpgradeLinkWithoutBeingAnUpgradeHonoursItsCooldown()
        {
            await new Spec("A learned skill with a non-zero UpgradeSkill that is not an upgrade is refused while on cooldown")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)300)
                .And(SkillCarriesAnUpgradeLinkWithoutBeingAnUpgrade)
                .And(SkillWasUsedJustNow)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheCastShouldBeCancelled)
                .And(BattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACasterCentredSkillNamingATargetOutsideItsAreaIsStillCast()
        {
            await new Spec("A skill cast around the caster goes off whatever far target the client has selected")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)1)
                .And(SkillIsCentredOnTheCasterWithArea_, (byte)2)
                .And(CharacterHasMp_, 50)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)10)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACasterCentredSkillNamingATargetInsideItsAreaGoesThrough()
        {
            await new Spec("A skill centred on the caster goes through when the target it names stands inside its area")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)15, (short)1)
                .And(SkillIsCentredOnTheCasterWithArea_, (byte)2)
                .And(CharacterHasMp_, 50)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)2)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(BattleServiceShouldBeCalled)
                .And(CharacterMpShouldBe_, 35)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATargetedSkillWithoutARangeOnlyReachesMeleeDistance()
        {
            await new Spec("A targeted skill whose data has no range is refused on a target beyond melee reach")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)0, (short)1)
                .And(SkillHasRange_, (byte)0)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)20)
                .WhenAsync(UsingSkillOnExistingPlayer)
                .Then(TheAutoAttackShouldBeStopped)
                .And(BattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANormalRotationOfSkillsGoesThrough()
        {
            await new Spec("Two skills cast back to back both go through, and the first is usable again once its cooldown is over")
                .Given(CharacterIsOnMap)
                .And(TargetIsOnSameMap)
                .And(CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_, (short)1, (short)10, (short)10)
                .And(CharacterAlsoKnowsSkillWithCastId_, (short)2)
                .And(CharacterHasMp_, 100)
                .And(CharacterIsAt_WithSpeed_, (short)0, (byte)10)
                .And(TargetIsAt_, (short)1)
                .WhenAsync(UsingSkill_OnExistingPlayer, (short)1)
                .AndAsync(UsingSkill_OnExistingPlayer, (short)2)
                .And(TimePasses_Seconds, 2)
                .AndAsync(UsingSkill_OnExistingPlayer, (short)1)
                .Then(BattleServiceShouldBeCalled_Times, 3)
                .And(CharacterMpShouldBe_, 70)
                .ExecuteAsync();
        }

        private void SkillCarriesAnUpgradeLinkWithoutBeingAnUpgrade()
        {
            _learnedSkill.Skill.UpgradeSkill = 200;
            _learnedSkill.Skill.SkillType = 1;
        }

        private void SkillIsCentredOnTheCasterWithArea_(byte area)
        {
            _learnedSkill.Skill.TargetType = 1;
            _learnedSkill.Skill.Range = 0;
            _learnedSkill.Skill.TargetRange = area;
        }

        private void CharacterAlsoKnowsSkillWithCastId_(short castId)
        {
            Session.Character.Skills[2] = new CharacterSkill
            {
                Skill = new SkillDto { SkillVNum = 2, CastId = castId, MpCost = 10, Cooldown = 10, Range = 2, SkillType = 1 },
            };
        }

        private void TimePasses_Seconds(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private async Task UsingSkill_OnExistingPlayer(short castId)
        {
            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = castId,
                TargetVisualType = VisualType.Player,
                TargetId = TargetSession.Character.VisualId
            });
        }

        private void BattleServiceShouldBeCalled_Times(int times)
        {
            BattleService.Verify(x => x.Hit(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<HitArguments>()), Times.Exactly(times));
        }

        private void CharacterHasAnUpgradeLengtheningTheSkillBy_(byte cells)
        {
            Session.Character.Skills[3] = new CharacterSkill
            {
                Skill = new SkillDto { SkillVNum = 3, CastId = 1, UpgradeSkill = 1, SkillType = 2, Range = cells },
            };
        }

        private void SkillHasRange_(byte range)
        {
            _learnedSkill.Skill.Range = range;
            _learnedSkill.Skill.TargetType = 0;
        }

        private void CharacterIsAt_WithSpeed_(short x, byte speed)
        {
            Session.Character.PositionX = x;
            Session.Character.PositionY = 0;
            Session.Character.Speed = speed;
        }

        private void TargetIsAt_(short x)
        {
            TargetSession.Character.PositionX = x;
            TargetSession.Character.PositionY = 0;
        }

        private void SkillIsADashWithRange_(byte range)
        {
            Assert.IsNotNull(_learnedSkill.Skill);
            _learnedSkill.Skill.Type = SkillInfo.DashType;
            _learnedSkill.Skill.Range = range;
        }

        private void TheCastShouldLandAt_(short? x)
        {
            (short X, short Y)? cell = x is { } column ? (column, (short)0) : null;
            BattleService.Verify(s => s.Hit(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), It.Is<HitArguments>(a => a.LandingCell.Equals(cell))), Times.Once);
        }

        private void CharacterShouldBeAt_(short x)
        {
            Assert.AreEqual(x, Session.Character.PositionX);
        }

        private async Task UsingSkillOnExistingPlayerReportingCell_(short x)
        {
            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = 1,
                TargetVisualType = VisualType.Player,
                TargetId = TargetSession.Character.VisualId,
                MapX = x,
                MapY = 0
            });
        }

        private void CharacterIsOnMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private void TargetIsOnSameMap()
        {
            TargetSession.Character.MapInstance = World.GetBaseMap(1);
        }

        private void CharacterIsSitting()
        {
            Session.Character.IsSitting = true;
        }

        private CharacterSkill _learnedSkill;

        private void CharacterHasLearnedSkillWithCastId_MpCost_Cooldown_(short castId, short mpCost, short cooldown)
        {
            _learnedSkill = new CharacterSkill
            {
                Skill = new SkillDto
                {
                    SkillVNum = 1,
                    CastId = castId,
                    UpgradeSkill = 0,
                    MpCost = mpCost,
                    Cooldown = cooldown,
                    SkillType = 1,
                },
            };
            Session.Character.Skills = new ConcurrentDictionary<short, CharacterSkill>();
            Session.Character.Skills[1] = _learnedSkill;
        }

        private void CharacterHasMp_(int mp)
        {
            Session.Character.Mp = mp;
        }

        private void HitTakes_Seconds(int seconds)
        {
            BattleService.Setup(s => s.Hit(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), It.IsAny<HitArguments>()))
                .Callback(() => World.Clock.AdvanceSeconds(seconds))
                .ReturnsAsync(true);
        }

        private void SkillWasUsedJustNow()
        {
            _learnedSkill.LastUse = World.Clock.GetCurrentInstant();
        }

        private async Task UsingSkillOnUnknownVisualType()
        {
            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = 1,
                TargetVisualType = (VisualType)99,
                TargetId = 1
            });
        }

        private async Task UsingSkillOnATargetThatIsGone(VisualType target)
        {
            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = 1,
                TargetVisualType = target,
                TargetId = 99999
            });
        }

        private async Task UsingSkillOnExistingPlayer()
        {
            await Skills.UseAsync(Session, new UseSkillPacket
            {
                CastId = 1,
                TargetVisualType = VisualType.Player,
                TargetId = TargetSession.Character.VisualId
            });
        }

        private void TheCastShouldBeCancelled() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = 1 },
                Session.LastPackets.OfType<CancelPacket>().Single());

        private void TheAutoAttackShouldBeStopped() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = 1 },
                Session.LastPackets.OfType<CancelPacket>().Single());

        private void BattleServiceShouldBeCalled()
        {
            BattleService.Verify(x => x.Hit(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<HitArguments>()), Times.Once);
        }

        private void BattleServiceShouldNotBeCalled()
        {
            BattleService.Verify(x => x.Hit(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<HitArguments>()), Times.Never);
        }

        private void BattleServiceRefusesTheCastAfterATeleportTo_(short x)
        {
            BattleService.Setup(s => s.Hit(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), It.IsAny<HitArguments>())).Returns(async () =>
            {
                await Session.Character.TeleportAsync(x, 0);
                return false;
            });
        }

        private void BattleServiceRefusesTheCast()
        {
            BattleService.Setup(x => x.Hit(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(),
                It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>(), It.IsAny<HitArguments>())).ReturnsAsync(false);
        }

        private void CharacterShouldNoLongerBeSitting()
        {
            Assert.IsFalse(Session.Character.IsSitting);
        }

        private void CharacterMpShouldBe_(int expected)
        {
            Assert.AreEqual(expected, Session.Character.Mp);
        }

        private void LastUseShouldBeWhenHitFinished()
        {
            Assert.AreEqual(World.Clock.GetCurrentInstant(), _learnedSkill.LastUse);
        }

        private void LastUseShouldNotHaveBeenStamped()
        {
            Assert.IsNull(_learnedSkill.LastUse);
        }
    }
}
