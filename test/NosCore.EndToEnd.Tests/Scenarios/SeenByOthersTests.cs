//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Alice changes one thing after another. Bob watches all of it, Dave leaves the map each time and comes back, and
    // both must see her alike.
    [TestClass]
    public class SeenByOthersTests
    {
        private const int OwnClock = 1;
        private const byte Tall = 15;
        private const byte UsualSize = 100;

        private static readonly TimeSpan TransformingTime = TimeSpan.FromSeconds(6);
        private static readonly TimeSpan MountingTime = TimeSpan.FromSeconds(4);

        private static async Task<Player> AliceAsync()
        {
            var player = await Harness.AddPlayerAsync("Alice", authority: AuthorityType.GameMaster, configure: c => c.SpPoint = 10_000);
            await Harness.AddFamilyAsync(player);
            return player;
        }

        private static async Task<Onlookers> WatchAsync(TestClient alice, int channel = 0)
        {
            var bob = await Harness.EnterAsync("Bob", x: 82, y: 116, channel: channel);
            var dave = await Harness.EnterAsync(await Harness.AddPlayerAsync("Dave", x: 84, y: 116, authority: AuthorityType.GameMaster), channel);
            return new Onlookers(alice, bob, dave);
        }

        private static SitPacket Sit(VisualType type, params long[] who) => new()
        {
            Amount = (byte)who.Length, Users = who.Select(id => (SitSubPacket?)new SitSubPacket { VisualType = type, VisualId = id }).ToList()
        };

        private static UseItemPacket Use(TestClient user, short slot, PocketType pocket = PocketType.Main, short mode = 0, short? parameter = null) => new()
        {
            VisualType = VisualType.Player, VisualId = user.CharacterId, Type = pocket, Slot = slot, Mode = mode, Parameter = parameter
        };

        private static long[] MatesOf(TestClient owner) => MapView.Of(owner.Received).MatesOf(owner.CharacterId).ToArray();

        [TestMethod]
        public async Task WhatAPlayerWearsAndIsCalledIsSeenAlikeByWhoStandsByAndWhoComesLater()
        {
            var player = await AliceAsync();
            short slot = 0;
            foreach (var vnum in new[] { WorldData.Hat, WorldData.CostumeHat, WorldData.Fairy, WorldData.MiniPet })
            {
                await Harness.GiveAsync(player, new WearableInstance { ItemVNum = vnum, Amount = 1 }, NoscorePocketType.Equipment, slot++);
            }

            await Harness.GiveAsync(player, WorldData.FairyBooster, 1, 0, NoscorePocketType.Main);
            await Harness.GiveAsync(player, WorldData.Title, 1, 1, NoscorePocketType.Main);
            await using var alice = await Harness.EnterAsync(player);
            await using var onlookers = await WatchAsync(alice);
            await onlookers.SeeAsync("a card with a lasting effect", new BuffCommandPacket { CardId = WorldData.WingsCard });
            await onlookers.SeeAsync("a hat", new WearPacket { InventorySlot = 0 });
            await onlookers.SeeAsync("a costume hat", new WearPacket { InventorySlot = 1 });
            await onlookers.SeeAsync("a fairy", new WearPacket { InventorySlot = 2 });
            await onlookers.SeeAsync("a boosted fairy", Use(alice, 0));
            await onlookers.SeeAsync("a mini pet", new WearPacket { InventorySlot = 3 });
            var asked = alice.Mark();
            await alice.SendAsync(Use(alice, 1));
            var question = await alice.ExpectSinceAsync<QnaiPacket>(asked, null, "the add-title question");
            await alice.SendAsync(question.YesPacket ?? throw new AssertFailedException("the question carries no answer"));
            await onlookers.SeeAsync("a title", new TitEqPacket { Mode = TitEqPacketType.ToggleVisibility, TitleId = WorldData.Title });
            await onlookers.SeeAsync("a reputation icon", new SetReputationPacket { Reputation = 5_000_000, Name = player.Name });
            await onlookers.SeeAsync("a hair colour", new SetHairColorPacket { Color = HairColorType.Black });
            await onlookers.SeeAsync("a hair style", new SetHairStylePacket { Style = 1 });
            await onlookers.SeeAsync("a gender", new ChangeGenderPacket());
            await onlookers.SeeAsync("a size", new SizePacket { VisualType = VisualType.Player, VisualId = alice.CharacterId, Size = Tall });
            await onlookers.SeeAsync("the usual size", new SizePacket { VisualType = VisualType.Player, VisualId = alice.CharacterId, Size = UsualSize });
            await onlookers.SeeAsync("a bare head", new RemovePacket { InventorySlot = EquipmentType.CostumeHat, Type = 0 });
            await onlookers.SeeAsync("no fairy", new RemovePacket { InventorySlot = EquipmentType.Fairy, Type = 0 });
            await onlookers.SeeAsync("no mini pet", new RemovePacket { InventorySlot = EquipmentType.MiniPet, Type = 0 });
            await onlookers.SeeAsync("a class", new ChangeClassPacket { ClassType = CharacterClassType.Swordsman, Name = player.Name });
            Assert.IsTrue(onlookers.Shown.ContainsKey($"Effect of card {WorldData.WingsCard}"), "the card's effect, through all of it");
        }

        [TestMethod]
        public async Task APlayersFormAndMatesAreSeenAlikeByWhoStandsByAndWhoComesLater()
        {
            var player = await AliceAsync();
            await Harness.GiveAsync(player, new SpecialistInstance { ItemVNum = WorldData.ChefCard, Amount = 1, SpLevel = 1, Upgrade = 5 },
                NoscorePocketType.Wear, (short)EquipmentType.Sp);
            await Harness.GiveAsync(player, WorldData.MasterchefSkin, 1, pocket: NoscorePocketType.Main);
            await Harness.GiveAsync(player, WorldData.Steed, 1, pocket: NoscorePocketType.Mount);
            await Harness.GivePetAsync(player);
            await Harness.GivePartnerAsync(player, skillRank: SpPartnerRank.F);
            await using var alice = await Harness.EnterAsync(player, OwnClock);
            await using var onlookers = await WatchAsync(alice, OwnClock);
            var mates = MatesOf(alice);
            Assert.HasCount(2, mates);

            await onlookers.SeeAsync("mates sitting down", Sit(VisualType.Npc, mates));
            Assert.IsTrue(mates.All(mate => onlookers.Shown.ContainsKey($"mate {mate} Sitting")), "the mates on the ground");
            await onlookers.SeeAsync("mates standing up", Sit(VisualType.Npc, mates));
            await alice.SendAsync(new PslPacket { Type = PslPacketType.Unwear });
            await alice.HandledAsync();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TransformingTime);
            await onlookers.SeeAsync("a partner's card", new PslPacket { Type = PslPacketType.Wear });
            await alice.SendAsync(new SpTransformPacket { Type = SlPacketType.WearSp });
            await alice.HandledAsync();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TransformingTime);
            await onlookers.SeeAsync("a specialist card", new SpTransformPacket { Type = SlPacketType.WearSpAndTransform });
            Assert.IsTrue(onlookers.Shown.ContainsKey("Morph"), "the specialist's look");
            await onlookers.SeeAsync("a specialist's skin", Use(alice, 0), Use(alice, 0, mode: 1));
            await onlookers.SeeAsync("no specialist card", new SpTransformPacket { Type = SlPacketType.WearSp });
            await alice.SendAsync(Use(alice, 0, PocketType.Mount));
            await alice.HandledAsync();
            await Harness.Stack.AdvanceClockAsync(OwnClock, MountingTime);
            await onlookers.SeeAsync("a mount", Use(alice, 0, PocketType.Mount, mode: 2));
            Assert.IsTrue(onlookers.Shown.ContainsKey("Morph"), "the mount");
            await onlookers.SeeAsync("no mount", Use(alice, 0, PocketType.Mount));
        }

        [TestMethod]
        public async Task HidingRestingFallingAndLeavingAreSeenAlikeByWhoStandsByAndWhoComesLater()
        {
            var player = await AliceAsync();
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.Hat, Amount = 1 }, NoscorePocketType.Wear, (short)EquipmentType.Hat);
            await Harness.GiveAsync(player, WorldData.Seed, 20);
            await Harness.GivePetAsync(player);
            await using var alice = await Harness.EnterAsync(player);
            await using var onlookers = await WatchAsync(alice);
            await onlookers.SeeAsync("a card with a lasting effect", new BuffCommandPacket { CardId = WorldData.WingsCard });
            await onlookers.SeeAsync("a player walking", new WalkPacket { XCoordinate = 80, YCoordinate = 118, CheckSum = 0, Speed = (short)alice.Speed });
            await onlookers.SeeAsync("a player turning", new ClientDirPacket { Direction = 3, VisualType = VisualType.Player, VisualId = alice.CharacterId });
            await onlookers.SeeAsync("a player sitting", Sit(VisualType.Player, alice.CharacterId));
            await onlookers.SeeAsync("a sitting player's icon", new SetReputationPacket { Reputation = 5_000_000, Name = player.Name });
            await onlookers.SeeAsync("a player standing", Sit(VisualType.Player, alice.CharacterId));
            await onlookers.SeeAsync("a hidden player", new InvisibleCommandPacket());
            await onlookers.SeeAsync("a hidden player's icon", new SetReputationPacket { Reputation = 500, Name = player.Name });
            Assert.IsTrue(onlookers.Shown.ContainsKey("Camouflage"), "still hidden");
            await onlookers.SeeAsync("a hidden player's bare head", new RemovePacket { InventorySlot = EquipmentType.Hat, Type = 0 });
            await onlookers.SeeAsync("a revealed player", new InvisibleCommandPacket());

            foreach (var channel in new byte[] { 2, 1 })
            {
                var moving = alice.Mark();
                await alice.SendAsync(new ChangeChannelPacket { ChannelNumber = channel });
                await alice.FollowAsync(await alice.ExpectSinceAsync<MzPacket>(moving, null, "the channel to move to"));
            }

            await onlookers.SeeAsync("a player back from another channel");
            await onlookers.SeeAsync("a player who sits down again", Sit(VisualType.Player, alice.CharacterId));
            var fell = alice.Mark();
            await onlookers.SeeAsync("a fallen player", new KillPacket());
            var choice = await alice.ExpectSinceAsync<DlgiPacket>(fell, null, "the question how to revive", TimeSpan.FromSeconds(20));
            await onlookers.SeeAsync("a player on their feet again", choice.YesPacket ?? throw new AssertFailedException("the question carries no answer"));
        }

        [TestMethod]
        public async Task ShopsAndPartiesAreSeenAlikeByWhoStandsByAndWhoComesLater()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Market, 40, 40, authority: AuthorityType.GameMaster);
            await Harness.GiveAsync(player, WorldData.Seed, 5);
            await using var alice = await Harness.EnterAsync(player);
            await using var onlookers = new Onlookers(alice, await Harness.EnterAsync("Bob", WorldData.Market, 42, 40),
                await Harness.EnterAsync(await Harness.AddPlayerAsync("Dave", WorldData.Market, 44, 40, authority: AuthorityType.GameMaster)),
                WorldData.Market, 44, 40);
            await using var carol = await Harness.EnterAsync(await Harness.AddPlayerAsync("Carol", WorldData.Market, 41, 40, authority: AuthorityType.GameMaster));
            await alice.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = carol.CharacterId });
            await carol.ExpectAsync<Dlgi2Packet>(null, "the invitation");
            await carol.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = alice.CharacterId });
            await carol.HandledAsync();
            await onlookers.SeeAsync("a player in a party");
            Assert.IsTrue(onlookers.Shown.ContainsKey("Party"), "the party");

            // Whoever keeps a shop is answered little else, so the icon comes from Carol.
            var opening = carol.Mark();
            await alice.SendAsync(new MShopPacket
            {
                Type = CreateShopPacketType.Open, Name = "stall",
                ItemList = [new MShopItemSubPacket { Type = PocketType.Etc, Slot = 0, Amount = 5, Price = 30 }]
            });
            await carol.ExpectSinceAsync<RestPacket>(opening, p => p.VisualId == alice.CharacterId, "Alice sitting at her shop");
            await onlookers.CompareAsync("an open shop");
            await carol.SendAsync(new SetReputationPacket { Reputation = 5_000_000, Name = player.Name });
            await carol.HandledAsync();
            await onlookers.CompareAsync("the icon of a player with a shop");
            Assert.IsTrue(onlookers.Shown.ContainsKey("Shop"), "the sign of the shop, still up");
            await onlookers.SeeAsync("a closed shop", new MShopPacket { Type = CreateShopPacketType.Close });
            await carol.SendAsync(new PleavePacket());
            await carol.HandledAsync();
            await onlookers.SeeAsync("a player whose party ended");
        }

        // Bob, who stays, and Dave, who comes back to the map after each change.
        private sealed class Onlookers(TestClient alice, TestClient bob, TestClient dave, short map = WorldData.Town, short x = 84, short y = 116)
            : IAsyncDisposable
        {
            public IReadOnlyDictionary<string, object?> Shown => MapView.Of(bob.Received).Of(alice.CharacterId);

            public async Task SeeAsync(string what, params IPacket[] changes)
            {
                foreach (var change in changes)
                {
                    await alice.SendAsync(change);
                }

                await alice.HandledAsync();
                await CompareAsync(what);
            }

            public async Task CompareAsync(string what)
            {
                await AssertAlikeAsync($"{what}, both standing by");
                await GoAsync(WorldData.Meadow, 80, 21);
                await GoAsync(map, x, y);
                await AssertAlikeAsync($"{what}, seen by one who stood by and one who came later");
            }

            private async Task GoAsync(short to, short toX, short toY)
            {
                var going = dave.Mark();
                await dave.SendAsync(new TeleportPacket { TeleportArgument = to.ToString(), MapX = toX, MapY = toY });
                await dave.ExpectSinceAsync<AtPacket>(going, p => p.CharacterId == dave.CharacterId && p.MapId == to, "Dave on the other map");
            }

            private async Task AssertAlikeAsync(string what)
            {
                await bob.HandledAsync();
                await dave.HandledAsync();
                Assert.AreEqual("", string.Join(Environment.NewLine, await SeenAlikeCheck.DifferencesAsync(bob, dave, alice.CharacterId)), what);
            }

            public async ValueTask DisposeAsync()
            {
                await dave.DisposeAsync();
                await bob.DisposeAsync();
            }
        }
    }
}
