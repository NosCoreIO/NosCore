//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.GameObject.Services.PlayerRefreshService;
using SpecLight;

namespace NosCore.GameObject.Tests.Ecs
{
    // A bystander starts from the `in` they met the player with and follows every packet the map is sent; a newcomer
    // only gets the current one. Both must end up seeing the same person.
    [TestClass]
    public class PlayerLookTests
    {
        private const short BoostCardId = 131;
        private const short SpecialistMorph = 3;
        private const short MountMorph = 2369;
        private const int MonsterMorph = 1000446;

        private TestWorld World;
        private ClientSession _session;
        private Mock<ISessionGroup> _onlookers;
        private BuffService _buffs;
        private ITransformationService _transformation;
        private Seen _met;

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _onlookers = new Mock<ISessionGroup>();
            Player.MapInstance.Sessions = _onlookers.Object;
            World.Freeze<Mock<ICardCatalog>>();
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _transformation = World.Create<TransformationService>();
        }

        [TestMethod]
        public Task ATransformation() => BothSeeTheSameAfter("transforming", WearingACard, Transforming);

        [TestMethod]
        public Task TurningBack() => BothSeeTheSameAfter("turning back", Transformed, () => _transformation.RemoveSpAsync(_session));

        [TestMethod]
        public Task AMount() => BothSeeTheSameAfter("mounting", Nothing, Mounting);

        [TestMethod]
        public Task AMountOverASpecialist() => BothSeeTheSameAfter("mounting as a specialist", Transformed, Mounting);

        [TestMethod]
        public Task GettingOffAsASpecialist() => BothSeeTheSameAfter("getting off as a specialist",
            async () =>
            {
                await Transformed();
                await Mounting();
            },
            () => _transformation.RemoveVehicleAsync(_session));

        [TestMethod]
        public Task AMonsterForm() => BothSeeTheSameAfter("taking a monster's form", Nothing, TakingAMonsterForm);

        [TestMethod]
        public Task LeavingAMonsterForm() => BothSeeTheSameAfter("leaving a monster's form", TakingAMonsterForm,
            () => _transformation.RemoveMonsterFormAsync(_session));

        [TestMethod]
        public Task AnotherGender() => BothSeeTheSameAfter("changing gender", Nothing,
            () => Player.ChangeGenderAsync(World.Create<PlayerRefreshService>()));

        [TestMethod]
        public Task AHairDye() => BothSeeTheSameAfter("dyeing their hair", Nothing, () =>
        {
            var dye = Player.Hold(new ItemInstance(new Item
            {
                VNum = 2, Type = NoscorePocketType.Main, Effect = ItemEffectType.ApplyHairDie, EffectValue = 9
            }) { Amount = 1 }, NoscorePocketType.Main, 0);
            return World.Create<HairDieHandler>().HandleRoutedAsync(ItemUse.By(_session, dye));
        });

        [TestMethod]
        public async Task HidingAWigOnlyChangesTheWearersLook()
        {
            var wig = new Item { VNum = 428, EquipmentSlot = EquipmentType.Hat, IsColored = true };
            Player.Hold(new ItemInstance(wig) { Design = (short)HairColorType.Blue }, NoscorePocketType.Wear, (short)EquipmentType.Hat);
            var options = World.Create<CharacterOptionService>();

            await options.SetAsync(_session, GopPacketType.HatInVisible, false);

            var hidden = _session.LastPackets.OfType<EqPacket>().Single();
            Assert.AreEqual((short)0, hidden.EqSubPacket?.Hat);
            Assert.AreEqual((short)0, hidden.EqSubPacket?.CostumeHat);
            Assert.AreEqual(Player.HairColor, hidden.Haircolor);
            Assert.AreEqual(Player.HairColor, Player.GenerateCInfo().HairColor);
            Assert.IsEmpty(Broadcast().ToList());

            _session.LastPackets.Clear();
            await Wearing(new Item { VNum = 4259, EquipmentSlot = EquipmentType.CostumeHat });
            await World.Create<PlayerRefreshService>().ShowAsync(Player, PlayerChange.WornGear);

            var refreshed = _session.LastPackets.Where(p => p is EquipPacket or EqPacket).ToList();
            Assert.IsTrue(refreshed is [EquipPacket, EqPacket]);
            PacketAssert.AreEqual(hidden, refreshed.OfType<EqPacket>().Single());
            var worn = refreshed.OfType<EquipPacket>().Single();
            Assert.AreEqual(wig.VNum, worn.Hat?.VNum);
            Assert.AreEqual((short)4259, worn.CostumeHat?.VNum);
            var seen = Broadcast().OfType<EqPacket>().Single();
            Assert.AreEqual(wig.VNum, seen.EqSubPacket?.Hat);
            Assert.AreEqual((short)4259, seen.EqSubPacket?.CostumeHat);
            Assert.AreEqual(HairColorType.Blue, seen.Haircolor);
            var newcomer = Player.Drawn().InCharacterSubPacket.NotNull();
            PacketAssert.AreEqual(seen.EqSubPacket.NotNull(), newcomer.Equipment.NotNull());
            Assert.AreEqual(seen.Haircolor, newcomer.HairColor);

            await options.SetAsync(_session, GopPacketType.HatInVisible, true);

            PacketAssert.AreEqual(seen, _session.LastPackets.OfType<EqPacket>().Last());
        }

        [TestMethod]
        public Task AHatTakenOff() => BothSeeTheSameAfter("taking off a hat",
            () => Wearing(new Item { VNum = 5, EquipmentSlot = EquipmentType.Hat, IsColored = true }),
            () => World.Create<UnequipService>().TakeOffAsync(_session, EquipmentType.Hat));

        [TestMethod]
        public Task AFairyTakenOff() => BothSeeTheSameAfter("taking off a fairy", WearingAFairy,
            () => World.Create<UnequipService>().TakeOffAsync(_session, EquipmentType.Fairy));

        [TestMethod]
        public Task ABoostedFairy() => BothSeeTheSameAfter("boosting their fairy", WearingAFairy, async () =>
        {
            await _buffs.ApplyStaticAsync(Player, new CardDto { CardId = BoostCardId },
                [new BCardDto { Type = BCardEffect.IncreaseFairyElement.Type(), SubType = BCardEffect.IncreaseFairyElement.SubType(), FirstData = 30 }],
                Duration.FromHours(1));
            await World.Create<FairyLookHandler>().Handle(new FairyLookChangedEvent(Player));
        });

        [TestMethod]
        public Task AnotherReputationIcon() => BothSeeTheSameAfter("climbing the reputation ladder", Nothing,
            () => Player.SetReputationAsync(5_000_000));

        [TestMethod]
        public async Task ANewIconIsShownWithoutTheSummonCircleAndLeavesAHiddenPlayerHidden()
        {
            await World.Create<TeamPresenceService>().SetHidingAsync(Player, CamouflageType.Attacking);
            _onlookers.Invocations.Clear();

            await Player.SetReputationAsync(5_000_000);

            Assert.IsTrue(Broadcast().OfType<InPacket>().Single().InCharacterSubPacket.NotNull().HideSummonCircle);
            Assert.AreEqual(CamouflageType.Attacking, Broadcast().OfType<ClPacket>().Single().Camouflage);
        }

        [TestMethod]
        public async Task ReputationWithinTheSameIconIsNotShownToOthers()
        {
            await Player.SetReputationAsync(210);
            _onlookers.Invocations.Clear();

            await Player.SetReputationAsync(200);

            Assert.IsEmpty(Broadcast().ToList());
        }

        [TestMethod]
        public async Task ANewcomerSeesAPetSittingWithTheEffectsItBears()
        {
            await APet();
            var pet = Player.Mates.Values.Single().Entity ?? throw new AssertFailedException("the pet is not out");
            await _buffs.ApplyAsync(pet, new CardDto { CardId = BoostCardId, Duration = 600, HasLastingEffect = true }, [], Player);
            await pet.RestAsync();

            var introduced = pet.Introduce([]).ToList();

            Assert.IsTrue(introduced.OfType<InPacket>().Single().InNonPlayerSubPacket.NotNull().IsSitting);
            Assert.AreEqual(BoostCardId, introduced.OfType<BfePacket>().Single().CardId);
        }

        [TestMethod]
        public async Task ARaidTeamShowsNoPartyNumber()
        {
            var team = new Group(GroupType.Team, World.SessionGroupFactory) { GroupId = 7 };
            Player.JoinGroup(team);
            (await World.CreateSessionAsync()).Character.JoinGroup(team);

            Assert.IsNull(Player.Drawn().InCharacterSubPacket.NotNull().GroupId);
        }

        [TestMethod]
        public Task Hiding() => BothSeeTheSameAfter("hiding", Nothing, () => World.Create<TeamPresenceService>().SetHidingAsync(Player, CamouflageType.Hidden));

        [TestMethod]
        public Task Reappearing() => BothSeeTheSameAfter("reappearing", () => World.Create<TeamPresenceService>().SetHidingAsync(Player, CamouflageType.Hidden),
            () => World.Create<TeamPresenceService>().SetHidingAsync(Player, CamouflageType.Shown));

        [TestMethod]
        [DataRow(AuthorityType.User, AuthorityType.User)]
        [DataRow(AuthorityType.Moderator, AuthorityType.User)]
        [DataRow(AuthorityType.GameMaster, AuthorityType.GameMaster)]
        [DataRow(AuthorityType.Administrator, AuthorityType.GameMaster)]
        [DataRow(AuthorityType.Root, AuthorityType.GameMaster)]
        public void StaffIsMarkedTheSameWayInEveryPacket(AuthorityType authority, AuthorityType shown)
        {
            _session.Character.Authority = authority;

            Assert.AreEqual(shown, Player.Drawn().InCharacterSubPacket.NotNull().Authority);
            Assert.AreEqual(shown, Player.GenerateCInfo().Authority);
            Assert.AreEqual((byte)shown, Player.GenerateEq().Visibility);
            Assert.AreEqual(Player.Drawn().InCharacterSubPacket.NotNull().Compliment, Player.GenerateCInfo().Compliment);
        }

        [TestMethod]
        public async Task WhatANewcomerMissedIsSentWhenAHiddenPlayerIsRevealed()
        {
            await new Spec("A newcomer gets a hidden player's family badge, effects and pet only once that player is revealed")
                .GivenAsync(ALastingEffect)
                .AndAsync(APet)
                .WhenAsync(HidingAndIntroducing)
                .Then(OnlyTheFlaggedPlayerIsShown)
                .WhenAsync(Revealing)
                .Then(TheMapIsSentTheRest)
                .ExecuteAsync();
        }

        private Instant Now => World.Clock.GetCurrentInstant();

        private Task BothSeeTheSameAfter(string change, System.Func<Task> before, System.Func<Task> act) =>
            new Spec($"After {change}, a bystander and a newcomer see the same person")
                .GivenAsync(TheBystanderMeetsThePlayerAfter, before)
                .WhenAsync(ThePlayerChanges, act)
                .Then(TheBystanderSeesWhatANewcomerSees)
                .ExecuteAsync();

        private async Task TheBystanderMeetsThePlayerAfter(System.Func<Task> before)
        {
            await before();
            _met = Seen.From(Player.Drawn());
            _onlookers.Invocations.Clear();
        }

        private static Task ThePlayerChanges(System.Func<Task> act) => act();

        private void TheBystanderSeesWhatANewcomerSees() =>
            Assert.AreEqual(Seen.From(Player.Drawn()), Broadcast().Aggregate(_met, (seen, packet) => seen.After(packet)));

        private static Task Nothing() => Task.CompletedTask;

        private Task WearingACard()
        {
            _session.Character.Reputation = 5_000_000;
            Player.Hold(new SpecialistInstance(new Item
            {
                VNum = 901, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, Morph = SpecialistMorph
            }) { Upgrade = 7, Design = 2, SpLevel = 1 }, NoscorePocketType.Wear, (short)EquipmentType.Sp);
            return Task.CompletedTask;
        }

        private Task Transforming() => _transformation.ChangeSpAsync(_session);

        private async Task Transformed()
        {
            await WearingACard();
            await Transforming();
        }

        private Task Mounting()
        {
            var mount = new ItemDto { VNum = 1906, Morph = MountMorph, Speed = 20 };
            return _transformation.ChangeVehicleAsync(_session, mount, mount);
        }

        private Task TakingAMonsterForm() => _transformation.ChangeMonsterFormAsync(_session, MonsterMorph);

        private Task WearingAFairy() => Wearing(new Item
        {
            VNum = 274, EquipmentSlot = EquipmentType.Fairy, Element = ElementType.Fire, Morph = 12
        });

        private Task Wearing(Item item)
        {
            item.Type = NoscorePocketType.Equipment;
            Player.Hold(new WearableInstance(item, NullLogger<WearableInstance>.Instance, World.LogLanguageLocalizer),
                NoscorePocketType.Wear, (short)item.EquipmentSlot);
            return Task.CompletedTask;
        }

        private Task ALastingEffect() => _buffs.ApplyAsync(Player,
            new CardDto { CardId = BoostCardId, Duration = 600, HasLastingEffect = true }, [], Player);

        private List<IPacket> _introduced;

        private async Task HidingAndIntroducing()
        {
            await World.Create<TeamPresenceService>().SetHidingAsync(Player, CamouflageType.Hidden);
            _introduced = Player.Look.Introduce(Now).ToList();
            _onlookers.Invocations.Clear();
        }

        private void OnlyTheFlaggedPlayerIsShown()
        {
            Assert.IsTrue(_introduced.OfType<InPacket>().Single().InCharacterSubPacket.NotNull().Invisible);
            Assert.AreEqual(CamouflageType.Hidden, _introduced.OfType<ClPacket>().Single().Camouflage);
            Assert.HasCount(2, _introduced);
        }

        [TestMethod]
        public async Task ANewcomerIsToldThatAPlayerIsHalfHidden()
        {
            await World.Create<TeamPresenceService>().SetHidingAsync(Player, CamouflageType.Attacking);

            var introduced = Player.Look.Introduce(Now).ToList();

            Assert.IsFalse(introduced.OfType<InPacket>().Single().InCharacterSubPacket.NotNull().Invisible);
            Assert.AreEqual(CamouflageType.Attacking, introduced.OfType<ClPacket>().Single().Camouflage);
            Assert.HasCount(1, introduced.OfType<GidxPacket>().ToList());
        }

        [TestMethod]
        public void ANewcomerIsToldNothingAboutHidingOfAPlayerInTheOpen()
        {
            Assert.IsEmpty(Player.Look.Introduce(Now).OfType<ClPacket>().ToList());
        }

        private Task Revealing() => World.Create<TeamPresenceService>().SetHidingAsync(Player, CamouflageType.Shown);

        private void TheMapIsSentTheRest()
        {
            Assert.AreEqual(BoostCardId, Broadcast().OfType<BfePacket>().Single().CardId);
            Assert.AreEqual(Player.VisualId, Broadcast().OfType<GidxPacket>().Single().VisualId);
            Assert.AreEqual(VisualType.Npc, Broadcast().OfType<InPacket>().Single().VisualType);
        }

        private async Task APet()
        {
            var pet = TestMates.Pet(Player.CharacterId);
            Player.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(Player, Player.MapInstance, 1, 1, World.Create<PartnerSkillCatalog>());
        }

        private IEnumerable<IPacket> Broadcast() =>
            _onlookers.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        private sealed record Worn(short? Hat, short? Armor, short? MainWeapon, short? SecondaryWeapon, short? Mask,
            short? Fairy, short? CostumeSuit, short? CostumeHat, short? WeaponSkin, short? WingSkin, short? MiniPet)
        {
            public static Worn From(InEquipmentSubPacket gear) => new(gear.Hat, gear.Armor, gear.MainWeapon,
                gear.SecondaryWeapon, gear.Mask, gear.Fairy, gear.CostumeSuit, gear.CostumeHat, gear.WeaponSkin,
                gear.WingSkin, gear.MiniPet);
        }

        private sealed record Seen(GenderType Gender, HairStyleType HairStyle, HairColorType HairColor,
            CharacterClassType Class, AuthorityType Authority, Worn Worn, int Morph, int MorphUpgrade, int MorphDesign,
            byte Size, int FairyMoveType, int FairyElement, int FairyMorph, short Icon, bool Invisible)
        {
            public static Seen From(InPacket packet)
            {
                var sub = packet.InCharacterSubPacket.NotNull();
                return new Seen(sub.Gender, sub.HairStyle, sub.HairColor, sub.Class, sub.Authority,
                    Worn.From(sub.Equipment.NotNull()), sub.Morph, sub.MorphUpgrade, sub.MorphUpgrade2, sub.Size,
                    sub.Fairy, sub.FairyElement, sub.FairyMorph, sub.ReputIco, sub.Invisible);
            }

            public Seen After(IPacket packet) => packet switch
            {
                InPacket { VisualType: VisualType.Player } again => From(again),
                EqPacket eq => this with
                {
                    Gender = eq.Gender, HairStyle = eq.HairStyle, HairColor = eq.Haircolor, Class = eq.ClassType,
                    Authority = (AuthorityType)eq.Visibility, Worn = Worn.From(eq.EqSubPacket.NotNull()), Size = eq.Size
                },
                CModePacket { VisualType: VisualType.Player } mode => this with
                {
                    Morph = mode.Morph, MorphUpgrade = mode.MorphUpgrade, MorphDesign = mode.MorphDesign,
                    Size = mode.Size ?? Size
                },
                PairyPacket pairy => this with
                {
                    FairyMoveType = pairy.FairyMoveType, FairyElement = (int)pairy.Element, FairyMorph = pairy.Morph
                },
                ClPacket hidden => this with { Invisible = hidden.Invisible },
                _ => this
            };
        }
    }
}
