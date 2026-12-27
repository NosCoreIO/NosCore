//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using Json.Patch;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using DeleteMailData = NosCore.GameObject.InterChannelCommunication.Messages.DeleteMailData;
using MailData = NosCore.GameObject.InterChannelCommunication.Messages.MailData;

namespace NosCore.GameObject.Services.MailService
{
    public class MailService(IDao<MailDto, long> mailDao, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
            IPubSubHub pubSubHub, IChannelHub channelHub,
            IItemCatalog itemCatalog, IItemGenerationService itemProvider,
            IParcelRegistry parcelRegistry,
            IDao<CharacterDto, long> characterDto, IClock clock)
        : IMailService
    {
        // Longer than a mail being sent right now takes to get its number.
        private static readonly Duration MissedAfter = Duration.FromMinutes(1);

        private static readonly JsonSerializerOptions MailJson =
            new JsonSerializerOptions().ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);

        public List<MailData> GetMails(long id, long characterId, bool senderCopy)
        {
            var mails = parcelRegistry.GetMails(characterId, false).Values.Concat(parcelRegistry.GetMails(characterId, true).Values);
            if (id == -1)
            {
                return mails.ToList();
            }

            var mail = parcelRegistry.GetMail(characterId, senderCopy, id);
            if (mail != null)
            {
                mails = new[] { mail };
            }
            else
            {
                return new List<MailData>();
            }

            return mails.ToList();
        }

        public async Task<long> StorePrizeAsync(long characterId, short vnum)
        {
            var item = await itemInstanceDao.TryInsertOrUpdateAsync(itemProvider.Create(vnum)).OrThrowAsync();
            var mail = await mailDao.TryInsertOrUpdateAsync(new MailDto
            {
                ReceiverId = characterId,
                ItemInstanceId = item.Id,
                Title = MailSenders.Game,
                Message = string.Empty,
                Date = clock.GetCurrentInstant()
            }).OrThrowAsync();
            return mail.MailId;
        }

        public async Task<bool> ShowStoredMailAsync(long storedMailId)
        {
            var mail = await mailDao.FirstOrDefaultAsync(s => s.MailId == storedMailId);
            if (mail == null)
            {
                return true;
            }

            var receiver = await pubSubHub.GetWorldSubscriberAsync(channelHub, mail.ReceiverId);
            // A master that started since the mail was stored has read it already, without telling the receiver.
            if (parcelRegistry.GetMails(mail.ReceiverId, false).Values.FirstOrDefault(m => m.MailDto.MailId == storedMailId) is { } listed)
            {
                await NotifyAsync(0, receiver, listed);
                return true;
            }

            var receiverName = (await characterDto.FirstOrDefaultAsync(s => s.CharacterId == mail.ReceiverId))?.Name ?? string.Empty;
            var item = mail.ItemInstanceId is { } itemId ? await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == itemId) : null;
            var pocket = (item == null ? null : itemCatalog.GetItem(item.ItemVNum))?.Type.ToPocketType() ?? default;
            var mailData = await GenerateMailDataAsync(mail, pocket, item, receiverName);
            // Two requests can both have found it not listed yet; the one that adds it tells the receiver.
            if (parcelRegistry.AddMail(mail.ReceiverId, false, mailData) is var listing and not MailListing.Added)
            {
                return listing == MailListing.AlreadyListed;
            }

            _ = await mailDao.TryInsertOrUpdateAsync(mailData.MailDto);
            await PublishAsync(mailData, receiver);
            return true;
        }

        public async Task ShowMissedAsync()
        {
            var due = clock.GetCurrentInstant() - MissedAfter;
            var missed = await mailDao.Where(m => m.BoxNumber == null && !m.IsSenderCopy && m.Date <= due)
                .Select(m => m.MailId).ToListAsync();
            foreach (var mailId in missed)
            {
                await ShowStoredMailAsync(mailId);
            }
        }

        public bool StopShowingMail(long id, long characterId, long storedMailId) =>
            parcelRegistry.GetMail(characterId, false, id) is { } mail && mail.MailDto.MailId == storedMailId
            && parcelRegistry.RemoveMail(characterId, false, id, out _);

        public async Task<bool> DeleteMailAsync(long id, long characterId, bool senderCopy)
        {
            var maildata = parcelRegistry.GetMail(characterId, senderCopy, id);
            if (maildata == null || await mailDao.TryDeleteAsync(maildata.MailDto.MailId) == null)
            {
                return false;
            }

            _ = parcelRegistry.RemoveMail(characterId, senderCopy, id, out _);

            if (maildata.ItemInstance != null)
            {
                // With its mail gone the attachment is unreachable.
                _ = await itemInstanceDao.TryDeleteAsync(maildata.ItemInstance.Id);
            }

            var receiver = await pubSubHub.GetWorldSubscriberAsync(channelHub, characterId);

            await NotifyAsync(1, receiver, maildata);
            return true;
        }

        public async Task<MailData?> EditMailAsync(long id, JsonPatch mailData)
        {
            var mail = await mailDao.FirstOrDefaultAsync(s => s.MailId == id);
            if (mail == null)
            {
                return null;
            }

            var result = mailData.Apply(JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(mail, MailJson)).RootElement);
            var edited = JsonSerializer.Deserialize<MailDto>(result.GetRawText(), MailJson);
            if (edited == null)
            {
                return null;
            }

            mail = edited;
            if (await mailDao.TryInsertOrUpdateAsync(mail) == null)
            {
                return null;
            }

            var targetCharacterId = mail.IsSenderCopy && mail.SenderId is { } senderId ? senderId : mail.ReceiverId;
            var savedData = parcelRegistry.GetMails(targetCharacterId, mail.IsSenderCopy)
                    .FirstOrDefault(s => s.Value.MailDto.MailId == id);
            if (savedData.Value?.ReceiverName == null)
            {
                return null;
            }
            var maildata = await GenerateMailDataAsync(mail, savedData.Value.Pocket, savedData.Value.ItemInstance,
                savedData.Value.ReceiverName);
            maildata.MailId = savedData.Value.MailId;
            parcelRegistry.UpdateMail(mail.IsSenderCopy ? mail.SenderId ?? 0 : mail.ReceiverId, mail.IsSenderCopy,
                savedData.Key, maildata);
            return maildata;

        }
        public async Task<bool> SendMailAsync(MailDto mail, short? vNum, short? amount, sbyte? rare, byte? upgrade)
        {
            var mailref = mail;
            var receivdto = await characterDto.FirstOrDefaultAsync(s => s.CharacterId == mailref.ReceiverId);
            if (receivdto == null)
            {
                return false;
            }

            var receiverName = receivdto.Name;
            var it = vNum is { } itemVNum ? itemCatalog.GetItem(itemVNum) : null;
            IItemInstanceDto? itemInstance = null;
            if ((mail?.ItemInstanceId == null) && (vNum != null))
            {
                if (it == null)
                {
                    return false;
                }

                if ((it.ItemType != ItemType.Weapon) && (it.ItemType != ItemType.Armor) &&
                    (it.ItemType != ItemType.Specialist))
                {
                    upgrade = 0;
                }
                else if ((it.ItemType != ItemType.Weapon) && (it.ItemType != ItemType.Armor))
                {
                    rare = 0;
                }

                if ((rare > 8) || (rare < -2))
                {
                    rare = 0;
                }

                if ((upgrade > 10) && (it.ItemType != ItemType.Specialist))
                {
                    upgrade = 0;
                }
                else if ((it.ItemType == ItemType.Specialist) && (upgrade > 15))
                {
                    upgrade = 0;
                }

                if (amount == 0)
                {
                    amount = 1;
                }

                amount = (it.Type == NoscorePocketType.Etc) || (it.Type == NoscorePocketType.Main) ? amount
                    : 1;
                itemInstance = itemProvider.Create((short)vNum, amount ?? 1, rare ?? 0,
                    upgrade ?? 0);

                itemInstance = await itemInstanceDao.TryInsertOrUpdateAsync(itemInstance);
                mailref.ItemInstanceId = itemInstance?.Id;
            }
            else if (mailref.ItemInstanceId is { } attachedId)
            {
                itemInstance = await itemInstanceDao.FirstOrDefaultAsync(s => s.Id == attachedId);
                if (itemInstance == null)
                {
                    return false;
                }

                it = itemCatalog.GetItem(itemInstance.ItemVNum);
            }

            var receiver = await pubSubHub.GetWorldSubscriberAsync(channelHub, mailref.ReceiverId);

            var savedMail = await mailDao.TryInsertOrUpdateAsync(mailref);
            if (savedMail == null)
            {
                return false;
            }

            mailref = savedMail;
            var pocket = it?.Type.ToPocketType() ?? default;
            var mailData = await GenerateMailDataAsync(mailref, pocket, itemInstance, receiverName);
            if (await RegisterAsync(mailref.ReceiverId, mailData) is var listing and not MailListing.Added)
            {
                return listing == MailListing.AlreadyListed;
            }

            await PublishAsync(mailData, receiver);
            return true;
        }

        private async Task PublishAsync(MailData mailData, Subscriber? receiver)
        {
            await NotifyAsync(0, receiver, mailData);

            var mail = mailData.MailDto;
            if (mail.SenderId is not { } senderId)
            {
                return;
            }

            // The receiver's MailData still references its mail and item until the bus serializes it.
            var senderCopy = GameObjectMapper.ToMailDto(mail);
            senderCopy.IsSenderCopy = true;
            senderCopy.MailId = 0;
            senderCopy.BoxNumber = null;
            IItemInstanceDto? savedSenderItem = null;
            if (mailData.ItemInstance is { } itemInstance)
            {
                var senderItem = GameObjectMapper.CopyItemInstance(itemInstance);
                senderItem.Id = Guid.NewGuid();
                savedSenderItem = await itemInstanceDao.TryInsertOrUpdateAsync(senderItem);
            }

            senderCopy.ItemInstanceId = savedSenderItem?.Id;
            var savedCopy = await mailDao.TryInsertOrUpdateAsync(senderCopy);
            if (savedCopy == null)
            {
                return;
            }

            var mailDataCopy = await GenerateMailDataAsync(savedCopy, mailData.Pocket, savedSenderItem, mailData.ReceiverName ?? string.Empty);
            if (await RegisterAsync(senderId, mailDataCopy) == MailListing.Added)
            {
                await NotifyAsync(0, await pubSubHub.GetWorldSubscriberAsync(channelHub, senderId), mailDataCopy);
            }
        }

        private async Task<MailListing> RegisterAsync(long characterId, MailData mailData)
        {
            var listing = parcelRegistry.AddMail(characterId, mailData.MailDto.IsSenderCopy, mailData);
            if (listing == MailListing.Added)
            {
                _ = await mailDao.TryInsertOrUpdateAsync(mailData.MailDto);
            }

            if (listing != MailListing.BoxFull)
            {
                return listing;
            }

            // Undoes a mail nobody can see; whatever is left behind is unreachable.
            _ = await mailDao.TryDeleteAsync(mailData.MailDto.MailId);
            if (mailData.ItemInstance != null)
            {
                _ = await itemInstanceDao.TryDeleteAsync(mailData.ItemInstance.Id);
            }

            return listing;
        }

        private async Task<MailData> GenerateMailDataAsync(MailDto mailref, PocketType pocket, IItemInstanceDto? itemInstance,
            string receiverName)
        {
            var sender = mailref.SenderId != null
                ? (await characterDto.FirstOrDefaultAsync(s => s.CharacterId == mailref.SenderId))?.Name : mailref.Title;
            return new MailData
            {
                ReceiverName = receiverName,
                MailDto = mailref,
                ItemInstance = (ItemInstanceDto?)itemInstance,
                Pocket = pocket,
                SenderName = sender
            };
        }

        private async Task NotifyAsync(byte notifyType, Subscriber? receiver, MailData mailData)
        {
            if (receiver?.ConnectedCharacter is not { } connected)
            {
                return;
            }

            switch (notifyType)
            {
                case 0:
                    await pubSubHub.SendMessageAsync(mailData);
                    break;
                case 1 when mailData.ItemInstance == null:
                    await pubSubHub.SendMessageAsync(new DeleteMailData()
                    {
                        CharacterId = connected.Id,
                        MailId = (short)mailData.MailId,
                        Box = mailData.Box
                    });
                    break;
            }
        }
    }
}
