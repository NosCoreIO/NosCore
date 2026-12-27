//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Event;
using System.Linq;
using System.Collections.Generic;
using System;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Networking;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class CommandHelpTests
    {
        [TestMethod]
        public void HelpListsTheHeaderThenEachArgumentInOrder() =>
            Assert.AreEqual("$Size Player|Npc|Monster VisualId Size", new SizePacket().Help());

        [TestMethod]
        public void AnOptionalArgumentIsBracketed() =>
            Assert.AreEqual("$Mute Name Minutes [Reason]", new MutePacket().Help());

        [TestMethod]
        public void ANullableArgumentIsBracketed() =>
            Assert.AreEqual("$CreateItem VNum [DesignOrAmount] [Upgrade]", new CreateItemPacket().Help());

        [TestMethod]
        public void AHelpNameReplacesThePropertyName() =>
            Assert.AreEqual("$Teleport TeleportArgument [X] [Y]", new TeleportPacket().Help());

        [TestMethod]
        public void AnEnumArgumentListsItsValues() =>
            Assert.AreEqual("$ChangeClass Adventurer|Swordsman|Archer|Mage|MartialArtist [Name]", new ChangeClassPacket().Help());

        [TestMethod]
        [DynamicData(nameof(CommandsWithRequiredArguments))]
        public void ACommandMissingAnArgumentIsNotValid(CommandPacket command, int missing)
        {
            Assert.IsTrue(Typed(command, 0).IsValid);
            Assert.IsFalse(Typed(command, missing).IsValid);
            command.KeepAliveId = 12;
            Assert.IsTrue(Typed(command, 0).IsValid);
            Assert.IsFalse(Typed(command, missing).IsValid);
        }

        private static IEnumerable<object[]> CommandsWithRequiredArguments =>
        [
            [new BanPacket { Name = "Alice", Days = 0 }, 1],
            [new BanPacket { Name = "Alice", Days = 0 }, 2],
            [new EventPacket { EventType = EventType.InstantCombat }, 1],
            [new ChangeClassPacket { ClassType = CharacterClassType.Adventurer }, 1],
            [new SetMaintenancePacket { IsGlobal = true, MaintenanceMode = true, DelayInSeconds = 5 }, 2],
            [new SetBankGoldPacket { BankGold = 0 }, 1],
            [new ShoutPacket { Message = "Boss" }, 1],
            [new ShoutHerePacket { Message = "Boss" }, 1],
        ];

        [TestMethod]
        [DynamicData(nameof(CommandsWithAValueOutOfRange))]
        public void ACommandWithAValueOutOfRangeIsNotValid(CommandPacket command) => Assert.IsFalse(Typed(command, 0).IsValid);

        private static IEnumerable<object[]> CommandsWithAValueOutOfRange =>
        [
            [new SetHairStylePacket { Style = (byte)HairStyleType.HairStyleC }],
            [new SetHairColorPacket { Color = (HairColorType)250 }],
            [new GiftPacket { VNum = 1012, Amount = 0 }],
            [new MateCommandPacket { VNum = 1, Level = 0 }],
        ];

        [TestMethod]
        [DynamicData(nameof(CompleteCommands))]
        public void ACommandWithItsArgumentsIsValid(CommandPacket command) => Assert.IsTrue(Typed(command, 0).IsValid);

        private static IEnumerable<object[]> CompleteCommands =>
        [
            [new BanPacket { Name = "Alice", Days = 3, Reason = "two words" }],
            [new PositionPacket()],
            [new SetGoldCommandPacket { Gold = 0 }],
            [new SetHeroLevelCommandPacket { Level = 0 }],
        ];

        // The command as it arrives when the last words were not typed.
        private static IPacket Typed(CommandPacket command, int missing)
        {
            var words = PacketTypes.WorldSerializer().Serialize(command).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return PacketTypes.WorldDeserializer().Deserialize(string.Join(' ', words.SkipLast(missing)));
        }

        [TestMethod]
        [DataRow("$Ban", AuthorityType.Moderator, "$Ban Name Days(0 = for good) [Reason]")]
        [DataRow("$gold", AuthorityType.GameMaster, "$SetGold Gold [Name]")]
        [DataRow("$SetGold", AuthorityType.Moderator, null)]
        [DataRow("$Nothing", AuthorityType.Moderator, "$Help")]
        [DataRow("$Nothing", AuthorityType.User, null)]
        [DataRow("$Ban", AuthorityType.User, null)]
        public void OnlyWhoMayUseACommandIsShownItsArguments(string header, AuthorityType authority, string? help) =>
            Assert.AreEqual(help, CommandCatalog.HelpFor(header, authority));

        [TestMethod]
        public void HelpUsesTheCommandHeader() =>
            Assert.AreEqual("$SetGold Gold [Name]", new SetGoldCommandPacket().Help());

        [TestMethod]
        public void ACommandWithoutArgumentsShowsItsHeaderOnly() =>
            Assert.AreEqual("$Position", new PositionPacket().Help());
    }
}
