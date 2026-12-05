//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.PacketHandlers.Battle;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Battle
{
    [TestClass]
    public class SkillAmmunitionPacketHandlerTests
    {
        private const short Bow = 32;
        private const short Arrows = 2083;
        private const short CastId = 0;

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _target;
        private Mock<IBattleService> _battleService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.ItemList.Add(new Item { Type = NoscorePocketType.Etc, VNum = Arrows, ItemType = ItemType.Ammo });
            World.ItemList.Add(new Item
            {
                VNum = Bow, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, MaximumAmmo = 100, AmmunitionVNum = Arrows
            });
            _session = await World.CreateSessionAsync();
            _target = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _target.Character.MapInstance = World.GetBaseMap(1);
            World.Freeze<Mock<IEquipmentStatsService>>()
                .Setup(g => g.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _battleService = World.Freeze<Mock<IBattleService>>();
            _battleService.Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);
            World.UseReal<ISkillCastService, SkillCastService>();
            _session.Character.Skills = new ConcurrentDictionary<short, CharacterSkill>
            {
                [240] = new() { Skill = new SkillDto { SkillVNum = 240, CastId = CastId, Range = 8, Cooldown = 10, SkillType = 1 } }
            };
            var bow = World.GenerateItemProvider().Create(Bow);
            _session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(bow, _session.Character.CharacterId),
                NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
        }

        [TestMethod]
        public async Task AShotWithNoArrowsIsRefused()
        {
            await new Spec("A shot from an empty bow with no arrows in the bag is refused with the no-ammo message")
                .WhenAsync(Shooting)
                .Then(TheNoAmmoMessageShouldBeSent)
                .And(ACancelShouldBeSent)
                .And(TheBattleServiceShouldNotBeCalled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShotWithArrowsGoesThrough()
        {
            await new Spec("A shot from an empty bow with arrows in the bag goes through and opens a box")
                .Given(TheCharacterCarriesArrows)
                .WhenAsync(Shooting)
                .Then(TheBattleServiceShouldBeCalled)
                .And(TheCharacterShouldCarry_Arrows, 0)
                .ExecuteAsync();
        }

        private void TheCharacterCarriesArrows() =>
            _session.Character.InventoryService.AddItemToPocket(InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(Arrows, 1), _session.Character.CharacterId), NoscorePocketType.Etc, 0);

        private Task Shooting() =>
            World.Create<UseSkillPacketHandler>().ExecuteAsync(new UseSkillPacket
            {
                CastId = CastId,
                TargetVisualType = VisualType.Player,
                TargetId = _target.Character.VisualId,
            }, _session);

        private void TheNoAmmoMessageShouldBeSent() =>
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NoAmmo },
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private void ACancelShouldBeSent() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = CastId },
                _session.LastPackets.OfType<CancelPacket>().Single());

        private void TheBattleServiceShouldBeCalled() =>
            _battleService.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Once);

        private void TheBattleServiceShouldNotBeCalled() =>
            _battleService.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never);

        private void TheCharacterShouldCarry_Arrows(int amount) =>
            Assert.AreEqual(amount, _session.Character.InventoryService.CountItem(Arrows));
    }
}
