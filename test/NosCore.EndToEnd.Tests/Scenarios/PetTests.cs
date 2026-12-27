//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.EntityFrameworkCore;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class PetTests
    {
        private const short SkillOfTheOwner = 200;
        private const short MaxLoyalty = 3000;
        private const short ConfirmSendBack = 5;
        private const short SentBack = 6;
        private const short SendBackBar = 3000;
        private const short NoSkill = -1;
        private const short NoTeam = -2;
        private const int MostOrders = 5;
        private const int BiterDamage = 150;

        // The channel whose clock the hit back scenario moves past the pet's cooldown.
        private const int OwnClock = 1;

        // The owner stands a cell from the monster, which puts the pet that came in at her side on it.
        private static async Task<TestClient> EnterWithAPetAsync(string name)
        {
            var player = await Harness.AddPlayerAsync(name, WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player);
            return await Harness.EnterAsync(player);
        }

        private static async Task<long> PetOfAsync(TestClient owner) =>
            (await owner.ExpectSinceAsync<ScpPacket>(0, p => p.PetId == 0 && p.NpcMonsterVNum == WorldData.PetVNum, "her pet in the pet list"))
            .TransportId;

        private static Func<SuPacket, bool> HitBy(long pet) =>
            p => p.VisualType == VisualType.Npc && p.VisualId == pet
                && p.TargetVisualType == VisualType.Monster && p.TargetId == WorldData.SturdyMonster;

        private static Func<PetskiPacket, bool> BarOf(short first) =>
            p => p.FirstSkillVNum == first && p.SecondSkillVNum == NoSkill && p.ThirdSkillVNum == NoSkill;

        private static Task OrderAsync(TestClient owner, long pet, short skill) =>
            owner.SendAsync(new UpetPacket { MateTransportId = pet, TargetType = VisualType.Monster, TargetId = WorldData.SturdyMonster, SkillVNum = skill });

        private static Task PetManagementAsync(TestClient owner, short step, long pet) =>
            owner.SendAsync(new NrunPacket { Runner = NrunRunnerType.PetManagement, Type = step, VisualType = VisualType.Monster, VisualId = pet });

        [TestMethod]
        public async Task AnOwnerEnteringTheWorldIsShownTheSkillBarOfHerTeamPet()
        {
            await using var alice = await EnterWithAPetAsync("Alice");

            await alice.ExpectSinceAsync(0, BarOf(WorldData.PetSkill), "the pet's skill bar");
            await alice.ExpectSinceAsync<PetCool2Packet>(0, p => p is { Cooldown1: 0, Cooldown2: 0, Cooldown3: 0 }, "nothing of it cooling down");
        }

        [TestMethod]
        public async Task SendingThePetHomeTakesItsSkillBarAway()
        {
            await using var alice = await EnterWithAPetAsync("Alice");
            var pet = await PetOfAsync(alice);
            await alice.ExpectSinceAsync(0, BarOf(WorldData.PetSkill), "the pet's skill bar");
            var sent = alice.Mark();

            await PetManagementAsync(alice, ConfirmSendBack, pet);
            await alice.ExpectSinceAsync<DelayPacket>(sent, p => p.Delay == SendBackBar, "the bar before it leaves");
            await Task.Delay(SendBackBar + 200);
            await PetManagementAsync(alice, SentBack, pet);

            await alice.ExpectSinceAsync<OutPacket>(sent, p => p.VisualType == VisualType.Npc && p.VisualId == pet, "the pet leaving");
            await alice.ExpectSinceAsync<PetskiPacket>(sent, p => p.FirstSkillVNum == NoTeam && p.SecondSkillVNum == null,
                "the skill bar going with it");
        }

        [TestMethod]
        [SilentRequest("u_pet", "the skill bar shows the cooldown")]
        public async Task APetSkillIsReadyAgainOnceItHasCooledDown()
        {
            await using var alice = await EnterWithAPetAsync("Alice");
            var pet = await PetOfAsync(alice);
            var ordered = alice.Mark();
            await OrderAsync(alice, pet, WorldData.PetSkill);
            await alice.ExpectSinceAsync(ordered, HitBy(pet), "the first hit");

            await alice.ExpectSinceAsync<PetsrPacket>(ordered, p => p.Slot == 0, "the slot ready again");
            var again = alice.Mark();
            await OrderAsync(alice, pet, WorldData.PetSkill);

            await alice.ExpectSinceAsync(again, HitBy(pet), "a second hit");
        }

        [TestMethod]
        [SilentRequest("u_pet", "the skill bar shows the cooldown")]
        public async Task APetUsesASkillOfItsOwnOnAMonsterAndEveryoneSeesIt()
        {
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 62);
            await using var alice = await EnterWithAPetAsync("Alice");
            var pet = await PetOfAsync(alice);
            var ordered = alice.Mark();
            var watched = bob.Mark();

            await OrderAsync(alice, pet, WorldData.PetSkill);

            var cast = await bob.ExpectSinceAsync<CtPacket>(watched,
                p => p.VisualType == VisualType.Npc && p.VisualId == pet && p.SkillId == WorldData.PetSkill && p.TargetVisualType == VisualType.Monster
                    && p.TargetId == WorldData.SturdyMonster, "the pet's cast");
            Assert.AreEqual((long)WorldData.PetSkill, cast.SkillId, "the cast names the skill");
            var hit = await bob.ExpectSinceAsync(watched, HitBy(pet), "the pet's hit");
            Assert.AreEqual((long)WorldData.PetSkill, hit.SkillVnum, "the hit is the skill that was ordered");
            Assert.AreEqual((long)WorldData.PetSkillCooldown, hit.SkillCooldown, "with the skill's own cooldown");

            var bars = await alice.ExpectSinceAsync<PstPacket>(ordered, p => p.Type == VisualType.Npc && p.VisualId == pet, "the pet's bars");
            Assert.IsTrue(bars.MpLeft < 100, "the skill cost the pet mana");
        }

        [TestMethod]
        [SilentRequest("u_pet", "the skill bar shows the cooldown")]
        public async Task APetSkillIsRefusedUntilItHasCooledDown()
        {
            await using var alice = await EnterWithAPetAsync("Alice");
            var pet = await PetOfAsync(alice);
            await OrderAsync(alice, pet, WorldData.PetSkill);
            await alice.ExpectAsync(HitBy(pet), "the first hit");
            var again = alice.Mark();

            await OrderAsync(alice, pet, WorldData.PetSkill);

            Assert.IsTrue(await alice.NoneSinceAsync(again, HitBy(pet), TimeSpan.FromSeconds(1)),
                "the pet does not use the skill a second time while it cools down");
        }

        [TestMethod]
        public async Task AMonsterHitByAPetHitsItBackAndKnocksItOut()
        {
            await using var alice = await NextToTheMaulerAsync(angels: 0);
            var pet = await PetOfAsync(alice);
            var sent = alice.Mark();

            await KnockOutAsync(alice, pet, sent);

            await alice.ExpectSinceAsync<MsgiPacket>(sent, p => p.Message == Game18NConstString.NosMateDeadMiniland,
                "the owner told the pet went home");
        }

        [TestMethod]
        public async Task AHeldGuardianAngelBringsAKnockedOutPetBack()
        {
            await using var alice = await NextToTheMaulerAsync(angels: 2);
            var pet = await PetOfAsync(alice);
            var sent = alice.Mark();

            await KnockOutAsync(alice, pet, sent);

            await alice.ExpectSinceAsync<IvnPacket>(sent, p => p.Type == PocketType.Main
                && p.IvnSubPackets?.Single() is { Slot: 0, VNum: WorldData.PetGuardianAngel, RareAmount: 1 }, "one angel used");
            await alice.ExpectSinceAsync<InPacket>(sent, p => p.VisualType == VisualType.Npc && p.VisualId == pet, "the pet back beside her");
            Assert.IsFalse(alice.Since<MsgiPacket>(sent).Any(p => p.Message == Game18NConstString.NosMateDeadMiniland),
                "the pet does not go home");
        }

        [TestMethod]
        public async Task TheLevelAndDefenceOfAPetTakeFromAMonstersBlow()
        {
            const byte level = 40;
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 78, 18, c => c.Level = level);
            await Harness.GivePetAsync(player, level: level);
            await using var alice = await Harness.EnterAsync(player, OwnClock);
            var pet = await PetOfAsync(alice);
            var sent = alice.Mark();

            var blow = await ProvokeAsync(alice, pet, WorldData.Biter, sent);

            // The 39 levels between them take 39 off; what is missing beyond that is the pet's defence.
            Assert.IsTrue(blow.Damage < BiterDamage - (level - 1), $"the blow of {BiterDamage} took {blow.Damage}");
        }

        // The pet comes in a cell down and right of her, beside the mauler.
        private static async Task<TestClient> NextToTheMaulerAsync(short angels)
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 88, 58);
            await Harness.GivePetAsync(player);
            if (angels > 0)
            {
                await Harness.GiveAsync(player, WorldData.PetGuardianAngel, angels, pocket: NoscorePocketType.Main);
            }

            return await Harness.EnterAsync(player, OwnClock);
        }

        private static async Task KnockOutAsync(TestClient alice, long pet, int sent) =>
            Assert.IsFalse((await ProvokeAsync(alice, pet, WorldData.Mauler, sent)).TargetIsAlive, "the blow knocks the pet out");

        // Sends the pet at a monster that hits back, and returns the first blow the pet takes.
        private static async Task<SuPacket> ProvokeAsync(TestClient alice, long pet, int monster, int sent)
        {
            // A dodged blow deals nothing and draws no aggro, so the pet is sent again until one lands.
            for (var order = 1; ; order++)
            {
                var ordered = alice.Mark();
                await alice.SendAsync(new SuCtlPacket { MapId = WorldData.Meadow, Amount = 1, Mates = [new SuCtlSubPacket { MateTransportId = pet, TargetType = VisualType.Monster, TargetId = monster }] });
                var hit = await alice.ExpectSinceAsync<SuPacket>(ordered,
                    p => p.VisualType == VisualType.Npc && p.VisualId == pet
                        && p.TargetVisualType == VisualType.Monster && p.TargetId == monster, "the pet's blow");
                if (hit.Damage != 0)
                {
                    break;
                }

                Assert.IsTrue(order < MostOrders, "the monster dodged every blow of the pet");
                await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMilliseconds(WorldData.PetBasicCooldown * 100));
            }

            return await alice.ExpectSinceAsync<SuPacket>(sent,
                p => p.VisualType == VisualType.Monster && p.VisualId == monster
                    && p.TargetVisualType == VisualType.Npc && p.TargetId == pet && p.Damage != 0,
                "the monster hitting the pet back", TimeSpan.FromSeconds(20));
        }

        [TestMethod]
        public async Task APetSentAtAMonsterHitsItWithItsBasicAttackNotItsSkill()
        {
            await using var alice = await EnterWithAPetAsync("Alice");
            var pet = await PetOfAsync(alice);
            var sent = alice.Mark();

            await alice.SendAsync(new SuCtlPacket { MapId = WorldData.Meadow, Amount = 1, Mates = [new SuCtlSubPacket { MateTransportId = pet, TargetType = VisualType.Monster, TargetId = WorldData.SturdyMonster }] });

            var hit = await alice.ExpectSinceAsync(sent, HitBy(pet), "the pet's hit");
            Assert.AreEqual(0L, hit.SkillVnum, "no skill");
            Assert.AreEqual((long)WorldData.PetBasicCooldown, hit.SkillCooldown, "the pet's basic cooldown");
            Assert.AreEqual(11L, hit.AttackAnimation, "the basic attack's animation");
            Assert.AreEqual(0L, hit.SkillEffect, "the pet's own hit effect");
        }

        [TestMethod]
        [SilentRequest("u_pet", "the pet stays where it is")]
        public async Task APetStrikesFromFartherUnderACardThatLengthensItsReach()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 65);
            await Harness.TeachAsync(player, WorldData.LongReachSkill);
            await Harness.GivePetAsync(player);
            await using var alice = await Harness.EnterAsync(player);
            var pet = await PetOfAsync(alice);
            var ordered = alice.Mark();
            await OrderAsync(alice, pet, WorldData.PetSkill);
            Assert.IsTrue(await alice.NoneSinceAsync(ordered, HitBy(pet), TimeSpan.FromSeconds(1)), "the monster is out of its own reach");
            var cast = alice.Mark();

            await alice.SendAsync(new UseSkillPacket { CastId = WorldData.LongReachSkillCastId, TargetVisualType = VisualType.Npc, TargetId = pet });
            await alice.ExpectSinceAsync<BfPacket>(cast, p => p.VisualType == VisualType.Npc && p.VisualId == pet
                && p.Buff?.BuffId == WorldData.RangeCard, "the card on the pet");
            await OrderAsync(alice, pet, WorldData.PetSkill);

            await alice.ExpectSinceAsync(cast, HitBy(pet), "its blow from where it stands");
        }

        [TestMethod]
        [SilentRequest("u_pet", "the pet's bar does not hold the skill")]
        public async Task APetOnlyUsesTheSkillsOfItsOwnBar()
        {
            await using var alice = await EnterWithAPetAsync("Alice");
            var pet = await PetOfAsync(alice);
            var ordered = alice.Mark();

            await OrderAsync(alice, pet, SkillOfTheOwner);

            Assert.IsTrue(await alice.NoneSinceAsync(ordered, HitBy(pet), TimeSpan.FromSeconds(1)),
                "a skill that is not the pet's own is not cast");
        }

        [TestMethod]
        public async Task APetFedASnackSparklesAndTheOwnerIsToldItAteEverything()
        {
            var player = await Harness.AddPlayerAsync("Fay", WorldData.Meadow, 59, 59);
            await Harness.GivePetAsync(player);
            await Harness.GiveAsync(player, WorldData.PetSnack, 2, pocket: NoscorePocketType.Main);
            await using var fay = Harness.Client(player);
            await fay.EnterWorldAsync(player.Slot);
            var pet = await PetOfAsync(fay);
            var fed = fay.Mark();

            await fay.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Npc, VisualId = pet, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player, VisualId = fay.CharacterId, Type = SayColorType.Yellow,
                Message = Game18NConstString.PetEatenEverything
            }, await fay.ExpectSinceAsync<SayiPacket>(fed, p => p.Message == Game18NConstString.PetEatenEverything, "the pet's meal"));
            await fay.ExpectSinceAsync<EffectPacket>(fed, p => p.EffectType == VisualType.Npc && p.VisualEntityId == pet && p.Id == 5,
                "the pet sparkling");
            await fay.ExpectSinceAsync<EffectPacket>(fed, p => p.EffectType == VisualType.Npc && p.VisualEntityId == pet && p.Id == 5002,
                "the pet's aura");
            await fay.ExpectSinceAsync<IvnPacket>(fed, p => p.Type == PocketType.Main
                && p.IvnSubPackets?.Single() is { Slot: 0, VNum: WorldData.PetSnack, RareAmount: 1 }, "one snack eaten");
        }

        private static async Task<(TestClient Owner, long Pet, Player Player)> OwnerFeedingAsync(short item, short loyalty = 1000,
            byte ownerLevel = 0, byte petLevel = 1)
        {
            var player = await Harness.AddPlayerAsync("Fay", WorldData.Meadow, 59, 59,
                ownerLevel == 0 ? null : c => c.Level = ownerLevel);
            await Harness.GivePetAsync(player, loyalty: loyalty, level: petLevel);
            await Harness.GiveAsync(player, item, 2, pocket: NoscorePocketType.Main);
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                return (client, await PetOfAsync(client), player);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        private static Task UseOnAsync(TestClient owner, long pet) => owner.SendAsync(new UseItemPacket
        {
            VisualType = VisualType.Npc, VisualId = pet, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
        });

        private static async Task<Mate> StoredPetAsync(long characterId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<Mate>().AsNoTracking().SingleAsync(m => m.CharacterId == characterId);
        }

        [TestMethod]
        public async Task PremiumPetFoodFillsLoyaltyWithoutRaisingTheLevel()
        {
            var (fay, pet, player) = await OwnerFeedingAsync(WorldData.PremiumPetFood, loyalty: 100);
            await using (fay)
            {
                var fed = fay.Mark();

                await UseOnAsync(fay, pet);

                await fay.ExpectSinceAsync<SayiPacket>(fed, p => p.Message == Game18NConstString.PetEatenEverything, "the pet's meal");
                await fay.ExpectSinceAsync<IvnPacket>(fed, p => p.Type == PocketType.Main
                    && p.IvnSubPackets?.Single() is { Slot: 0, VNum: WorldData.PremiumPetFood, RareAmount: 1 }, "one food eaten");
            }

            await using var back = await Harness.ComeBackAsync(player);
            var stored = await StoredPetAsync(player.CharacterId);
            Assert.AreEqual(MaxLoyalty, stored.Loyalty, "loyalty filled");
            Assert.AreEqual(1, stored.Level, "the level unchanged");
        }

        [TestMethod]
        [SilentRequest("u_i", "the pet's loyalty bar is full")]
        public async Task PremiumPetFoodIsRefusedWhenLoyaltyIsFull()
        {
            var (fay, pet, _) = await OwnerFeedingAsync(WorldData.PremiumPetFood, loyalty: MaxLoyalty);
            await using var _ = fay;
            var fed = fay.Mark();

            await UseOnAsync(fay, pet);

            Assert.IsTrue(await fay.NoneSinceAsync<IvnPacket>(fed, p => p.Type == PocketType.Main, TimeSpan.FromSeconds(1)), "the food stays in the bag");
            Assert.IsFalse(fay.Since<SayiPacket>(fed).Any(p => p.Message == Game18NConstString.PetEatenEverything), "the pet eats nothing");
        }

        [TestMethod]
        public async Task TheSummoningBookRemoverTakesTheEffectAwayOnce()
        {
            var (fay, pet, player) = await OwnerFeedingAsync(WorldData.SummoningBookRemover);
            await using (fay)
            {
                var removed = fay.Mark();
                await UseOnAsync(fay, pet);

                PacketAssert.AreEqual(new MsgiPacket
                {
                    Type = MessageType.Default, Message = Game18NConstString.RemovedNosMateSummoningBookEffect, ArgumentType = 8,
                    Game18NArguments = { WorldData.PetVNum }
                }, await fay.ExpectSinceAsync<MsgiPacket>(removed, p => p.Message == Game18NConstString.RemovedNosMateSummoningBookEffect,
                    "the effect removed"));
                await fay.ExpectSinceAsync<IvnPacket>(removed, p => p.Type == PocketType.Main
                    && p.IvnSubPackets?.Single() is { Slot: 0, VNum: WorldData.SummoningBookRemover, RareAmount: 1 }, "one remover used");

                var again = fay.Mark();
                await UseOnAsync(fay, pet);

                await fay.ExpectSinceAsync<MsgiPacket>(again, p => p.Message == Game18NConstString.NosMateWithoutSummoningBookEffect,
                    "the pet has no effect left");
                Assert.IsTrue(await fay.NoneSinceAsync<IvnPacket>(again, p => p.Type == PocketType.Main, TimeSpan.FromSeconds(1)),
                    "the second remover stays in the bag");
            }

            await using var back = await Harness.ComeBackAsync(player);
            Assert.IsFalse((await StoredPetAsync(player.CharacterId)).IsSummonable, "the effect stays removed");
        }

        [TestMethod]
        public async Task GourmetPetFoodIsEatenBeforeThePetLevelsUp()
        {
            var (fay, pet, player) = await OwnerFeedingAsync(WorldData.GourmetPetFood, ownerLevel: 30, petLevel: 24);
            await using (fay)
            {
                var fed = fay.Mark();

                await UseOnAsync(fay, pet);

                await fay.ExpectSinceAsync<IvnPacket>(fed, p => p.Type == PocketType.Main
                    && p.IvnSubPackets?.Single() is { Slot: 0, VNum: WorldData.GourmetPetFood, RareAmount: 1 }, "one food eaten");
                var liked = await fay.ExpectSinceAsync<SayiPacket>(fed, p => p.Message == Game18NConstString.YourPetLikeItALot, "the pet liked it");
                Assert.AreEqual(SayColorType.Yellow, liked.Type);
                var effects = fay.Since<EffectPacket>(fed).Where(e => e.VisualEntityId == pet).Select(e => e.Id).ToList();
                CollectionAssert.AreEqual(new[] { 5, 5002, 6, 198 }, effects, "eaten, then levelled up");
            }

            await using var back = await Harness.ComeBackAsync(player);
            Assert.AreEqual(25, (await StoredPetAsync(player.CharacterId)).Level);
        }

        [TestMethod]
        public async Task GourmetPetFoodIsRefusedFiveLevelsUnderTheOwner()
        {
            var (fay, pet, _) = await OwnerFeedingAsync(WorldData.GourmetPetFood, ownerLevel: 30, petLevel: 25);
            await using var _ = fay;
            var fed = fay.Mark();

            await UseOnAsync(fay, pet);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CannotRaiseMoreWithFood },
                await fay.ExpectSinceAsync<MsgiPacket>(fed, p => p.Message == Game18NConstString.CannotRaiseMoreWithFood, "the refusal"));
            Assert.IsTrue(await fay.NoneSinceAsync<IvnPacket>(fed, p => p.Type == PocketType.Main, TimeSpan.FromSeconds(1)), "the food stays in the bag");
        }
    }
}
