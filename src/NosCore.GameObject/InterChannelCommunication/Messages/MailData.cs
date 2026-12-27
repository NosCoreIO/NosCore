//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.MailService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using System;
using System.Globalization;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    public class MailData : IOrderedMessage
    {
        public string? ReceiverName { get; set; }
        public string? SenderName { get; set; }
        public long MailId { get; set; }
        public MailDto MailDto { get; set; } = new();
        public ItemInstanceDto? ItemInstance { get; set; }
        public PocketType Pocket { get; set; }

        // A parcel in its receiver's box, the one that takes a place there; the sender's copy does not.
        public bool IsReceivedParcel => ItemInstance != null && !MailDto.IsSenderCopy;

        // By id: names change, and are only unique per server.
        public long? OwnerId => MailDto.IsSenderCopy ? MailDto.SenderId : MailDto.ReceiverId;

        public MailBoxType Box => MailDto.IsSenderCopy ? MailBoxType.Sent : MailBoxType.Received;

        public PostPacket GeneratePostMessage(MailBoxType box)
        {
            return new PostPacket
            {
                Type = PostPacketType.Opened,
                PostType = box,
                Id = (short)MailId,
                Unknown = 0,
                PostSubPacket = new PostSubPacket
                {
                    Class = MailDto.SenderCharacterClass ?? CharacterClassType.Adventurer,
                    Gender = MailDto.SenderGender ?? GenderType.Female,
                    MorphId = MailDto.SenderMorphId ?? 0,
                    HairStyle = MailDto.SenderHairStyle ?? HairStyleType.HairStyleA,
                    HairColor = MailDto.SenderHairColor ?? HairColorType.Black,
                    Equipment = new InEquipmentSubPacket
                    {
                        Armor = MailDto.Armor,
                        CostumeHat = MailDto.CostumeHat,
                        CostumeSuit = MailDto.CostumeSuit,
                        Fairy = MailDto.Fairy,
                        Hat = MailDto.Hat,
                        MainWeapon = MailDto.MainWeapon,
                        Mask = MailDto.Mask,
                        SecondaryWeapon = MailDto.SecondaryWeapon,
                        WeaponSkin = MailDto.WeaponSkin,
                        WingSkin = MailDto.WingSkin
                    }
                },
                SenderName = SenderName,
                Title = MailDto.Title,
                Message = MailDto.Message
            };
        }

        public IPacket GeneratePost(MailBoxType box)
        {
            if (ItemInstance != null)
            {
                return new ParcelPacket
                {
                    Type = ParcelPacketType.Listed,
                    Box = box,
                    Id = (short)MailId,
                    ParcelAttachment = new ParcelAttachmentSubPacket
                    {
                        TitleType = MailDto.Title == MailSenders.NosMall ? (byte)1 : (byte)4,
                        Unknown2 = 0,
                        Date = ServerCalendar.Local.At(MailDto.Date).ToString("yyMMddHHmm", new DateTimeFormatInfo()),
                        Title = box == MailBoxType.Sent ? ReceiverName : MailDto.Title,
                        AttachmentVNum = ItemInstance.ItemVNum,
                        AttachmentAmount = ItemInstance.Amount,
                        ItemType = (short)Pocket
                    }
                };
            }

            return new PostPacket
            {
                Type = PostPacketType.Listed,
                PostType = box,
                Id = (short)MailId,
                Unknown = 0,
                IsOpened = MailDto.IsOpened,
                DateTime = ServerCalendar.Local.At(MailDto.Date).ToString("yyMMddHHmm", new DateTimeFormatInfo()),
                SenderName = box == MailBoxType.Sent ? ReceiverName : SenderName,
                Title = MailDto.Title,
                Message = MailDto.Message
            };
        }

        public string Subject => $"mail:{OwnerId}";

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}
