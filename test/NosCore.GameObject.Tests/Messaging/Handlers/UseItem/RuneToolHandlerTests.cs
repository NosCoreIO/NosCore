//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class RuneToolHandlerTests
    {
        private static readonly CarvedRune Older = new(RuneType.WeaponAttackIncreased, 2, false);

        private RuneBench _bench;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await RuneBench.CreateAsync();

        [TestMethod]
        [DataRow(true, Game18NConstString.FixedDamagedWeapon)]
        [DataRow(false, Game18NConstString.WeaponIsntDamaged)]
        public async Task TheAnvilRepairsDamagedGearOnly(bool damaged, Game18NConstString message)
        {
            _bench.WithGear(runes: Older);
            _bench.Gear.IsRuneDamaged = damaged;

            await UseAsync<RuneRepairHandler>(ItemEffectType.RuneRepairAnvil);

            Assert.IsFalse(_bench.Gear.IsRuneDamaged);
            ToolIsSpent(damaged, message);
        }

        [TestMethod]
        [DataRow(3, 2)]
        [DataRow(1, 0)]
        public async Task TheSolventTakesALevelFromTheLastRune(int level, int left)
        {
            _bench.WithGear(runes: [Older, new CarvedRune(RuneType.WeaponWolfPower, (byte)level, true)]);

            await UseAsync<RuneSolventHandler>(ItemEffectType.RuneSolvent);

            Assert.AreEqual(left, _bench.Gear.Runes.NotNull().Find(r => r.Type == RuneType.WeaponWolfPower)?.Level ?? 0);
            Assert.AreEqual(Older, _bench.Gear.Runes.NotNull()[0]);
            ToolIsSpent(true, Game18NConstString.RuneLevelReduced);
        }

        [TestMethod]
        public async Task TheSolventWorksOnceBetweenTwoCarvings()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponWolfPower, 3, true));
            _bench.Gear.IsRuneDissolved = true;

            await UseAsync<RuneSolventHandler>(ItemEffectType.RuneSolvent);

            ToolIsSpent(false, Game18NConstString.RuneSolventCannotBeUsed);
        }

        private async Task UseAsync<T>(ItemEffectType effect) where T : class
        {
            var tool = _bench.HoldTool(effect);
            var evt = new ItemUsedEvent(_bench.Session, tool, new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = _bench.CharacterId, Type = PocketType.Main, Slot = tool.Slot,
                Mode = 1, TargetType = PocketType.Equipment, TargetSlot = RuneBench.GearSlot
            });
            await _bench.World.Create<T>().HandleRoutedAsync(evt);
        }

        private void ToolIsSpent(bool spent, Game18NConstString message)
        {
            Assert.AreEqual(message, _bench.Session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(spent, _bench.Session.Character.Inventory.LoadBySlotAndType(RuneBench.ToolSlot, NoscorePocketType.Main) == null);
        }
    }
}
