//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Algorithm.LoyaltyService;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.GameObject.Mapping;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Core.Services.IdService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MateService.MateItems;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.GameObject.Ecs;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Mate = NosCore.GameObject.Services.MateService.Mate;
using MateStatsService = NosCore.GameObject.Services.MateService.MateStatsService;
using MateServiceImpl = NosCore.GameObject.Services.MateService.MateService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class MateItemHandlerTests
    {
        private TestWorld World;
        private const short ItemVNum = 2158;
        private const short PartnerVNum = 317;
        private const short BobSkin = 1100;

        private ClientSession _session;
        private MateItemHandler _handler;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _session.Character.Level = 30;
            var mateService = new MateServiceImpl(World.MateDao, new NpcMonsterCatalog(new List<NpcMonsterDto>()),
                new IdService<Mate>(1), World.Create<MateStatsService>(), NullLogger<MateServiceImpl>.Instance, TestLocalizers.Log,
                new NosCore.GameObject.Services.MateService.PartnerSkillCatalog(new()), new LoyaltyService(), World.Create<IGameEventDispatcher>(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>(), World.Create<ICardCatalog>());
            World.Inject<NosCore.GameObject.Services.MateService.IMateStatsService>(World.Create<MateStatsService>());
            World.Inject<NosCore.GameObject.Services.MateService.IMateService>(mateService);
            World.Inject<NosCore.GameObject.Services.MateService.IMateProgressionService>(World.Create<NosCore.GameObject.Services.MateService.MateProgressionService>());
            World.Inject<ILevelRequirementService>(new LevelRequirementService());
            World.Inject<ILoyaltyService>(new LoyaltyService());
            _handler = World.Create<MateItemHandler>();
        }

        [TestMethod]
        public void EveryMateItemIsOfExactlyOneKind()
        {
            var kinds = World.Create<IEnumerable<IMateItem>>().ToList();
            foreach (var effect in Enum.GetValues<TeacherItemEffectType>())
            {
                foreach (var value in new[] { 0, 1 })
                {
                    var item = new Item { ItemType = ItemType.Teacher, Effect = (ItemEffectType)effect, EffectValue = value };
                    Assert.AreEqual(1, kinds.Count(k => k.Is(item)), $"{effect} with the value {value}");
                }
            }
        }

        [TestMethod]
        public async Task FoodRaisesAPetThatIsFarEnoughBelowItsOwnerAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 24));
            pet.Experience = 500;
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(pet);

            Assert.AreEqual(25, pet.Level);
            Assert.AreEqual(1, pet.Experience);
            Assert.AreEqual(0, Remaining());
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YourPetLikeItALot),
                _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task AFedPetEatsThenLevelsUpAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 24));
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5,
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var effects = new List<int>();
            _session.Character.MapInstance.Sessions = BroadcastInto(effects);
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(pet);

            CollectionAssert.AreEqual(new[] { 5, 5002, 6, 198 }, effects);
        }

        [TestMethod]
        public async Task APartnerSaysTheMedicineBoostsItAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId, level: 10));
            await partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5,
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var said = new List<IPacket>();
            _session.Character.MapInstance.Sessions = BroadcastInto(new List<int>(), said);
            Holding(TeacherItemEffectType.PartnerLevelUp);

            await UseOnAsync(partner);

            var entity = partner.Entity ?? throw new AssertFailedException("the partner is out");
            PacketAssert.AreEqual(entity.GenerateSayi(SayColorType.Default, Game18NConstString.BoostPower), said.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task GourmetFoodAlsoRaisesThePetsLoyaltyAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 24));
            pet.Loyalty = 1000;
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(pet);

            Assert.AreEqual(1100, pet.Loyalty);
        }

        [TestMethod]
        public async Task PartnerMedicineLeavesLoyaltyAsItWasAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId, level: 10));
            partner.Loyalty = 1000;
            Holding(TeacherItemEffectType.PartnerLevelUp);

            await UseOnAsync(partner);

            Assert.AreEqual(11, partner.Level);
            Assert.AreEqual(1000, partner.Loyalty);
        }

        [TestMethod]
        public async Task StrangeFoodLowersAPetByOneLevelAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 25));
            pet.Experience = long.MaxValue;
            Holding(TeacherItemEffectType.PetLevelDown);

            await UseOnAsync(pet);

            Assert.AreEqual(24, pet.Level);
            Assert.IsTrue(pet.Experience < pet.XpLoad, "the experience must fit the lower level");
            Assert.AreEqual(0, Remaining());
            Assert.AreEqual(Game18NConstString.MateEatTentatively, LastMessage());
        }

        [TestMethod]
        public async Task StrangeFoodIsRefusedForALevelOnePetAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 1));
            Holding(TeacherItemEffectType.PetLevelDown);

            await UseOnAsync(pet);

            Assert.AreEqual(1, pet.Level);
            Assert.AreEqual(1, Remaining());
        }

        [TestMethod]
        public async Task ANameTagOpensTheNameWindowAndStaysUntilANameIsGivenAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId));
            Holding(TeacherItemEffectType.PetNameTag);

            await UseOnAsync(pet);

            Assert.IsTrue(_session.LastPackets.OfType<GuriPacket>().Any(g => g.Type == GuriPacketType.TextInput
                && g.Argument == PetNameHandler.TextInputArgument && g.EntityId == pet.MateTransportId));
            Assert.AreEqual(1, Remaining());
        }

        [TestMethod]
        public async Task StrangePetFoodIsRefusedForAPartnerAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId, level: 10));
            Holding(TeacherItemEffectType.PetLevelDown);

            await UseOnAsync(partner);

            Assert.AreEqual(10, partner.Level);
            Assert.AreEqual(1, Remaining());
        }

        [TestMethod]
        public async Task StrangePartnerFoodLowersAPartnerByOneLevelAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId, level: 10));
            Holding(TeacherItemEffectType.PartnerLevelDown);

            await UseOnAsync(partner);

            Assert.AreEqual(9, partner.Level);
            Assert.AreEqual(0, Remaining());
            Assert.AreEqual(Game18NConstString.PartnerEatHesitantly, LastMessage());
        }

        [TestMethod]
        public async Task PetFoodRaisesLoyaltyAndGivesExperienceAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 5));
            pet.Loyalty = 1000;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetFood, value: 50);

            await UseOnAsync(pet);

            Assert.AreEqual(1100, pet.Loyalty);
            Assert.AreEqual(50, pet.Experience);
            Assert.AreEqual(0, Remaining());
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.PetEatenEverything),
                _session.LastPackets.OfType<SayiPacket>().Last());
        }

        [TestMethod]
        public async Task PetFoodStopsAtFullLoyaltyAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 5));
            pet.Loyalty = (short)(new LoyaltyService().MaxLoyalty - 30);
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetFood, value: 50, amount: 2);

            await UseOnAsync(pet);
            await UseOnAsync(pet);

            Assert.AreEqual(new LoyaltyService().MaxLoyalty, pet.Loyalty);
            Assert.AreEqual(1, Remaining(), "a pet at full loyalty must not eat");
        }

        [TestMethod]
        public async Task PetFoodIsRefusedForAPartnerAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId));
            partner.Loyalty = 1000;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetFood, value: 50);

            await UseOnAsync(partner);

            Assert.AreEqual(1000, partner.Loyalty);
            Assert.AreEqual(1, Remaining());
            FoodIsForPetsWasSaid();
        }

        [TestMethod]
        public async Task PetFoodUsedOnThePlayerSaysWhoItIsForAsync()
        {
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetFood, value: 50);

            await UseAsync(VisualType.Player, _session.Character.CharacterId);

            Assert.AreEqual(1, Remaining());
            FoodIsForPetsWasSaid();
        }

        private void FoodIsForPetsWasSaid() =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.FeedPetIncreaseLoyaltyAndExperience),
                _session.LastPackets.OfType<SayiPacket>().Single());

        [TestMethod]
        public async Task FoodIsRefusedForAPetFiveLevelsBelowItsOwnerAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 25));
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(pet);

            Assert.AreEqual(25, pet.Level);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.CannotRaiseMoreWithFood, LastMessage());
        }

        [TestMethod]
        public async Task MedicineIsRefusedForAPartnerLessThanFiveLevelsBelowItsOwnerAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId, level: 26));
            Holding(TeacherItemEffectType.PartnerLevelUp);

            await UseOnAsync(partner);

            Assert.AreEqual(26, partner.Level);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.CannotRaiseMoreWithMedicine, LastMessage());
        }

        [TestMethod]
        public async Task PetFoodDoesNothingForAPartnerAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId));
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(partner);

            Assert.AreEqual(1, partner.Level);
            Assert.AreEqual(1, Remaining());
        }

        [TestMethod]
        public async Task PartnerMedicineRaisesAPartnerAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId));
            Holding(TeacherItemEffectType.PartnerLevelUp);

            await UseOnAsync(partner);

            Assert.AreEqual(2, partner.Level);
            Assert.AreEqual(0, Remaining());
        }

        [TestMethod]
        public async Task AnItemWithoutASelectedMateIsKeptAsync()
        {
            Owned(TestMates.Pet(_session.Character.CharacterId, level: 5));
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseAsync(VisualType.Player, _session.Character.CharacterId);

            Assert.AreEqual(1, Remaining());
        }

        [TestMethod]
        public async Task PickUpTrainingIsTaughtOnceAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId));
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5,
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            Holding(TeacherItemEffectType.PetPickUpTraining, amount: 2);

            await UseOnAsync(pet);
            Assert.IsTrue(pet.CanPickUp);
            Assert.AreEqual(Game18NConstString.PetCollectItems, LastMessage());
            Assert.AreEqual(MateExtensions.PickUpAuraEffect, pet.Entity.NotNull().Effect, "a pet out on the map starts showing it picks up");

            await UseOnAsync(pet);
            Assert.AreEqual(1, Remaining(), "a pet that already picks up must not eat a second lesson");
        }

        [TestMethod]
        public async Task SummoningBookMakesAMateSummonableOnceAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId));
            pet.IsSummonable = false;
            Holding(TeacherItemEffectType.MateSummoningBook, amount: 2);

            await UseOnAsync(pet);
            Assert.IsTrue(pet.IsSummonable);
            Assert.AreEqual(Game18NConstString.UsedMateSummoningBook, LastMessage());

            await UseOnAsync(pet);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.SummoningBookAlreadyUsed, LastMessage());
        }

        [TestMethod]
        public async Task TheSummoningBookRemoverTakesTheSymbolAwayOnceAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId));
            pet.IsSummonable = true;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.MateSummoningBook, value: 1, amount: 2);

            await UseOnAsync(pet);
            Assert.IsFalse(pet.IsSummonable);
            Assert.AreEqual(Game18NConstString.RemovedNosMateSummoningBookEffect, LastMessage());

            await UseOnAsync(pet);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.NosMateWithoutSummoningBookEffect, LastMessage());
        }

        [TestMethod]
        public async Task PremiumPetFoodFillsLoyaltyWithoutRaisingTheLevelAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 29));
            pet.Loyalty = 200;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetLevelUp, value: 1, amount: 2);

            await UseOnAsync(pet);
            Assert.AreEqual(new LoyaltyService().MaxLoyalty, pet.Loyalty);
            Assert.AreEqual(29, pet.Level);
            Assert.AreEqual(1, Remaining());

            await UseOnAsync(pet);
            Assert.AreEqual(1, Remaining(), "a pet at full loyalty must not eat");
        }

        [TestMethod]
        public async Task APetInTheTeamCannotBeReleasedAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId));
            Holding(TeacherItemEffectType.ReleasePet);

            await UseOnAsync(pet);

            Assert.IsTrue(_session.Character.Mates.ContainsKey(pet.MateTransportId));
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.CanNotReleasePetInYourTeam, LastMessage());
        }

        [TestMethod]
        public async Task APetAtHomeIsReleasedAsync()
        {
            var pet = await SavedAsync(Owned(TestMates.Pet(_session.Character.CharacterId, isTeamMember: false)));
            Holding(TeacherItemEffectType.ReleasePet);

            await UseOnAsync(pet);

            Assert.IsFalse(_session.Character.Mates.ContainsKey(pet.MateTransportId));
            Assert.AreEqual(0, Remaining());
            Assert.IsTrue(_session.LastPackets.OfType<PclearPacket>().Any(), "the pet windows keep a released pet until cleared");
        }

        [TestMethod]
        public async Task APartnerWearingEquipmentCannotBeReleasedAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId, isTeamMember: false));
            Wearing(NoscorePocketType.FirstPartnerInventory);
            Holding(TeacherItemEffectType.ReleasePartner);

            await UseOnAsync(partner);

            Assert.IsTrue(_session.Character.Mates.ContainsKey(partner.MateTransportId));
            Assert.AreEqual(Game18NConstString.ReleasePartnerWithoutEquipmentOnly, LastMessage());
        }

        [TestMethod]
        public async Task ThePartnerAfterAReleasedOneKeepsItsEquipmentAsync()
        {
            var first = await SavedAsync(Owned(TestMates.Partner(_session.Character.CharacterId, isTeamMember: false)));
            var second = Owned(TestMates.Partner(_session.Character.CharacterId, isTeamMember: false));
            second.PetSlot = 1;
            var gear = Wearing(NoscorePocketType.SecondPartnerInventory);
            Holding(TeacherItemEffectType.ReleasePartner);

            await UseOnAsync(first);

            Assert.AreEqual(0, second.PetSlot);
            Assert.AreEqual(NoscorePocketType.FirstPartnerInventory, gear.Type,
                "slots are given out again by order on login, so the gear has to follow its partner");
        }

        [TestMethod]
        public async Task AFittingCostumeChangesThePartnersLookAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId));
            Holding(ItemType.Special, ItemEffectType.ApplySkinPartner, PartnerVNum, BobSkin);

            await UseOnAsync(partner);

            Assert.AreEqual(BobSkin, partner.Skin);
            Assert.AreEqual(0, Remaining());
        }

        [TestMethod]
        public async Task ACostumeForAnotherPartnerIsRefusedAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId));
            Holding(ItemType.Special, ItemEffectType.ApplySkinPartner, 318, 1101);

            await UseOnAsync(partner);

            Assert.AreEqual(0, partner.Skin);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.CostumeNotFit, LastMessage());
        }

        [TestMethod]
        public async Task APartnerAlreadyInCostumeKeepsItAsync()
        {
            var partner = Owned(TestMates.Partner(_session.Character.CharacterId));
            partner.Skin = BobSkin;
            Holding(ItemType.Special, ItemEffectType.ApplySkinPartner, PartnerVNum, 1199);

            await UseOnAsync(partner);

            Assert.AreEqual(BobSkin, partner.Skin);
            Assert.AreEqual(1, Remaining());
        }

        [TestMethod]
        public async Task PickUpTrainingNeedsThePetToBeOutAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, isTeamMember: false));
            Holding(TeacherItemEffectType.PetPickUpTraining);

            await UseOnAsync(pet);

            Assert.IsFalse(pet.CanPickUp);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.UseOnlyIfPetAccompanyingPlayer, LastMessage());
        }

        [TestMethod]
        public async Task AnotherPlayersPetIsRefusedAsync()
        {
            var other = await World.CreateSessionAsync();
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = other.Channel.NotNull().Id,
                SessionId = other.SessionId,
                Sender = other,
                AccountName = other.Account.Name,
                Disconnect = () => Task.CompletedTask,
                CharacterId = other.Character.CharacterId,
                MapInstanceId = _session.Character.MapInstance.MapInstanceId
            });
            var pet = TestMates.Pet(other.Character.CharacterId);
            other.Character.Mates[pet.MateTransportId] = pet;
            Holding(TeacherItemEffectType.PetPickUpTraining);

            await UseOnAsync(pet);

            Assert.IsFalse(pet.CanPickUp);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.CannotUseOnOtherPlayersNosMates, LastMessage());
        }

        [TestMethod]
        public async Task PetFoodShowsTheMealOnAPetOutOnTheMapAsync()
        {
            var pet = Out(Owned(TestMates.Pet(_session.Character.CharacterId, level: 5)));
            pet.Loyalty = 200;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetFood, value: 50);

            await UseOnAsync(pet);

            CollectionAssert.IsSubsetOf(new[] { 5, 5002 }, MateEffectsShown(pet));
        }

        [TestMethod]
        public async Task PremiumPetFoodShowsTheMealOnAPetOutOnTheMapAsync()
        {
            var pet = Out(Owned(TestMates.Pet(_session.Character.CharacterId, level: 29)));
            pet.Loyalty = 200;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetLevelUp, value: 1);

            await UseOnAsync(pet);

            Assert.AreEqual(new LoyaltyService().MaxLoyalty, pet.Loyalty);
            CollectionAssert.AreEqual(new[] { 5, 5002 }, MateEffectsShown(pet));
        }

        [TestMethod]
        public async Task ACostumeOnAPartnerOutOnTheMapIsShownToTheMapAsync()
        {
            var partner = Out(Owned(TestMates.Partner(_session.Character.CharacterId)));
            Holding(ItemType.Special, ItemEffectType.ApplySkinPartner, PartnerVNum, BobSkin);

            await UseOnAsync(partner);

            var shown = _session.Character.MapInstance.LastPackets.OfType<CModePacket>().Single();
            Assert.AreEqual((VisualType.Npc, partner.MateTransportId, BobSkin), (shown.VisualType, shown.VisualId, shown.Morph));
        }

        [TestMethod]
        public async Task AnItemThatIsNeitherFoodNorCostumeIsLeftAloneAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 25));
            Holding(ItemType.Special, ItemEffectType.ItemPack);

            await UseOnAsync(pet);

            Assert.AreEqual(25, pet.Level);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(0, _session.LastPackets.Count);
        }

        private Mate Out(Mate mate)
        {
            var map = _session.Character.MapInstance;
            mate.Entity = new MateComponentBundle(map.EcsWorld.CreateMate((int)mate.MateTransportId, mate, map, 1, 1, 2), map.EcsWorld);
            return mate;
        }

        private int[] MateEffectsShown(Mate mate) => _session.Character.MapInstance.LastPackets.OfType<EffectPacket>()
            .Where(e => e.EffectType == VisualType.Npc && e.VisualEntityId == mate.MateTransportId).Select(e => e.Id).ToArray();

        private Mate Owned(Mate mate)
        {
            _session.Character.Mates[mate.MateTransportId] = mate;
            return mate;
        }

        private async Task<Mate> SavedAsync(Mate mate)
        {
            var saved = await World.MateDao.TryInsertOrUpdateAsync(GameObjectMapper.ToMateDto(mate));
            mate.MateId = saved.NotNull().MateId;
            return mate;
        }

        private void Holding(TeacherItemEffectType effect, short amount = 1) =>
            Holding(ItemType.Teacher, (ItemEffectType)effect, amount: amount);

        private void Holding(ItemType type, ItemEffectType effect, int value = 0, short morph = 0, short amount = 1)
        {
            var item = new Item
            {
                VNum = ItemVNum,
                Type = NoscorePocketType.Etc,
                ItemType = type,
                Effect = effect,
                EffectValue = value,
                Morph = morph
            };
            var inst = new ItemInstance(item) { Amount = amount };
            _item = _session.Character.Hold(inst, NoscorePocketType.Etc, 0);
        }

        private InventoryItemInstance Wearing(NoscorePocketType pocket)
        {
            const short gearVNum = 990;
            var inst = new ItemInstance(new Item { VNum = gearVNum, Type = NoscorePocketType.Equipment }) { Amount = 1 };
            var gear = _session.Character.Hold(inst, pocket, (short)EquipmentType.MainWeapon);
            return gear;
        }

        private Task UseOnAsync(Mate mate) => UseAsync(VisualType.Npc, mate.MateTransportId);

        private Task UseAsync(VisualType visualType, long visualId) =>
            _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _item, new UseItemPacket
            {
                VisualType = visualType,
                VisualId = visualId,
                Type = PocketType.Etc,
                Slot = 0,
                Mode = 0,
                Parameter = 0
            }));

        private static ISessionGroup BroadcastInto(List<int> effects, List<IPacket>? packets = null)
        {
            var group = new Mock<ISessionGroup>();
            group.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(sent =>
                {
                    effects.AddRange(sent.OfType<EffectPacket>().Select(e => e.Id));
                    packets?.AddRange(sent);
                })
                .Returns(Task.CompletedTask);
            return group.Object;
        }

        private int Remaining() => _session.Character.Inventory.CountItem(ItemVNum);

        private Game18NConstString? LastMessage() =>
            _session.LastPackets.OfType<MsgiPacket>().LastOrDefault()?.Message;
    }
}
