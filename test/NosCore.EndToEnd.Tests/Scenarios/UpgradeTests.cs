//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.EquipmentUpgradeService;
using NosCore.Algorithm.PartnerGearExchangeService;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class UpgradeTests
    {
        private const long Gold = 100_000;

        private static readonly EquipmentUpgradeService Costs = new();

        private static readonly PartnerGearExchangeService Exchange = new();

        private static readonly RequestNpcPacket TalkToTheBlacksmith = new() { Type = VisualType.Npc, TargetId = WorldData.Blacksmith };

        private static readonly NrunPacket OpenTheUpgradeWindow = new()
        {
            Runner = NrunRunnerType.UpgradeItem, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.Blacksmith
        };

        private static readonly UpgradePacket UpgradeTheBlade = new()
        {
            UpgradeType = UpgradePacketType.UpgradeItem, InventoryType = PocketType.Equipment, Slot = 0
        };

        // A character by the blacksmith with a blade and, unless told otherwise, what a first upgrade costs.
        private static async Task<Player> SmithingAsync(Action<WearableInstance>? blade = null, long gold = Gold,
            bool withMaterials = true)
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Town, WorldData.BlacksmithX, WorldData.BlacksmithY + 1,
                c => c.Gold = gold);
            var instance = new WearableInstance { ItemVNum = WorldData.Blade, Amount = 1 };
            blade?.Invoke(instance);
            await Harness.GiveAsync(player, instance, NoscorePocketType.Equipment);
            if (withMaterials)
            {
                await Harness.GiveAsync(player, WorldData.CellaPowder, 100, pocket: NoscorePocketType.Etc);
                await Harness.GiveAsync(player, WorldData.SoulGem, 10, slot: 1, pocket: NoscorePocketType.Etc);
            }

            return player;
        }

        private static async Task OpenTheUpgradeWindowAsync(TestClient client)
        {
            await client.SendAsync(TalkToTheBlacksmith);
            await client.ExpectAsync<NpcReqPacket>(p => p.Type == VisualType.Npc && p.TargetId == WorldData.Blacksmith,
                "the blacksmith's dialog");
            await client.SendAsync(OpenTheUpgradeWindow);
            await client.ExpectAsync<WopenPacket>(p => p.Type == WindowType.UpgradeItem, "the upgrade window");
        }

        [TestMethod]
        public async Task AFullGaugeMakesTheNextUpgradeSucceedAndChargesItsPrice()
        {
            var player = await SmithingAsync(b => b.PityGauge = (short)Costs.PityGaugeMaximum);
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheUpgradeWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBlade);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.UpgradeSuccessful },
                await alice.ExpectSinceAsync<MsgiPacket>(upgraded, null, "the upgrade's outcome"));
            await alice.ExpectSinceAsync<GoldPacket>(upgraded, p => p.Gold == Gold - Costs.GetGoldCost(0), "the upgrade's price");
            await alice.ExpectSinceAsync<IvnPacket>(upgraded, p => p.Type == PocketType.Equipment
                && p.IvnSubPackets?.Single() is { Slot: 0, UpgradeDesign: 1 } item && item.VNum == WorldData.Blade, "the blade one level up");
            await alice.ExpectSinceAsync<IvnPacket>(upgraded, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Single() is { Slot: 0 } item && item.VNum == WorldData.CellaPowder
                && item.RareAmount == 100 - Costs.GetCellaCost(0), "the Cella Powder spent");
        }

        [TestMethod]
        public async Task AFixedItemIsNotUpgradedAndTheSmithSaysSo()
        {
            var player = await SmithingAsync(b => b.IsFixed = true);
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheUpgradeWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBlade);

            await alice.ExpectSinceAsync<SayiPacket>(upgraded, p => p.VisualId == alice.CharacterId
                && p.Message == Game18NConstString.ItemFixedLevel, "the fixed item");
            PacketAssert.AreEqual(new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow },
                await alice.ExpectSinceAsync<ShopEndPacket>(upgraded, null, "the upgrade window closing"));
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(upgraded, null, TimeSpan.FromSeconds(1)), "gold was taken");
        }

        [TestMethod]
        public async Task AnUpgradeWithoutTheGoldIsRefused()
        {
            var player = await SmithingAsync(gold: 0);
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheUpgradeWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBlade);

            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.NotEnoughGold },
                await alice.ExpectSinceAsync<InfoiPacket>(upgraded, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<IvnPacket>(upgraded, null, TimeSpan.FromSeconds(1)), "nothing in the bag changed");
        }

        [TestMethod]
        public async Task AnUpgradeWithoutTheMaterialsIsRefusedAndCostsNothing()
        {
            var player = await SmithingAsync(withMaterials: false);
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheUpgradeWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBlade);

            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.NotEnoughIngredients },
                await alice.ExpectSinceAsync<InfoiPacket>(upgraded, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(upgraded, null, TimeSpan.FromSeconds(1)), "gold was taken");
        }

        [TestMethod]
        public async Task AnItemAtTheHighestLevelIsRefusedWithItsLine()
        {
            var player = await SmithingAsync(b => b.Upgrade = Costs.MaxUpgrade);
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheUpgradeWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBlade);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CanNotUpgraded },
                await alice.ExpectSinceAsync<MsgiPacket>(upgraded, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(upgraded, null, TimeSpan.FromSeconds(1)), "gold was taken");
        }

        [TestMethod]
        [SilentRequest("up_gr", "no upgrade window is open")]
        public async Task NothingIsUpgradedWithoutTheUpgradeWindowOpen()
        {
            var player = await SmithingAsync(b => b.PityGauge = (short)Costs.PityGaugeMaximum);
            await using var alice = await Harness.EnterAsync(player);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBlade);

            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(upgraded, null, TimeSpan.FromSeconds(1)), "an upgrade was rolled");
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(upgraded, null, TimeSpan.Zero), "gold was taken");
        }

        [TestMethod]
        public async Task AnUpgradeIsStoredAtOnce()
        {
            var player = await SmithingAsync(b => b.PityGauge = (short)Costs.PityGaugeMaximum);
            await using (var alice = await Harness.EnterAsync(player))
            {
                await OpenTheUpgradeWindowAsync(alice);
                await alice.SendAsync(UpgradeTheBlade);
                await alice.ExpectAsync<MsgiPacket>(p => p.Message == Game18NConstString.UpgradeSuccessful, "the upgrade's outcome");
            }

            await using var back = await Harness.ComeBackAsync(player);
            Assert.IsTrue(back.Received.OfType<InvPacket>().Where(p => p.Type == PocketType.Equipment).SelectMany(p => p.IvnSubPackets ?? [])
                    .Any(item => item is { Slot: 0, UpgradeDesign: 1 } && item.VNum == WorldData.Blade),
                "the blade is one level up after coming back");
        }

        // The partner's piece is another item, so what the sword was has to be stored with it.
        [TestMethod]
        public async Task ASwordMadeIntoAPartnersIsWornByItAndKeepsItsDamageAfterComingBack()
        {
            var player = await SmithingAsync(withMaterials: false);
            await Harness.GiveAsync(player, new WearableInstance
            {
                ItemVNum = WorldData.PlayerSword, Amount = 1, Rare = 2, Upgrade = 3, DamageMinimum = 4, DamageMaximum = 5
            }, NoscorePocketType.Equipment, slot: 1);
            await Harness.GiveAsync(player, WorldData.RiverSand, 99, pocket: NoscorePocketType.Main);
            await Harness.GivePartnerAsync(player);
            EInfoWeaponPacket worn;
            await using (var alice = await Harness.EnterAsync(player))
            {
                await OpenTheUpgradeWindowAsync(alice);
                var exchanged = alice.Mark();
                await alice.SendAsync(new UpgradePacket
                {
                    UpgradeType = UpgradePacketType.ItemToPart, InventoryType = PocketType.Equipment, Slot = 1
                });
                await alice.ExpectSinceAsync<PdtiPacket>(exchanged, p => p.Type == PdtiPacketType.ConvertIntoPartnerEquipment
                    && p.Vnum == WorldData.PartnerSword, "the partner's sword in the window");
                await alice.ExpectSinceAsync<GoldPacket>(exchanged, p => p.Gold == Gold - Exchange.GetGoldCost(1), "the exchange's price");
                await alice.ExpectSinceAsync<IvnPacket>(exchanged, p => p.Type == PocketType.Main
                    && p.IvnSubPackets?.Single() is { Slot: 0 } item && item.RareAmount == 99 - Exchange.GetSandCost(1), "the sand spent");

                var wearing = alice.Mark();
                await alice.SendAsync(new WearPacket { InventorySlot = 1, PartnerSlot = 1 });
                await alice.ExpectSinceAsync<ScnPacket>(wearing, p => p.WeaponInstanceDetails != null, "the partner with its sword");
                worn = await PartnersWeaponAsync(alice);
            }

            Assert.AreEqual((WorldData.PartnerSword, WorldData.PlayerSwordDamageMinimum + 4, WorldData.PlayerSwordDamageMaximum + 5),
                (worn.ItemVNum, worn.DamageMinimum, worn.DamageMaximum));
            await using var back = await Harness.ComeBackAsync(player);
            PacketAssert.AreEqual(worn, await PartnersWeaponAsync(back));
        }

        private static async Task<EInfoWeaponPacket> PartnersWeaponAsync(TestClient owner)
        {
            var asked = owner.Mark();
            await owner.SendAsync(new EquipmentInfoPacket
            {
                Type = EquipmentInfoType.PartnerEquipment, Slot = 1, MateSlot = (byte)EquipmentType.MainWeapon
            });
            return await owner.ExpectSinceAsync<EInfoWeaponPacket>(asked, null, "the partner's sword's window");
        }

        [TestMethod]
        public async Task AnUntradableSwordMadeIntoAPartnersStaysUntradable()
        {
            var player = await SmithingAsync(withMaterials: false);
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.PlayerSword, Amount = 1 }, NoscorePocketType.Equipment, slot: 1);
            await Harness.GiveAsync(player, WorldData.RiverSand, 99, pocket: NoscorePocketType.Main);
            await using var alice = await Harness.EnterAsync(player);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Town, WorldData.BlacksmithX, WorldData.BlacksmithY + 2);
            await OpenTheUpgradeWindowAsync(alice);
            await alice.SendAsync(new UpgradePacket
            {
                UpgradeType = UpgradePacketType.ItemToPart, InventoryType = PocketType.Equipment, Slot = 1
            });
            await alice.ExpectAsync<PdtiPacket>(p => p.Vnum == WorldData.PartnerSword, "the partner's sword");

            await alice.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Requested, VisualId = bob.CharacterId });
            await bob.ExpectAsync<Dlgi2Packet>();
            await bob.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.List, VisualId = alice.CharacterId });
            await bob.ExpectAsync<ServerExcListPacket>();
            var offered = bob.Mark();
            await alice.SendAsync(new ExcListPacket
            {
                Gold = 0, BankGold = 0, SubPackets = [new ExcListSubPacket { Slot = 1, PocketType = PocketType.Equipment, Amount = 1 }]
            });

            await bob.ExpectSinceAsync<ExcClosePacket>(offered, p => p.Type == ExchangeResultType.Failure, "the trade ending");
            Assert.IsTrue(await bob.NoneSinceAsync<ServerExcListPacket>(offered, null, TimeSpan.Zero), "the sword was shown on offer");
        }

        private static readonly UpgradePacket UpgradeTheBladeProtected = new()
        {
            UpgradeType = UpgradePacketType.UpgradeItemProtected, InventoryType = PocketType.Equipment, Slot = 0
        };

        // The scroll's menu offers the protected upgrade; the menu belongs to the player, not to an NPC.
        private static async Task OpenTheProtectedWindowAsync(TestClient client)
        {
            await client.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = client.CharacterId, Type = PocketType.Etc, Slot = 2, Mode = 0, Parameter = 0
            });
            await client.ExpectAsync<GuriPacket>(p => p.Type == GuriPacketType.ShopTypeMenu, "the scroll's menu");
            await client.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.ProbabilityUIs, Type = (short)UpgradePacketType.UpgradeItemProtected,
                VisualType = VisualType.Player, VisualId = client.CharacterId
            });
            await client.ExpectAsync<WopenPacket>(p => p.Type == WindowType.UpgradeItemProtected, "the protected upgrade window");
        }

        [TestMethod]
        [DataRow(WorldData.EquipmentProtectionScroll)]
        [DataRow(WorldData.EventEquipmentProtectionScroll)]
        public async Task AProtectedUpgradeSpendsTheScroll(short scroll)
        {
            var player = await SmithingAsync(b => b.PityGauge = (short)Costs.PityGaugeMaximum);
            await Harness.GiveAsync(player, scroll, 2, slot: 2, pocket: NoscorePocketType.Etc);
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheProtectedWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBladeProtected);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.UpgradeSuccessful },
                await alice.ExpectSinceAsync<MsgiPacket>(upgraded, null, "the upgrade's outcome"));
            await alice.ExpectSinceAsync<IvnPacket>(upgraded, p => p.Type == PocketType.Equipment
                && p.IvnSubPackets?.Single() is { Slot: 0, UpgradeDesign: 1 } item && item.VNum == WorldData.Blade, "the blade one level up");
            await alice.ExpectSinceAsync<IvnPacket>(upgraded, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Single() is { Slot: 2, RareAmount: 1 } item && item.VNum == scroll,
                "one scroll spent");
        }

        [TestMethod]
        [SilentRequest("up_gr", "the blacksmith does not offer the window")]
        public async Task TheBlacksmithDoesNotRunAProtectedUpgrade()
        {
            var player = await SmithingAsync(b => b.PityGauge = (short)Costs.PityGaugeMaximum);
            await Harness.GiveAsync(player, WorldData.EquipmentProtectionScroll, 2, slot: 2, pocket: NoscorePocketType.Etc);
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheUpgradeWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBladeProtected);

            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(upgraded, null, TimeSpan.FromSeconds(1)), "an upgrade was rolled");
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(upgraded, null, TimeSpan.Zero), "gold was taken");
            Assert.IsTrue(await alice.NoneSinceAsync<IvnPacket>(upgraded, null, TimeSpan.Zero), "the bag changed");
        }

        [TestMethod]
        public async Task AnUpgradeCostsWhatItsLevelCosts()
        {
            const byte level = 1;
            Assert.AreEqual(UpgradeGemType.SoulGem, Costs.GetGemType(level), "the scenario gives soul gems");
            Assert.IsTrue(Costs.GetCellaCost(level) <= 100 && Costs.GetGemCost(level) <= 10 && Costs.GetShardCost(level) == 0,
                "the scenario gives enough materials");
            var player = await SmithingAsync(b =>
            {
                b.Upgrade = level;
                b.PityGauge = (short)Costs.PityGaugeMaximum;
            });
            await using var alice = await Harness.EnterAsync(player);
            await OpenTheUpgradeWindowAsync(alice);

            var upgraded = alice.Mark();
            await alice.SendAsync(UpgradeTheBlade);

            await alice.ExpectSinceAsync<MsgiPacket>(upgraded, p => p.Message == Game18NConstString.UpgradeSuccessful, "the upgrade's outcome");
            await alice.ExpectSinceAsync<GoldPacket>(upgraded, p => p.Gold == Gold - Costs.GetGoldCost(level), "the upgrade's price");
            await alice.ExpectSinceAsync<IvnPacket>(upgraded, p => p.Type == PocketType.Equipment
                && p.IvnSubPackets?.Single() is { Slot: 0, UpgradeDesign: level + 1 } item && item.VNum == WorldData.Blade, "the blade one level up");
            await alice.ExpectSinceAsync<IvnPacket>(upgraded, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Single() is { Slot: 0 } item && item.VNum == WorldData.CellaPowder
                && item.RareAmount == 100 - Costs.GetCellaCost(level), "the Cella Powder spent");
            await alice.ExpectSinceAsync<IvnPacket>(upgraded, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Single() is { Slot: 1 } item && item.VNum == WorldData.SoulGem
                && item.RareAmount == 10 - Costs.GetGemCost(level), "the gems spent");
        }
    }
}
