//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.InterChannelCommunication.Messages;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MailService
{
    public class ParcelRegistry(IDao<CharacterDto, long> characterDao, IDao<MailDto, long> mailDao, IItemCatalog itemCatalog,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao) : IParcelRegistry
    {
        private static readonly IReadOnlyDictionary<long, MailData> NoMail = ReadOnlyDictionary<long, MailData>.Empty;

        private readonly ConcurrentDictionary<(long CharacterId, bool IsSenderCopy), ConcurrentDictionary<long, MailData>> _parcels = new();

        public async Task LoadAsync()
        {
            var mails = await mailDao.LoadAllAsync();
            var characterIds = mails.Select(s => s.ReceiverId)
                .Union(mails.Select(s => s.SenderId).OfType<long>())
                .ToList();
            var characterNames = (await characterDao.Where(s => characterIds.Contains(s.CharacterId)).ToListAsync())
                .ToDictionary(s => s.CharacterId, s => s.Name);
            var itemInstanceIds = mails.Select(s => s.ItemInstanceId).OfType<Guid>().ToList();
            var itemInstances = (await itemInstanceDao.Where(s => itemInstanceIds.Contains(s.Id)).ToListAsync())
                .OfType<IItemInstanceDto>()
                .ToDictionary(s => s.Id);

            var numbered = new List<MailDto>();
            foreach (var mail in mails.OrderBy(s => s.BoxNumber == null).ThenBy(s => s.MailId))
            {
                var number = mail.BoxNumber;
                var itemInstance = mail.ItemInstanceId is { } itemInstanceId
                    ? itemInstances.GetValueOrDefault(itemInstanceId)
                    : null;
                var item = itemInstance == null ? null : itemCatalog.GetItem(itemInstance.ItemVNum);
                AddMail(mail.IsSenderCopy ? mail.SenderId ?? 0 : mail.ReceiverId, mail.IsSenderCopy,
                    new MailData
                    {
                        ItemInstance = (ItemInstanceDto?)itemInstance,
                        SenderName = mail.SenderId == null ? mail.Title : characterNames.GetValueOrDefault((long)mail.SenderId),
                        ReceiverName = characterNames.GetValueOrDefault(mail.ReceiverId),
                        MailDto = mail,
                        Pocket = item?.Type.ToPocketType() ?? default
                    });
                if (mail.BoxNumber != number)
                {
                    numbered.Add(mail);
                }
            }

            if (numbered.Count > 0)
            {
                _ = await mailDao.TryInsertOrUpdateAsync(numbered);
            }
        }

        // Everyone who logs in is looked up here, so a character without mail gets no box of their own.
        public IReadOnlyDictionary<long, MailData> GetMails(long characterId, bool isSenderCopy) =>
            _parcels.TryGetValue((characterId, isSenderCopy), out var mails) ? mails : NoMail;

        public MailData? GetMail(long characterId, bool isSenderCopy, long mailId) =>
            GetMails(characterId, isSenderCopy).TryGetValue(mailId, out var mail) ? mail : null;

        public MailListing AddMail(long characterId, bool isSenderCopy, MailData mailData)
        {
            var mails = BoxOf(characterId, isSenderCopy);
            lock (mails)
            {
                if (mails.Values.Any(m => m.MailDto.MailId == mailData.MailDto.MailId))
                {
                    return MailListing.AlreadyListed;
                }

                var mailId = mailData.MailDto.BoxNumber is { } number && !mails.ContainsKey(number)
                    ? number
                    : mails.Keys.DefaultIfEmpty(-1).Max() + 1;
                if (mailId > short.MaxValue)
                {
                    return MailListing.BoxFull;
                }

                mailData.MailId = mailId;
                mailData.MailDto.BoxNumber = (short)mailId;
                mails[mailId] = mailData;
                return MailListing.Added;
            }
        }

        public bool RemoveMail(long characterId, bool isSenderCopy, long mailId, out MailData? mailData)
        {
            mailData = null;
            return _parcels.TryGetValue((characterId, isSenderCopy), out var mails) && mails.TryRemove(mailId, out mailData);
        }

        public void UpdateMail(long characterId, bool isSenderCopy, long mailId, MailData mailData) =>
            BoxOf(characterId, isSenderCopy)[mailId] = mailData;

        private ConcurrentDictionary<long, MailData> BoxOf(long characterId, bool isSenderCopy) =>
            _parcels.GetOrAdd((characterId, isSenderCopy), _ => new ConcurrentDictionary<long, MailData>());
    }
}
