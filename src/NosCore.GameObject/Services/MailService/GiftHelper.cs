//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.MailService;

public static class GiftHelper
{
    public static MailRequest GenerateMailRequest(IClock clock, PlayerComponentBundle characterEntity, long receiverId,
        IItemInstanceDto? itemInstance,
        short? vnum, short? amount, sbyte? rare,
        byte? upgrade, string? systemSender, string? title, string? text)
    {
        var isSystem = systemSender != null;
        var equipment = isSystem ? null : characterEntity.GetEquipmentSubPacket();
        var mail = new MailDto
        {
            IsOpened = false,
            Date = clock.GetCurrentInstant(),
            ReceiverId = receiverId,
            IsSenderCopy = false,
            ItemInstanceId = itemInstance?.Id,
            Title = systemSender ?? title ?? characterEntity.Name,
            Message = text ?? string.Empty,
            SenderId = isSystem ? null : characterEntity.VisualId,
            SenderCharacterClass = isSystem ? null : characterEntity.Class,
            SenderGender = isSystem ? null : characterEntity.Gender,
            SenderHairColor = isSystem ? null : characterEntity.HairColor,
            SenderHairStyle = isSystem ? null : characterEntity.HairStyle,
            Hat = equipment?.Hat,
            Armor = equipment?.Armor,
            MainWeapon = equipment?.MainWeapon,
            SecondaryWeapon = equipment?.SecondaryWeapon,
            Mask = equipment?.Mask,
            Fairy = equipment?.Fairy,
            CostumeSuit = equipment?.CostumeSuit,
            CostumeHat = equipment?.CostumeHat,
            WeaponSkin = equipment?.WeaponSkin,
            WingSkin = equipment?.WingSkin,
            SenderMorphId = isSystem ? null : characterEntity.Morph == 0 ? (short)-1
                : characterEntity.Morph
        };
        return new MailRequest { Mail = mail, VNum = vnum, Amount = amount, Rare = rare, Upgrade = upgrade };
    }
}
