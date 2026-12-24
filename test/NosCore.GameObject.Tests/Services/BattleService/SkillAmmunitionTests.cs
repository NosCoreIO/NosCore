//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SkillAmmunitionTests
    {
        private const short Bow = 32;
        private const short Crossbow = 68;
        private const short Sword = 18;
        private const short Bolts = 2082;
        private const short Arrows = 2083;

        private TestWorld World;
        private ClientSession _session;
        private CharacterSkill _skill;
        private SkillCastService _service;
        private SkillCastRefusal _refusal;
        private WearableInstance _weapon;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.ItemList.Add(new Item { Type = NoscorePocketType.Etc, VNum = Arrows, ItemType = ItemType.Ammo });
            World.ItemList.Add(new Item { Type = NoscorePocketType.Etc, VNum = Bolts, ItemType = ItemType.Ammo });
            World.ItemList.Add(new Item
            {
                VNum = Bow, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, MaximumAmmo = 100, AmmunitionVNum = Arrows
            });
            World.ItemList.Add(new Item
            {
                VNum = Crossbow, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.SecondaryWeapon, MaximumAmmo = 100, AmmunitionVNum = Bolts
            });
            World.ItemList.Add(new Item
            {
                VNum = Sword, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, MaximumAmmo = 100
            });
            _session = await World.CreateSessionAsync();
            _session.Character.Mp = 100;
            World.Freeze<Mock<IEquipmentStatsService>>()
                .Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _service = World.Create<SkillCastService>();
        }

        [TestMethod]
        public async Task AnEmptyBowWithNoArrowsIsRefused()
        {
            await new Spec("A shot from an empty bow is refused when the bag holds no arrows")
                .Given(TheCharacterWears_, Bow)
                .And(TheCharacterKnowsASkillFiringTheMainWeapon)
                .When(TheCastIsChecked)
                .Then(TheCastShouldBe_, SkillCastRefusal.NoAmmo)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptyBowReloadsFromABox()
        {
            await new Spec("A shot from an empty bow opens a box of arrows, says so, and leaves 99 shots")
                .Given(TheCharacterIsA_, CharacterClassType.Archer)
                .And(TheCharacterWears_, Bow)
                .And(TheCharacterKnowsASkillFiringTheMainWeapon)
                .And(TheCharacterCarries_Of_, (short)3, Arrows)
                .WhenAsync(TheCastIsChecked_AndSpent)
                .Then(TheCastShouldBe_, SkillCastRefusal.None)
                .And(TheCharacterShouldCarry_Of_, 2, Arrows)
                .And(TheWeaponShouldHold_Shots, 99)
                .And(TheReloadLineShouldBe_, Game18NConstString.ArrowsReloaded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoadedBowSpendsOneShot()
        {
            await new Spec("A loaded bow spends one shot a cast and opens no box")
                .Given(TheCharacterWears_, Bow)
                .And(TheWeaponHolds_Shots, (byte)5)
                .And(TheCharacterKnowsASkillFiringTheMainWeapon)
                .WhenAsync(TheCastIsChecked_AndSpent)
                .Then(TheCastShouldBe_, SkillCastRefusal.None)
                .And(TheWeaponShouldHold_Shots, 4)
                .And(NoReloadLineShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastShotLeavesTheBowEmptyForTheNextCast()
        {
            await new Spec("Once the last shot is gone, the next cast needs a box")
                .Given(TheCharacterWears_, Bow)
                .And(TheWeaponHolds_Shots, (byte)1)
                .And(TheCharacterKnowsASkillFiringTheMainWeapon)
                .WhenAsync(TheCastIsChecked_AndSpent)
                .And(TheCooldownIsOver)
                .And(TheCastIsChecked)
                .Then(TheWeaponShouldHold_Shots, 0)
                .And(TheCastShouldBe_, SkillCastRefusal.NoAmmo)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACrossbowReloadsWithAmmoLine()
        {
            await new Spec("A swordsman's crossbow reloads from bolts and says so")
                .Given(TheCharacterIsA_, CharacterClassType.Swordsman)
                .And(TheCharacterWears_, Crossbow)
                .And(TheCharacterKnowsASkillFiringTheSecondaryWeapon)
                .And(TheCharacterCarries_Of_, (short)1, Bolts)
                .WhenAsync(TheCastIsChecked_AndSpent)
                .Then(TheCharacterShouldCarry_Of_, 0, Bolts)
                .And(TheWeaponShouldHold_Shots, 99)
                .And(TheReloadLineShouldBe_, Game18NConstString.BoltsReloaded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMainWeaponSkillLeavesTheCrossbowAlone()
        {
            await new Spec("A skill using the main weapon spends none of the secondary crossbow's shots")
                .Given(TheCharacterWears_, Crossbow)
                .And(TheCharacterKnowsASkillFiringTheMainWeapon)
                .WhenAsync(TheCastIsChecked_AndSpent)
                .Then(TheCastShouldBe_, SkillCastRefusal.None)
                .And(TheWeaponShouldHold_Shots, 0)
                .And(NoReloadLineShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponWithoutAmmunitionNeedsNone()
        {
            await new Spec("A sword needs no ammunition")
                .Given(TheCharacterWears_, Sword)
                .And(TheCharacterKnowsASkillFiringTheMainWeapon)
                .WhenAsync(TheCastIsChecked_AndSpent)
                .Then(TheCastShouldBe_, SkillCastRefusal.None)
                .And(NoReloadLineShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FishingFiresNoArrow()
        {
            await new Spec("Casting a fishing line with an empty bow needs no arrows")
                .Given(TheCharacterWears_, Bow)
                .And(TheCharacterKnowsHowToFish)
                .WhenAsync(TheCastIsChecked_AndSpent)
                .Then(TheCastShouldBe_, SkillCastRefusal.None)
                .And(NoReloadLineShouldBeSent)
                .ExecuteAsync();
        }

        private void TheCharacterWears_(short vnum)
        {
            var item = World.ItemList.Single(i => i.VNum == vnum);
            _weapon = (WearableInstance)World.GenerateItemProvider().Create(vnum);
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(_weapon, _session.Character.CharacterId),
                NoscorePocketType.Wear, (short)item.EquipmentSlot);
        }

        private void TheCharacterIsA_(CharacterClassType characterClass) => _session.Character.Class = characterClass;

        private void TheWeaponHolds_Shots(byte shots) => _weapon.Ammo = shots;

        private void TheCharacterKnowsASkillFiringTheMainWeapon() => KnowsASkill(false);

        private void TheCharacterKnowsASkillFiringTheSecondaryWeapon() => KnowsASkill(true);

        private void TheCharacterKnowsHowToFish() => KnowsASkill(false, SkillTrigger.CastLine);

        private void KnowsASkill(bool secondary, SkillTrigger trigger = SkillTrigger.None) =>
            _skill = new CharacterSkill
            {
                CharacterId = _session.Character.CharacterId,
                SkillVNum = 240,
                Skill = new SkillDto { SkillVNum = 240, CastId = 0, Cooldown = 10, UsesSecondaryWeapon = secondary, Trigger = trigger },
            };

        private void TheCharacterCarries_Of_(short amount, short vnum) =>
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(vnum, amount), _session.Character.CharacterId), NoscorePocketType.Etc, 0);

        private void TheCastIsChecked() => _refusal = _service.Check(_session.Character, _skill, out _);

        private async Task TheCastIsChecked_AndSpent()
        {
            _refusal = _service.Check(_session.Character, _skill, out var mpCost);
            await _service.SpendAsync(_session.Character, _skill, mpCost);
        }

        private void TheCooldownIsOver() => World.Clock.Advance(Duration.FromSeconds(2));

        private void TheCastShouldBe_(SkillCastRefusal refusal) => Assert.AreEqual(refusal, _refusal);

        private void TheCharacterShouldCarry_Of_(int amount, short vnum) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(vnum));

        private void TheWeaponShouldHold_Shots(int shots) => Assert.AreEqual((byte)shots, _weapon.Ammo ?? 0);

        private void TheReloadLineShouldBe_(Game18NConstString line)
        {
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = SayColorType.Yellow,
                Message = line,
            }, _session.LastPackets.OfType<SayiPacket>().Single());
            var packets = _session.LastPackets.ToList();
            Assert.IsTrue(packets.FindIndex(p => p is SayiPacket) < packets.FindIndex(p => p is IvnPacket));
        }

        private void NoReloadLineShouldBeSent() =>
            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
    }
}
