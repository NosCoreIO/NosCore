//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class CharacterScreenTests
    {
        private const int OwnClock = 1;

        private static CharNewPacket NewCharacter(string name, byte slot = 1) => new()
        {
            Name = name,
            Slot = slot,
            Gender = GenderType.Male,
            HairStyle = HairStyleType.HairStyleA,
            HairColor = HairColorType.DarkPurple,
        };

        [TestMethod]
        public async Task AClientThatNeverStartsTheGameIsSentOff()
        {
            await using var bob = await Harness.ComeBackLoadingAsync(await Harness.AddPlayerAsync("Bob"), OwnClock);
            await using var alice = await Harness.EnterAsync(await Harness.AddPlayerAsync("Alice"), channel: OwnClock);

            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(1));

            Assert.IsTrue(await bob.ClosedWithinAsync(TimeSpan.FromSeconds(10)), "the client that never started is still connected");
            Assert.IsFalse(await alice.ClosedWithinAsync(TimeSpan.FromSeconds(1)), "the player in the world is sent off");
        }

        [TestMethod]
        public async Task ANewCharacterIsListedAndCanEnterTheWorld()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var name = "New" + player.Name;

            await client.SendAsync(NewCharacter(name));

            await client.ExpectAsync<ClistStartPacket>();
            await client.ExpectAsync<ClistPacket>(p => p.Slot == 1 && p.Name == name, "the new character in slot 1");
            await client.ExpectAsync<ClistEndPacket>();

            var entry = await client.EnterWorldAsync(1);
            Assert.IsTrue(entry.OfType<AtPacket>().Any(p => p.CharacterId == client.CharacterId && p.MapId == WorldData.Town),
                "a new character starts in the town");
        }

        [TestMethod]
        [DataRow(HairStyleType.JellyRolls, HairColorType.DarkPurple)]
        [DataRow(HairStyleType.HairStyleA, HairColorType.Black)]
        [SilentRequest("Char_NEW", "the creation screen does not offer this hair")]
        public async Task HairThatIsSoldIsNotGivenOnTheCreationScreen(HairStyleType style, HairColorType color)
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var asked = client.Mark();
            var request = NewCharacter("New" + player.Name);
            request.HairStyle = style;
            request.HairColor = color;

            await client.SendAsync(request);

            Assert.IsTrue(await client.NoneSinceAsync<ClistPacket>(asked, null, TimeSpan.FromSeconds(1)), "no character is created");
        }

        [TestMethod]
        public async Task ACreationThatCannotBeStoredLeavesNothingBehind()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var name = "Half" + player.Name;

            // The character row is written first; this makes the write after it fail for this
            // character only.
            await using (var context = Harness.Database.CreateContext())
            {
                await context.Database.ExecuteSqlRawAsync("""
                    CREATE FUNCTION refuse_half_created() RETURNS trigger AS $$
                    BEGIN
                        IF EXISTS (SELECT 1 FROM "Character" c WHERE c."CharacterId" = NEW."CharacterId" AND c."Name" LIKE 'Half%') THEN
                            RAISE EXCEPTION 'refused by the scenario';
                        END IF;
                        RETURN NEW;
                    END $$ LANGUAGE plpgsql;
                    CREATE TRIGGER refuse_half_created BEFORE INSERT ON "CharacterSkill"
                        FOR EACH ROW EXECUTE FUNCTION refuse_half_created();
                    """);
            }

            try
            {
                await client.SendAsync(NewCharacter(name));

                await client.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.CreationFailed, "the creation-failed notice");
                await using var context = Harness.Database.CreateContext();
                Assert.IsFalse(await context.Set<Character>().AnyAsync(c => c.Name == name), "no character row is left");
            }
            finally
            {
                await using var context = Harness.Database.CreateContext();
                await context.Database.ExecuteSqlRawAsync("""
                    DROP TRIGGER refuse_half_created ON "CharacterSkill";
                    DROP FUNCTION refuse_half_created();
                    """);
            }
        }

        [TestMethod]
        public async Task ANameThatIsTakenIsRefused()
        {
            var taken = await Harness.AddPlayerAsync("Bob");
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var created = client.Mark();

            await client.SendAsync(NewCharacter(taken.Name));

            await client.ExpectAsync<InfoiPacket>();
            Assert.IsTrue(await client.NoneSinceAsync<ClistPacket>(created, p => p.Slot == 1, TimeSpan.FromSeconds(1)));
        }

        [TestMethod]
        public async Task ADeletedCharacterLeavesTheList()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var deleted = client.Mark();

            await client.SendAsync(new CharacterDeletePacket { Slot = player.Slot, Password = WorldData.Password });

            await client.ExpectAsync<ClistStartPacket>();
            await client.ExpectAsync<ClistEndPacket>();
            Assert.IsFalse(client.Since<ClistPacket>(deleted).Any(), "the slot is empty");
        }

        [TestMethod]
        public async Task TheSlotOfADeletedCharacterStaysClosedForSevenDays()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            await client.SendAsync(new CharacterDeletePacket { Slot = player.Slot, Password = WorldData.Password });
            await client.ExpectAsync<ClistEndPacket>();

            await client.SendAsync(NewCharacter("New" + player.Name, player.Slot));

            await client.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.CharacterSlotLockedAfterDeletion);
        }

        private static CharNewJobPacket NewMartialArtist(string name) => new()
        {
            Name = name,
            Slot = 1,
            Gender = GenderType.Female,
            HairStyle = HairStyleType.HairStyleA,
            HairColor = HairColorType.DarkPurple,
            JobClass = 1,
        };

        [TestMethod]
        public async Task ACharacterAtLevelEightyUnlocksAMartialArtist()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.Level = 80);
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var name = "Fist" + player.Name;

            await client.SendAsync(NewMartialArtist(name));

            var created = await client.ExpectAsync<ClistPacket>(p => p.Slot == 1, "the new character in slot 1");
            Assert.AreEqual((name, CharacterClassType.MartialArtist), (created.Name, created.Class));
        }

        [TestMethod]
        public async Task AMartialArtistStartsInItsGearWithItsPunchAndItsCourses()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.Level = 80);
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var name = "Fist" + player.Name;
            await client.SendAsync(NewMartialArtist(name));
            await client.ExpectAsync<ClistPacket>(p => p.Slot == 1, "the new character in slot 1");

            await client.EnterWorldAsync(1);

            var bar = await client.ExpectSinceAsync<SkiPacket>(0, null, "the skill bar");
            Assert.AreEqual((WorldData.MartialArtistPunch, WorldData.MartialArtistKick), (bar.PrimarySkillVnum, bar.SecondarySkillVnum),
                "the martial artist's own basic attacks lead the bar");
            var level = await client.ExpectSinceAsync<LevPacket>(0, null, "the levels");
            Assert.AreEqual(new SkillPointService().GetSkillPoints(CharacterClassType.MartialArtist, level.JobLevel), level.SkillCp,
                "the skills it starts with cost no skill points");
            var bars = await client.ExpectSinceAsync<StatPacket>(0, null, "the health and mana bars");
            Assert.AreEqual((double)new HpService().GetHp(CharacterClassType.MartialArtist, level.Level) + WorldData.CourseBonus, bars.HpMaximum,
                "the health its course adds");
            Assert.AreEqual((double)new MpService().GetMp(CharacterClassType.MartialArtist, level.Level) + WorldData.CourseBonus, bars.MpMaximum,
                "the mana its course adds");
            Assert.AreEqual((bars.HpMaximum, bars.MpMaximum), ((double)bars.Hp, (double)bars.Mp), "both bars full");
            await using var context = Harness.Database.CreateContext();
            var items = await context.Set<InventoryItemInstance>().AsNoTracking().Where(i => i.Character.Name == name)
                .Select(i => new { i.Type, i.ItemInstance.ItemVNum, i.ItemInstance.Rare, i.ItemInstance.Upgrade }).ToListAsync();
            CollectionAssert.AreEquivalent(WorldData.MartialArtistStarterItems.Append(WorldData.MartialArtistStarterPotion).ToList(),
                items.Where(i => i.Type != NoscorePocketType.Wear).Select(i => i.ItemVNum).ToList(), "the starter equipment in the bag");
            CollectionAssert.AreEquivalent(
                new[] { WorldData.MartialArtistFist, WorldData.MartialArtistToken, WorldData.MartialArtistUniform },
                items.Where(i => i is { Type: NoscorePocketType.Wear, Rare: 5, Upgrade: 7 }).Select(i => i.ItemVNum).ToList(),
                "the weapons and the uniform worn at rare 5 and +7");
            var skills = await context.Set<CharacterSkill>().AsNoTracking()
                .Where(s => s.Character.Name == name).Select(s => s.SkillVNum).ToListAsync();
            CollectionAssert.IsSubsetOf(WorldData.MartialArtistCourses, skills, "the best course of each kind");
            var stored = await context.Set<Character>().AsNoTracking().SingleAsync(c => c.Name == name);
            Assert.AreEqual((FactionType.Angel, false), (stored.Faction, stored.QuickGetUp), "on the angels' side, standing up at its own pace");
        }

        [TestMethod]
        [SilentRequest("Char_NEW_JOB", "the character screen does not offer the class yet")]
        public async Task AMartialArtistNeedsACharacterAtLevelEighty()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.Level = 79);
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var asked = client.Mark();

            await client.SendAsync(NewMartialArtist("Fist" + player.Name));

            Assert.IsTrue(await client.NoneSinceAsync<ClistPacket>(asked, null, TimeSpan.FromSeconds(1)), "no character is created");
        }

        [TestMethod]
        public async Task AnAccountHoldsOneMartialArtist()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c =>
            {
                c.Level = 80;
                c.Class = CharacterClassType.MartialArtist;
            });
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var asked = client.Mark();

            await client.SendAsync(NewMartialArtist("Fist" + player.Name));

            await client.ExpectSinceAsync<InfoiPacket>(asked, p => p.Message == Game18NConstString.YouCanOnlyHaveOneMartialArtist, "the one-per-server line");
            Assert.IsTrue(await client.NoneSinceAsync<ClistPacket>(asked, null, TimeSpan.FromSeconds(1)), "no second martial artist is created");
        }

        [TestMethod]
        public async Task ACharacterAskedToChangeItsNameIsRenamed()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.ShouldRename = true);
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var renamed = client.Mark();
            var name = "Re" + player.Name;

            await client.SendAsync(new CharRenamePacket { Slot = player.Slot, Name = name });

            await client.ExpectSinceAsync<SuccessPacket>(renamed, null, "the rename accepted");
            await client.ExpectSinceAsync<ClistPacket>(renamed, p => p.Slot == player.Slot && p.Name == name, "the new name in the list");
            Assert.AreEqual(name, (await Harness.StoredAsync(player.CharacterId)).Name);
        }

        [TestMethod]
        [SilentRequest("Char_REN", "the character screen does not ask for a name")]
        public async Task ACharacterNotAskedToChangeItsNameKeepsIt()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var client = Harness.Client(player);
            await client.ConnectAsync();
            var renamed = client.Mark();

            await client.SendAsync(new CharRenamePacket { Slot = player.Slot, Name = "Re" + player.Name });

            Assert.IsTrue(await client.NoneSinceAsync<SuccessPacket>(renamed, null, TimeSpan.FromSeconds(1)));
            Assert.AreEqual(player.Name, (await Harness.StoredAsync(player.CharacterId)).Name);
        }

        [TestMethod]
        public async Task ARenameToATakenNameIsRefused()
        {
            var taken = await Harness.AddPlayerAsync("Bob");
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.ShouldRename = true);
            await using var client = Harness.Client(player);
            await client.ConnectAsync();

            await client.SendAsync(new CharRenamePacket { Slot = player.Slot, Name = taken.Name });

            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.CharacterNameAlreadyTaken }, await client.ExpectAsync<InfoiPacket>());
            Assert.AreEqual(player.Name, (await Harness.StoredAsync(player.CharacterId)).Name);
        }

        [TestMethod]
        public async Task TheCharacterListShowsWhatEachCharacterWears()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.Hat, Amount = 1 },
                NoscorePocketType.Wear, (short)EquipmentType.Hat);
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.Blade, Amount = 1 },
                NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.Fairy, Amount = 1 },
                NoscorePocketType.Equipment);
            await using var client = Harness.Client(player);

            await client.ConnectAsync();

            var listed = client.Since<ClistPacket>(0).Single(p => p.Slot == player.Slot);
            CollectionAssert.AreEqual(new short?[] { WorldData.Hat, null, WorldData.Blade, null, null, null, null, null, null, null, null },
                listed.Equipments?.ToArray(), "the hat and the blade worn, and not the fairy in the bag");
        }
    }
}
