//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class MailDataTests
    {
        [TestMethod]
        public void AnOpenedNoteShowsTheSenderAsTheyLookedWhenTheyWroteIt()
        {
            var mail = new MailData
            {
                MailId = 12,
                SenderName = "writer",
                MailDto = new MailDto
                {
                    Title = "hello", Message = "a long message",
                    SenderCharacterClass = CharacterClassType.Archer, SenderGender = GenderType.Male, SenderMorphId = 3,
                    SenderHairStyle = HairStyleType.HairStyleB, SenderHairColor = HairColorType.Blue,
                    Hat = 1, Armor = 2, MainWeapon = 3, SecondaryWeapon = 4, Mask = 5, Fairy = 6,
                    CostumeSuit = 7, CostumeHat = 8, WeaponSkin = 9, WingSkin = 10
                }
            };

            PacketAssert.AreEqual(new PostPacket
            {
                Type = PostPacketType.Opened,
                PostType = MailBoxType.Received,
                Id = 12,
                Unknown = 0,
                PostSubPacket = new PostSubPacket
                {
                    Class = CharacterClassType.Archer, Gender = GenderType.Male, MorphId = 3,
                    HairStyle = HairStyleType.HairStyleB, HairColor = HairColorType.Blue,
                    Equipment = new InEquipmentSubPacket
                    {
                        Hat = 1, Armor = 2, MainWeapon = 3, SecondaryWeapon = 4, Mask = 5, Fairy = 6,
                        CostumeSuit = 7, CostumeHat = 8, WeaponSkin = 9, WingSkin = 10
                    }
                },
                SenderName = "writer",
                Title = "hello",
                Message = "a long message"
            }, mail.GeneratePostMessage(MailBoxType.Received));
        }

        [TestMethod]
        public void ANoteWithoutASenderLookShowsTheDefaultLook()
        {
            var mail = new MailData { MailDto = new MailDto { Title = "system", Message = "notice" } };

            PacketAssert.AreEqual(new PostSubPacket
            {
                Class = CharacterClassType.Adventurer, Gender = GenderType.Female, MorphId = 0,
                HairStyle = HairStyleType.HairStyleA, HairColor = HairColorType.Black,
                Equipment = new InEquipmentSubPacket()
            }, mail.GeneratePostMessage(MailBoxType.Sent).PostSubPacket.NotNull());
        }

        [TestMethod]
        public void AParcelInTheSentBoxNamesWhoItWasSentTo()
        {
            Assert.AreEqual("receiver", Listed(MailBoxType.Sent).Title);
        }

        [TestMethod]
        public void AReceivedParcelNamesWhoSentIt()
        {
            Assert.AreEqual("writer", Listed(MailBoxType.Received).Title);
        }

        private static ParcelAttachmentSubPacket Listed(MailBoxType box) =>
            ((ParcelPacket)new MailData
            {
                SenderName = "writer", ReceiverName = "receiver", ItemInstance = new ItemInstanceDto { ItemVNum = 1012, Amount = 5 },
                MailDto = new MailDto { Title = "writer", IsSenderCopy = box == MailBoxType.Sent }
            }.GeneratePost(box)).ParcelAttachment.NotNull();
    }
}
