//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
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
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;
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
                new NosCore.GameObject.Services.MateService.PartnerSkillCatalog(new()));
            World.Inject<NosCore.GameObject.Services.MateService.IMateStatsService>(World.Create<MateStatsService>());
            _handler = new MateItemHandler(mateService, World.Create<MateStatsService>(),
                World.Create<NosCore.GameObject.Services.MateService.MateProgressionService>(),
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        [TestMethod]
        public async Task FoodRaisesAPetThatIsFarEnoughBelowItsOwnerAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 25));
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(pet);

            Assert.AreEqual(26, pet.Level);
            Assert.AreEqual(0, Remaining());
        }

        [TestMethod]
        public async Task GourmetFoodAlsoRaisesThePetsLoyaltyAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 25));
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
            pet.Loyalty = MateItemHandler.MaxLoyalty - 30;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetFood, value: 50, amount: 2);

            await UseOnAsync(pet);
            await UseOnAsync(pet);

            Assert.AreEqual(MateItemHandler.MaxLoyalty, pet.Loyalty);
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
        }

        [TestMethod]
        public async Task FoodIsRefusedForAPetTooCloseToItsOwnerAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, level: 26));
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(pet);

            Assert.AreEqual(26, pet.Level);
            Assert.AreEqual(1, Remaining());
            Assert.AreEqual(Game18NConstString.TooLowLevelToUpPet, LastMessage());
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
            Assert.AreEqual(MateItemHandler.MaxLoyalty, pet.Loyalty);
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
        public async Task APetThatCannotBeDeletedIsKeptWithItsItemAsync()
        {
            var pet = Owned(TestMates.Pet(_session.Character.CharacterId, isTeamMember: false));
            Holding(TeacherItemEffectType.ReleasePet);

            await UseOnAsync(pet);

            Assert.IsTrue(_session.Character.Mates.ContainsKey(pet.MateTransportId));
            Assert.AreEqual(1, Remaining());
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
        public async Task FoodShowsTheLevelUpOnAPetOutOnTheMapAsync()
        {
            var pet = Out(Owned(TestMates.Pet(_session.Character.CharacterId, level: 25)));
            Holding(TeacherItemEffectType.PetLevelUp);

            await UseOnAsync(pet);

            Assert.AreEqual(26, pet.Level);
            CollectionAssert.AreEqual(new[] { 8, 198 }, MateEffectsShown(pet));
        }

        [TestMethod]
        public async Task PetFoodShowsTheMealOnAPetOutOnTheMapAsync()
        {
            var pet = Out(Owned(TestMates.Pet(_session.Character.CharacterId, level: 5)));
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetFood, value: 50);

            await UseOnAsync(pet);

            CollectionAssert.AreEqual(new[] { 5, 5002 }, MateEffectsShown(pet));
        }

        [TestMethod]
        public async Task PremiumPetFoodShowsTheMealOnAPetOutOnTheMapAsync()
        {
            var pet = Out(Owned(TestMates.Pet(_session.Character.CharacterId, level: 29)));
            pet.Loyalty = 200;
            Holding(ItemType.Teacher, (ItemEffectType)TeacherItemEffectType.PetLevelUp, value: 1);

            await UseOnAsync(pet);

            Assert.AreEqual(MateItemHandler.MaxLoyalty, pet.Loyalty);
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
            var inst = new ItemInstanceForTest(ItemVNum) { Amount = amount, Item = item };
            _item = InventoryItemInstance.Create(inst, _session.Character.CharacterId);
            _item.Slot = 0;
            _item.Type = NoscorePocketType.Etc;
            _session.Character.InventoryService[_item.ItemInstanceId] = _item;
        }

        private InventoryItemInstance Wearing(NoscorePocketType pocket)
        {
            const short gearVNum = 990;
            var inst = new ItemInstanceForTest(gearVNum) { Amount = 1 };
            var gear = InventoryItemInstance.Create(inst, _session.Character.CharacterId);
            gear.Slot = (short)EquipmentType.MainWeapon;
            gear.Type = pocket;
            _session.Character.InventoryService[gear.ItemInstanceId] = gear;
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

        private int Remaining() => _session.Character.InventoryService.CountItem(ItemVNum);

        private Game18NConstString? LastMessage() =>
            _session.LastPackets.OfType<MsgiPacket>().LastOrDefault()?.Message;

        private sealed class ItemInstanceForTest(short vnum) : ItemInstanceDto, IItemInstance
        {
            public new Guid Id { get; set; } = Guid.NewGuid();
            public new short ItemVNum { get; set; } = vnum;
            public Item Item { get; set; } = new() { VNum = vnum, Type = NoscorePocketType.Equipment };
            public object Clone() => MemberwiseClone();
        }
    }
}
