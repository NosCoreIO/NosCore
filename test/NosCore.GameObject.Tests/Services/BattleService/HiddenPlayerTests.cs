//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class HiddenPlayerTests
    {
        private const short HideCardId = 111;
        private const short OtherCardId = 112;
        private const short RaidCardId = 560;

        private TestWorld World;
        private ClientSession _session;
        private BuffService _buffs;
        private HiddenHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.Freeze<Mock<ICardCatalog>>();
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _handler = World.UseReal<IPetSkillBarService, PetSkillBarService>().UseReal<ITeamPresenceService, TeamPresenceService>()
                .Create<HiddenHandler>();
        }

        [TestMethod]
        public async Task AHideBuffHidesItsBearer()
        {
            await HideAsync();

            Assert.IsTrue(_session.Character.Invisible);
            Assert.AreEqual(CamouflageType.Hidden, _session.Character.Camouflage);
        }

        [TestMethod]
        public async Task TheTeamLeavesTheMapUntilTheHiddenPlayerIsRevealed()
        {
            var player = _session.Character;
            var pet = await PetBesideThePlayerAsync();

            await HideAsync();
            Assert.IsNull(pet.Entity);
            Assert.AreEqual(-3, _session.LastPackets.OfType<PetskiPacket>().Last().FirstSkillVNum);

            await _buffs.RemoveAsync(player, HideCardId);
            await _handler.Handle(new HiddenChangedEvent(player));

            Assert.IsNotNull(pet.Entity);
            Assert.AreEqual(-1, _session.LastPackets.OfType<PetskiPacket>().Last().FirstSkillVNum);
        }

        [TestMethod]
        public async Task TheTeamStaysOutWhileThePlayerIsHalfHidden()
        {
            var pet = await PetBesideThePlayerAsync();

            await HideAsync([BCardEffect.QuestInvisibleBeyondFiveSpaces]);

            Assert.IsNotNull(pet.Entity);
        }

        [TestMethod]
        public async Task HidingKeepsTheHealthAPetHasFromItsCards()
        {
            var pet = await PetBesideThePlayerAsync();
            var entity = pet.Entity.NotNull();
            entity.BuffState().NotNull()[OtherCardId] = new BuffInstance(OtherCardId, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                [new BCardDto { Type = BCardEffect.MaxHpmpMaximumHpIncreased.Type(), SubType = BCardEffect.MaxHpmpMaximumHpIncreased.SubType(), FirstData = 100 }]);
            entity.MaxHp = pet.LevelMaxHp + 100;
            entity.Hp = pet.LevelMaxHp + 60;

            await HideAsync();
            await RevealAsync();

            Assert.AreEqual(pet.LevelMaxHp + 60, pet.Entity.NotNull().Hp);
        }

        [TestMethod]
        public async Task ACompanionGainedWhileHiddenIsShownWithItsOwner()
        {
            await HideAsync();
            var pet = await PetBesideThePlayerAsync();
            var onlookers = new Mock<ISessionGroup>();
            _session.Character.MapInstance.Sessions = onlookers.Object;

            await RevealAsync();

            var shown = onlookers.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(argument => argument as IEnumerable<IPacket> ?? (argument is IPacket packet ? [packet] : []));
            Assert.HasCount(1, shown.OfType<InPacket>().Where(p => p.VisualId == pet.MateTransportId).ToList());
        }

        private async Task RevealAsync()
        {
            await _buffs.RemoveAsync(_session.Character, HideCardId);
            await _handler.Handle(new HiddenChangedEvent(_session.Character));
        }

        private async Task<Mate> PetBesideThePlayerAsync()
        {
            var player = _session.Character;
            var pet = TestMates.Pet(player.CharacterId);
            player.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(player, player.MapInstance, 1, 1, World.Create<PartnerSkillCatalog>());
            return pet;
        }

        [TestMethod]
        public async Task TheHideBuffEndingRevealsTheBearer()
        {
            await HideAsync();

            await _buffs.RemoveAsync(_session.Character, HideCardId);
            await _handler.Handle(new HiddenChangedEvent(_session.Character));

            Assert.IsFalse(_session.Character.Invisible);
            Assert.AreEqual(CamouflageType.Shown, _session.Character.Camouflage);
        }

        [TestMethod]
        public async Task EndingTheHideEffectLeavesTheOtherBuffs()
        {
            await HideAsync();
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = OtherCardId, Duration = 50 },
                new List<BCardDto>(), _session.Character);

            await _buffs.RemoveEffectAsync(_session.Character, BCardEffect.SpecialActionsHide);

            Assert.IsFalse(_buffs.HasBuff(_session.Character, HideCardId));
            Assert.IsTrue(_buffs.HasBuff(_session.Character, OtherCardId));
        }

        [TestMethod]
        [DataRow(BCardEffect.FalconSkillHide)]
        [DataRow(BCardEffect.FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked)]
        public async Task TheOtherHidingEffectsHideTheirBearerToo(BCardEffect effect)
        {
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = HideCardId, Duration = 50 },
                new List<BCardDto> { new() { Type = effect.Type(), SubType = effect.SubType() } },
                _session.Character);
            await _handler.Handle(new HiddenChangedEvent(_session.Character));

            Assert.IsTrue(_session.Character.Invisible);
        }

        [TestMethod]
        [DataRow(BCardEffect.SpecialActionsHide, false)]
        [DataRow(BCardEffect.FalconSkillHide, true)]
        [DataRow(BCardEffect.FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked, true)]
        public async Task BeingStruckOnlyEndsTheHideEffect(BCardEffect effect, bool staysHidden)
        {
            await HideAsync(effect);

            await _buffs.RevealStruckAsync(_session.Character);

            Assert.AreEqual(staysHidden, _buffs.IsHidden(_session.Character));
            Assert.AreEqual(staysHidden ? 0 : 1, LinesRead(Game18NConstString.HidingCancelAfterBeingAttacked));
        }

        [TestMethod]
        public async Task AttackingFromHidingTellsTheAttackerItEnded()
        {
            await HideAsync();

            await _buffs.RevealAttackerAsync(_session.Character);
            await _buffs.RevealAttackerAsync(_session.Character);

            Assert.IsFalse(_buffs.IsHidden(_session.Character));
            Assert.AreEqual(1, LinesRead(Game18NConstString.HidingCancelAfterAttacking));
        }

        [TestMethod]
        public async Task AHideCardWithNoDurationKeepsItsBearerHiddenUntilRemoved()
        {
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = HideCardId, Duration = 0 },
                new List<BCardDto> { new() { Type = BCardEffect.SpecialActionsHide.Type(), SubType = BCardEffect.SpecialActionsHide.SubType() } },
                _session.Character);

            World.Clock.Advance(Duration.FromMinutes(30));
            await _buffs.TickAsync(_session.Character);

            Assert.IsTrue(_buffs.HasEffect(_session.Character, BCardEffect.SpecialActionsHide));

            await _buffs.RemoveEffectAsync(_session.Character, BCardEffect.SpecialActionsHide);

            Assert.IsFalse(_buffs.HasBuff(_session.Character, HideCardId));
        }

        [TestMethod]
        public async Task AnExplicitDurationOfZeroStillEndsTheCardAtOnce()
        {
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = OtherCardId, Duration = 50 },
                new List<BCardDto>(), _session.Character, overrideDuration: 0);

            World.Clock.Advance(Duration.FromSeconds(1));
            await _buffs.TickAsync(_session.Character);

            Assert.IsFalse(_buffs.HasBuff(_session.Character, OtherCardId));
        }

        [TestMethod]
        [DataRow(new[] { BCardEffect.QuestInvisibleBeyondFiveSpaces }, DisplayName = "Ambush Raid")]
        [DataRow(new[] { BCardEffect.QuestInvisibleBeyondFiveSpaces, BCardEffect.SpecialActionsHide }, DisplayName = "Darkness")]
        public async Task ACardSeenOnlyFromCloseByLeavesItsBearerHalfHidden(BCardEffect[] effects)
        {
            await HideAsync(effects);

            Assert.AreEqual(CamouflageType.Attacking, _session.Character.Camouflage);
            Assert.IsFalse(_session.Character.Invisible);
        }

        [TestMethod]
        [DataRow(BCardEffect.FalconSkillHide, true)]
        [DataRow(BCardEffect.FalconSkillAmbush, true)]
        [DataRow(BCardEffect.SpecialActionsHide, false)]
        public async Task AnAttackOutOfAnAmbushBringsTheCardsThatFollowOne(BCardEffect effect, bool brings)
        {
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetCard(RaidCardId)).Returns(new CardDto { CardId = RaidCardId, Duration = 70 });
            await HideAsync(effect);
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = OtherCardId, Duration = 50 },
                [new() { Type = BCardEffect.SniperAttackProduceChance.Type(), SubType = BCardEffect.SniperAttackProduceChance.SubType(), FirstData = 100, SecondData = RaidCardId }],
                _session.Character);

            await _buffs.RevealAttackerAsync(_session.Character);

            Assert.AreEqual(brings, _buffs.HasBuff(_session.Character, RaidCardId));
        }

        private int LinesRead(Game18NConstString line) =>
            _session.LastPackets.OfType<SayiPacket>().Count(p => p.Type == SayColorType.Yellow && p.Message == line);

        private async Task HideAsync(params BCardEffect[] effects)
        {
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = HideCardId, Duration = 50 },
                (effects.Length == 0 ? [BCardEffect.SpecialActionsHide] : effects)
                    .Select(effect => new BCardDto { Type = effect.Type(), SubType = effect.SubType() }).ToList(),
                _session.Character);
            await _handler.Handle(new HiddenChangedEvent(_session.Character));
        }
    }
}
