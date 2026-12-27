//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Algorithm.SpPerfectionService;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Packets.ServerPackets.Visibility;
using System.Linq;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class SpecialistCardTests
    {
        private static readonly TimeSpan TransformingTime = TimeSpan.FromSeconds(5.2);

        private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(1);

        // The channel whose clock the side effect scenario moves, as the Act 4 scenarios do.
        private const int OwnClock = 1;

        private const short SideEffectSeconds = 10;

        private static readonly SpUpgradeService Upgrades = new();

        private static readonly SpPerfectionService Perfection = new();

        private static readonly SpTransformPacket WearSp = new() { Type = SlPacketType.WearSp };

        private static readonly SpTransformPacket Transform = new() { Type = SlPacketType.WearSpAndTransform };

        private static readonly UpgradePacket UpgradeTheCard = new()
        {
            UpgradeType = UpgradePacketType.UpgradeSpNoProtection, InventoryType = PocketType.Equipment, Slot = 0
        };

        private static readonly UpgradePacket PerfectTheCard = new()
        {
            UpgradeType = UpgradePacketType.PerfectSp, InventoryType = PocketType.Equipment, Slot = 0
        };

        private static async Task<TestClient> WearingAsync(SpecialistInstance? card, Action<Character>? configure = null,
            int channel = 0)
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c =>
            {
                c.SpPoint = 10_000;
                configure?.Invoke(c);
            });
            if (card != null)
            {
                await Harness.GiveAsync(player, card, NoscorePocketType.Wear, (short)EquipmentType.Sp);
            }

            return await Harness.EnterAsync(player, channel);
        }

        private static SpecialistInstance Chef(byte spLevel = 1) =>
            new() { ItemVNum = WorldData.ChefCard, Amount = 1, SpLevel = spLevel };

        private static async Task TransformAsync(TestClient client)
        {
            await client.SendAsync(WearSp);
            await client.ExpectAsync<DelayPacket>(description: "the transformation bar");
            await Task.Delay(TransformingTime);
            var transforming = client.Mark();
            await client.SendAsync(Transform);
            await client.ExpectSinceAsync<CModePacket>(transforming, p => p.VisualId == client.CharacterId, "the transformation");
        }

        // The id the client names the worn card by, read from the card's own info.
        private static async Task<int> TransportIdAsync(TestClient client)
        {
            var asked = client.Mark();
            await client.SendAsync(new EquipmentInfoPacket { Type = EquipmentInfoType.Worn, Slot = (short)EquipmentType.Sp });
            return (await client.ExpectSinceAsync<SlInfoPacket>(asked, null, "the worn card's info")).TransportId;
        }

        private static MsgiPacket Refusal(Game18NConstString message) => new() { Type = MessageType.Default, Message = message };

        [TestMethod]
        public async Task ASoulstoneRaisesACardToPlusNineOnceConfirmed()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Soulstone, 1, pocket: NoscorePocketType.Main);
            await Harness.GiveAsync(player, new SpecialistInstance { ItemVNum = WorldData.FencerCard, Amount = 1, SpLevel = 1 },
                NoscorePocketType.Equipment);
            await using var alice = await Harness.EnterAsync(player);
            var used = alice.Mark();

            await alice.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0,
                TargetType = PocketType.Equipment, TargetSlot = 0
            });

            var question = await alice.ExpectSinceAsync<QnaiPacket>(used,
                p => p.Question == Game18NConstString.ThisItemIncreasesTheSpecialistCard, "the question");
            var confirmed = alice.Mark();
            await alice.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));
            await alice.ExpectSinceAsync<MsgiPacket>(confirmed, p => p.Message == Game18NConstString.TheSpecialistCardSUpgradeLevel, "the success");
            var asked = alice.Mark();
            await alice.SendAsync(new EquipmentInfoPacket { Type = EquipmentInfoType.Equipment, Slot = 0 });
            var card = await alice.ExpectSinceAsync<SlInfoPacket>(asked, null, "the card's info");
            Assert.AreEqual((9, 41), ((int)card.Upgrade, (int)card.SpLevel));
        }

        [TestMethod]
        public async Task TransformingWithoutAWornCardIsRefused()
        {
            await using var alice = await WearingAsync(null);

            var asked = alice.Mark();
            await alice.SendAsync(WearSp);

            PacketAssert.AreEqual(Refusal(Game18NConstString.NoSpecialistCardEquipped),
                await alice.ExpectSinceAsync<MsgiPacket>(asked, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<DelayPacket>(asked, null, TimeSpan.Zero), "the transformation bar started");
        }

        [TestMethod]
        public async Task TransformingWithNoPointsLeftIsRefused()
        {
            await using var alice = await WearingAsync(Chef(), c =>
            {
                c.SpPoint = 0;
                c.SpAdditionPoint = 0;
                // Dated past any day the test clock reaches, so logging in does not refill the points.
                c.SpPointsRefilledAt = SystemClock.Instance.GetCurrentInstant() + Duration.FromDays(365);
            });

            var asked = alice.Mark();
            await alice.SendAsync(WearSp);

            PacketAssert.AreEqual(Refusal(Game18NConstString.ZeroPointsTransformationCancelled),
                await alice.ExpectSinceAsync<MsgiPacket>(asked, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<DelayPacket>(asked, null, TimeSpan.Zero), "the transformation bar started");
        }

        [TestMethod]
        [SilentRequest("sl", "the client waits for the bar")]
        public async Task TransformingBeforeTheBarHasRunDoesNothing()
        {
            await using var alice = await WearingAsync(Chef());
            await alice.SendAsync(WearSp);
            await alice.ExpectAsync<DelayPacket>(description: "the transformation bar");

            var early = alice.Mark();
            await alice.SendAsync(Transform);

            Assert.IsTrue(await alice.NoneSinceAsync<CModePacket>(early, p => p.VisualId == alice.CharacterId, Quiet),
                "the character transformed before the bar ran");
        }

        [TestMethod]
        public async Task TakingTheCardOffStartsASideEffectThatBlocksTheNextTransformationUntilItEnds()
        {
            await using var alice = await WearingAsync(Chef(), channel: OwnClock);
            await TransformAsync(alice);

            var off = alice.Mark();
            await alice.SendAsync(WearSp);

            PacketAssert.AreEqual(new SdPacket { Cooldown = SideEffectSeconds },
                await alice.ExpectSinceAsync<SdPacket>(off, null, "the side effect's length"));
            PacketAssert.AreEqual(new SayiPacket
                {
                    VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = SayColorType.Red,
                    Message = Game18NConstString.DurationOfSideEffect, ArgumentType = 4, Game18NArguments = { SideEffectSeconds }
                },
                await alice.ExpectSinceAsync<SayiPacket>(off, p => p.Message == Game18NConstString.DurationOfSideEffect,
                    "the side effect announced"));

            var tooSoon = alice.Mark();
            await alice.SendAsync(WearSp);
            var refusal = await alice.ExpectSinceAsync<MsgiPacket>(tooSoon, null, "the side effect refusal");
            Assert.AreEqual(Game18NConstString.CantTrasformWithSideEffect, refusal.Message);
            Assert.AreEqual(4, refusal.ArgumentType);
            Assert.IsTrue(await alice.NoneSinceAsync<DelayPacket>(tooSoon, null, TimeSpan.Zero), "the bar started during the side effect");

            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromSeconds(SideEffectSeconds + 1));

            var later = alice.Mark();
            await alice.SendAsync(WearSp);
            await alice.ExpectSinceAsync<DelayPacket>(later, null, "the transformation bar once the side effect is over");
        }

        [TestMethod]
        public async Task PointsCannotBeSpentWithoutBeingTransformed()
        {
            var card = Chef(spLevel: 30);
            await using var alice = await WearingAsync(card);

            var transportId = await TransportIdAsync(alice);
            var spent = alice.Mark();
            await alice.SendAsync(new SpTransformPacket
            {
                Type = SlPacketType.ChangePoints, Unknown = 0, Unknown2 = 0, TransportId = transportId, SpecialistDamage = 1,
                SpecialistDefense = 0, SpecialistElement = 0, SpecialistHP = 0
            });

            PacketAssert.AreEqual(Refusal(Game18NConstString.SpecialistCardMustBeEquipped),
                await alice.ExpectSinceAsync<MsgiPacket>(spent, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<SlInfoPacket>(spent, null, TimeSpan.Zero), "points were spent");
        }

        [TestMethod]
        public async Task SpentPointsLeaveTheCardAndRefreshTheStats()
        {
            const byte spLevel = 30;
            var card = Chef(spLevel);
            await using var alice = await WearingAsync(card);
            await TransformAsync(alice);

            var transportId = await TransportIdAsync(alice);
            var spent = alice.Mark();
            await alice.SendAsync(new SpTransformPacket
            {
                Type = SlPacketType.ChangePoints, Unknown = 0, Unknown2 = 0, TransportId = transportId, SpecialistDamage = 1,
                SpecialistDefense = 0, SpecialistElement = 0, SpecialistHP = 0
            });

            var info = await alice.ExpectSinceAsync<SlInfoPacket>(spent, null, "the card's points");
            Assert.AreEqual(new SpecialistPointService().GetSpecialistPoints(spLevel, 0) - 1, info.FreeSpPoints);
            await alice.ExpectSinceAsync<ScPacket>(spent, null, "the refreshed stats");
        }

        [TestMethod]
        [SilentRequest("sl", "the window stops at the points left")]
        public async Task SpendingMorePointsThanTheCardHasIsIgnored()
        {
            const byte spLevel = 30;
            var card = Chef(spLevel);
            await using var alice = await WearingAsync(card);
            await TransformAsync(alice);

            var transportId = await TransportIdAsync(alice);
            var spent = alice.Mark();
            await alice.SendAsync(new SpTransformPacket
            {
                Type = SlPacketType.ChangePoints, Unknown = 0, Unknown2 = 0, TransportId = transportId,
                SpecialistDamage = (short)(new SpecialistPointService().GetSpecialistPoints(spLevel, 0) + 1),
                SpecialistDefense = 0, SpecialistElement = 0, SpecialistHP = 0
            });

            Assert.IsTrue(await alice.NoneSinceAsync<SlInfoPacket>(spent, null, Quiet), "points were spent");
        }

        // A character by the alchemist, with the card in the first equipment slot and the upgrade window open.
        private static async Task<TestClient> AtTheAlchemistAsync(Action<SpecialistInstance> card, int npc = 0)
        {
            var target = npc == 0 ? WorldData.Alchemist : npc;
            var (x, y) = npc == 0 ? (WorldData.AlchemistX, WorldData.AlchemistY) : (WorldData.BlacksmithX, WorldData.BlacksmithY);
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Town, x, (short)(y + 1), c => c.Gold = 10_000_000);
            var instance = new SpecialistInstance { ItemVNum = WorldData.ChefCard, Amount = 1, SpLevel = 99 };
            card(instance);
            await Harness.GiveAsync(player, instance, NoscorePocketType.Equipment);
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = target });
                await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == target, "the dialog");
                await client.SendAsync(new NrunPacket
                {
                    Runner = NrunRunnerType.UpgradeItem, Type = 0, VisualType = VisualType.Npc, VisualId = target
                });
                await client.ExpectAsync<WopenPacket>(p => p.Type == WindowType.UpgradeItem, "the upgrade window");
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        private static async Task RefusedAsync(TestClient client, UpgradePacket attempt, Game18NConstString reason)
        {
            var tried = client.Mark();
            await client.SendAsync(attempt);

            PacketAssert.AreEqual(new SayiPacket
                {
                    VisualType = VisualType.Player, VisualId = client.CharacterId, Type = SayColorType.Yellow, Message = reason
                },
                await client.ExpectSinceAsync<SayiPacket>(tried, null, "the refusal"));
            Assert.IsTrue(await client.NoneSinceAsync<GoldPacket>(tried, null, Quiet), "gold was taken");
            Assert.IsTrue(await client.NoneSinceAsync<MsgiPacket>(tried, null, TimeSpan.Zero), "an attempt was rolled");
        }

        [TestMethod]
        public async Task ACardBelowTheJobLevelIsNotUpgraded()
        {
            await using var alice = await AtTheAlchemistAsync(c => c.SpLevel = (byte)(Upgrades.GetMinimumJobLevel(0) - 1));
            await RefusedAsync(alice, UpgradeTheCard, Game18NConstString.SpecialistCardRequireLevelTwentyOne);
        }

        [TestMethod]
        public async Task AnUpgradeWithoutAngelFeathersIsRefused()
        {
            await using var alice = await AtTheAlchemistAsync(_ => { });
            await RefusedAsync(alice, UpgradeTheCard, Game18NConstString.NotEnoughAngelFeathers);
        }

        [TestMethod]
        public async Task ACardAtTheHighestUpgradeIsNotUpgraded()
        {
            await using var alice = await AtTheAlchemistAsync(c => c.Upgrade = Upgrades.MaxUpgrade);
            await RefusedAsync(alice, UpgradeTheCard, Game18NConstString.MaximumUpgradeReached);
        }

        [TestMethod]
        public async Task ACardWhoseSoulIsDestroyedIsNotUpgraded()
        {
            await using var alice = await AtTheAlchemistAsync(c => c.Rare = -2);
            await RefusedAsync(alice, UpgradeTheCard, Game18NConstString.CantUseBecauseSoulDestroyed);
        }

        [TestMethod]
        public async Task ACardWhoseSoulIsDestroyedIsNotPerfected()
        {
            await using var alice = await AtTheAlchemistAsync(c => c.Rare = -2);
            await RefusedAsync(alice, PerfectTheCard, Game18NConstString.CantUseBecauseSoulDestroyed);
        }

        [TestMethod]
        public async Task AFullyPerfectedCardIsNotPerfectedAgain()
        {
            await using var alice = await AtTheAlchemistAsync(c => c.SpStoneUpgrade = Perfection.MaxPerfection);
            await RefusedAsync(alice, PerfectTheCard, Game18NConstString.MaximumUpgradeReached);
        }

        [TestMethod]
        [SilentRequest("up_gr", "the blacksmith does not offer the window")]
        public async Task TheBlacksmithNeitherUpgradesNorPerfectsSpecialistCards()
        {
            await using var alice = await AtTheAlchemistAsync(c => c.Rare = -2, npc: WorldData.Blacksmith);

            var tried = alice.Mark();
            await alice.SendAsync(UpgradeTheCard);
            await alice.SendAsync(PerfectTheCard);

            Assert.IsTrue(await alice.NoneSinceAsync<SayiPacket>(tried, null, Quiet), "the blacksmith answered for the card");
            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(tried, null, TimeSpan.Zero), "an attempt was rolled");
        }

        [TestMethod]
        public async Task ACardLevellingUpWhileWornTeachesTheSkillsItsNewLevelUnlocks()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71, c => c.SpPoint = 10_000);
            await Harness.GiveAsync(player, new SpecialistInstance
            {
                ItemVNum = WorldData.ChefCard, Amount = 1, SpLevel = 1, Xp = new SpExperienceService().GetSpExperience(1, false) - 1
            }, NoscorePocketType.Wear, (short)EquipmentType.Sp);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey,
                "the prey on the map");
            await TransformAsync(alice);
            var beforeTheKill = alice.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            await alice.ExpectSinceAsync<MsgiPacket>(beforeTheKill, p => p.Message == Game18NConstString.SpecialistLevelIncreased, "the card's level");
            await alice.ExpectSinceAsync<MsgiPacket>(beforeTheKill, p => p.Message == Game18NConstString.SkillLearned, "the new skill announced");
            await alice.ExpectSinceAsync<SkiPacket>(beforeTheKill, p => p.Skills?.Any(s => s?.SkillVnum == WorldData.ChefLevelTwoSkill) == true,
                "the card's bar with the new skill");
        }
    }
}
