//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class PartnerTests
    {
        private static readonly TimeSpan TransformBar = TimeSpan.FromSeconds(5.2);
        private static readonly TimeSpan LearnBar = TimeSpan.FromMilliseconds(3200);

        // The owner comes in with her partner at her side, wearing its card, and has it take the card's look.
        private static async Task<(TestClient Owner, long Partner)> EnterWithATransformedPartnerAsync(string name)
        {
            var player = await Harness.AddPlayerAsync(name, WorldData.Meadow, 59, 59);
            await Harness.GivePartnerAsync(player, skillRank: SpPartnerRank.F);
            var owner = Harness.Client(player);
            try
            {
                await owner.EnterWorldAsync(player.Slot);
                var partner = (await owner.ExpectSinceAsync<ScnPacket>(0, p => p.NpcMonsterVNum == WorldData.PartnerVNum, "her partner"))
                    .TransportId;
                var toggled = owner.Mark();
                await owner.SendAsync(new PslPacket { Type = PslPacketType.Unwear });
                await owner.ExpectSinceAsync<PdelayPacket>(toggled, null, "the transformation bar");
                await Task.Delay(TransformBar);
                await owner.SendAsync(new PslPacket { Type = PslPacketType.Wear });
                await owner.ExpectSinceAsync<PSkiPacket>(toggled, null, "the partner skill bar");
                return (owner, partner);
            }
            catch
            {
                await owner.DisposeAsync();
                throw;
            }
        }

        private static async Task<TestClient> EnterWithAPartnerAsync(byte agility)
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GivePartnerAsync(player, agility);
            var owner = Harness.Client(player);
            try
            {
                await owner.EnterWorldAsync(player.Slot);
                await owner.ExpectSinceAsync<ScnPacket>(0, p => p.NpcMonsterVNum == WorldData.PartnerVNum, "her partner");
                return owner;
            }
            catch
            {
                await owner.DisposeAsync();
                throw;
            }
        }

        private static MsgiPacket Told(Game18NConstString message) => new() { Type = MessageType.Default, Message = message };

        [TestMethod]
        public async Task APartnerLearnsACardSkillOnceItsAgilityIsFull()
        {
            await using var alice = await EnterWithAPartnerAsync(agility: 100);
            var learning = alice.Mark();

            await alice.SendAsync(new PsopPacket { PetSlot = 0, SkillSlot = 0, Option = 0 });

            await alice.ExpectSinceAsync<PdelayPacket>(learning, null, "the bar over the partner");
            await Task.Delay(LearnBar);
            await alice.SendAsync(new PsopPacket { PetSlot = 0, SkillSlot = 0, Option = 1 });
            PacketAssert.AreEqual(new ModaliPacket { Type = 1, Message = Game18NConstString.YourPartnerNowHasSkill },
                await alice.ExpectSinceAsync<ModaliPacket>(learning, null, "the learned skill"));
            await alice.ExpectSinceAsync<ScnPacket>(learning, p => p.NpcMonsterVNum == WorldData.PartnerVNum, "the partner's card shown again");
            var again = alice.Mark();
            await alice.SendAsync(new PsopPacket { PetSlot = 0, SkillSlot = 0, Option = 0 });
            PacketAssert.AreEqual(Told(Game18NConstString.PartnerHasSkill),
                await alice.ExpectSinceAsync<MsgiPacket>(again, p => p.Message == Game18NConstString.PartnerHasSkill));
        }

        // Three partners need no extra slot, so the fourth is the first one a Partner Slot Expansion makes room for.
        [TestMethod]
        public async Task TheFourthPartnerKeepsItsWeaponAcrossALogin()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 59, c => c.MaxPartnerCount = 4);
            await using (var context = Harness.Database.CreateContext())
            {
                for (var place = 1; place <= 4; place++)
                {
                    context.Add(new Mate
                    {
                        CharacterId = player.CharacterId, VNum = WorldData.PartnerVNum, MateType = MateType.Partner, Level = 1, Loyalty = 1000,
                        Hp = short.MaxValue, Mp = short.MaxValue, IsTeamMember = place == 4, IsSummonable = true
                    });
                    await context.SaveChangesAsync();
                }
            }

            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.PartnerSword, Amount = 1 }, NoscorePocketType.Equipment);
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                var wearing = alice.Mark();

                await alice.SendAsync(new WearPacket { InventorySlot = 0, PartnerSlot = 4 });

                await alice.ExpectSinceAsync<ScnPacket>(wearing, HoldsTheSword, "the fourth partner with its weapon");
            }

            await using var back = await Harness.ComeBackAsync(player);
            await back.ExpectSinceAsync<ScnPacket>(0, HoldsTheSword, "the weapon still on the fourth partner");

            static bool HoldsTheSword(ScnPacket p) => p is { PetId: 3, WeaponInstanceDetails.ItemId: WorldData.PartnerSword };
        }

        // The client sends wear_pc for a partner card double-clicked in the card inventory while the partner is
        // shown in the character window. The card the partner wore takes its place there.
        [TestMethod]
        public async Task ACardFromTheCardInventoryIsPutOnThePartner()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GivePartnerAsync(player);
            await Harness.GiveAsync(player, new SpecialistInstance { ItemVNum = WorldData.PartnerCard, Amount = 1, Agility = 50 },
                NoscorePocketType.Specialist);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<ScnPacket>(0, p => p.NpcMonsterVNum == WorldData.PartnerVNum, "her partner");
            var wearing = alice.Mark();

            await alice.SendAsync(new WearPcPacket { InventorySlot = 0, PartnerSlot = 1 });

            await alice.ExpectSinceAsync<IvnPacket>(wearing, p => p.Type == PocketType.Specialist
                && p.IvnSubPackets?.Any(item => item.Slot == 0 && item.VNum == WorldData.PartnerCard) == true,
                "the card the partner wore, back in the card inventory");
            var shown = await alice.ExpectSinceAsync<ScnPacket>(wearing, p => p.NpcMonsterVNum == WorldData.PartnerVNum,
                "the partner shown with its new card");
            Assert.AreEqual((byte)50, shown.SpDetails?.AgilityPercentage);
        }

        [TestMethod]
        public async Task APartnerWithoutFullAgilityCannotLearnASkill()
        {
            await using var alice = await EnterWithAPartnerAsync(agility: 99);

            await alice.SendAsync(new PsopPacket { PetSlot = 0, SkillSlot = 0, Option = 0 });

            PacketAssert.AreEqual(new ModaliPacket { Type = 1, Message = Game18NConstString.PartnerNeedAgility }, await alice.ExpectAsync<ModaliPacket>());
        }

        private static Task CastOnItselfAsync(TestClient owner, long partner) =>
            owner.SendAsync(new UpsPacket { MateTransportId = partner, TargetType = VisualType.Npc, TargetId = partner, SkillSlot = 0 });

        private static Func<SuPacket, bool> CastOnItself(long partner) =>
            p => p.VisualType == VisualType.Npc && p.VisualId == partner && p.TargetVisualType == VisualType.Npc && p.TargetId == partner
                && p.SkillVnum == WorldData.PartnerSkill;

        [TestMethod]
        public async Task APartnerSkillCentredOnThePartnerBuffsItAndCostsItsMana()
        {
            var (alice, partner) = await EnterWithATransformedPartnerAsync("Alice");
            await using var owner = alice;
            var cast = owner.Mark();

            await CastOnItselfAsync(owner, partner);

            await owner.ExpectSinceAsync(cast, CastOnItself(partner), "the skill landing on the partner");
            await owner.ExpectSinceAsync<BfPacket>(cast,
                p => p.VisualType == VisualType.Npc && p.VisualId == partner && p.Buff is { } buff && buff.BuffId == WorldData.PartnerBuff
                    && buff.Duration > 0, "the partner's buff");
            var bars = await owner.ExpectSinceAsync<PstPacket>(cast, p => p.Type == VisualType.Npc && p.VisualId == partner && p.MpLeft < 100,
                "the partner's bars after the mana it spent");
            Assert.IsTrue(bars.Buffs?.Any(b => b?.CardId == WorldData.PartnerBuff) == true, "the buff shows under the partner");
        }

        [TestMethod]
        [SilentRequest("u_ps", "the skill bar shows the cooldown")]
        public async Task APartnerSkillCentredOnThePartnerWaitsForItsCooldown()
        {
            var (alice, partner) = await EnterWithATransformedPartnerAsync("Alice");
            await using var owner = alice;
            await CastOnItselfAsync(owner, partner);
            await owner.ExpectAsync(CastOnItself(partner), "the first cast");
            var again = owner.Mark();

            await CastOnItselfAsync(owner, partner);

            Assert.IsTrue(await owner.NoneSinceAsync(again, CastOnItself(partner), TimeSpan.FromSeconds(1)), "no second cast");
        }
    }
}
