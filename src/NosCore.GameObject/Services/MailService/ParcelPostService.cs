//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.MailService
{
    public class ParcelPostService(IMailHub mailHub, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
        IDao<EquipmentOptionDto, Guid> equipmentOptionDao, IDao<MailDto, long> mailDao, IDaoTransactionScope transactionScope,
        ISessionRegistry sessionRegistry, ISaveService saveService, IClock clock, ILogger<ParcelPostService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IParcelPostService, ISingletonService
    {
        private static readonly JsonSerializerOptions DetailJson =
            new JsonSerializerOptions().ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);

        private readonly ConcurrentDictionary<Guid, HeldParcel> _held = new();
        private readonly SemaphoreSlim _retrying = new(1, 1);

        public IReadOnlyCollection<HeldParcel> Held => _held.Values.ToList();

        public async Task<int> CountAsync(long characterId) =>
            await MapExecutor.StepAwayAsync(() =>
                mailDao.Where(m => m.ReceiverId == characterId && !m.IsSenderCopy && m.ItemInstanceId != null).CountAsync())
            + _held.Values.Count(h => h.CharacterId == characterId && h.StoredMailId == null && !h.EndedWithoutSave);

        // The parcel carries a stored copy of the item itself, so its options and what it holds come back with it.
        private HeldParcel Pack(PlayerComponentBundle player, IItemInstance item, short amount, string sender)
        {
            var parcel = (IItemInstance)item.Clone();
            parcel.Id = Guid.NewGuid();
            parcel.Amount = amount;
            if (parcel is IItemWithOptions wearable)
            {
                wearable.EquipmentOptions = (item as IItemWithOptions)?.EquipmentOptions?.Select(o => o.CopyFor(parcel.Id)).ToList();
            }

            return new HeldParcel(player.CharacterId, parcel, item.Id, GiftHelper.GenerateMailRequest(clock, player,
                player.CharacterId, parcel, null, null, null, null, sender, null, null).Mail);
        }

        public async Task<bool> TrySendAsync(PlayerComponentBundle player, IItemInstance item, string sender, Func<Task<bool>> settle)
        {
            var held = await MapExecutor.StepAwayAsync(() => StoreAsync(Pack(player, item, item.Amount, sender),
                store => InATransactionAsync(async () => await store() && await settle())));
            if (held.StoredMailId is not { } mailId)
            {
                return false;
            }

            await ShowAsync(held, mailId);
            return true;
        }

        public Task SendAsync(PlayerComponentBundle player, IItemInstance item, short amount) =>
            SendAsync(player, item, amount, null);

        public Task RefundAsync(PlayerComponentBundle player, IItemInstance item, short amount, ItemPayment? payment = null) =>
            SendAsync(player, item, amount, payment ?? player.Inventory.RecordPayment());

        private async Task SendAsync(PlayerComponentBundle player, IItemInstance item, short amount, ItemPayment? payment)
        {
            var held = Pack(player, item, amount, MailSenders.Game);
            var owner = player.Sender as ClientSession;
            var originalSession = owner is { HasAccount: true } ? owner.Account.PlaySessionId : null;
            var waiting = false;
            Exception? failure = null;
            try
            {
                held = await MapExecutor.StepAwayAsync(async () =>
                {
                    if (owner == null)
                    {
                        return await StoreAsync(held, InATransactionAsync);
                    }

                    // A map tick cannot wait for a save. Only a refund depends on the contents of the saved bag.
                    using var writing = MapExecutor.IsInsideAny
                        ? owner.Departure.Save.Parcels.TryAcquire()
                        : await owner.Departure.Save.Parcels.AcquireAsync();
                    if (writing != null && !owner.Departure.Save.Succeeded &&
                        ReferenceEquals(owner, sessionRegistry.GetSessionByCharacterId(held.CharacterId)))
                    {
                        return await StoreAsync(held, store => saveService.SaveAsync(owner, store));
                    }

                    // A newer login cannot prove that the old session paid.
                    waiting = payment is { Saved: false } && !owner.Departure.Save.Succeeded;
                    return waiting ? held : await StoreAsync(held, InATransactionAsync);
                });
            }
            catch (Exception e)
            {
                failure = e;
            }

            if (held.StoredMailId is { } mailId)
            {
                await ShowAsync(held, mailId);
                return;
            }

            // A failed attempt can have rolled the debit back too. Retry it with the original player.
            if (payment is { Saved: false } && owner != null && !owner.Departure.Save.Succeeded)
            {
                held = held with { WaitingForSession = (originalSession, owner.Departure.Save, payment) };
            }

            _held[held.Parcel.Id] = held;
            if (!waiting)
            {
                LogNotStored(held, failure);
            }
        }

        private void LogNotStored(HeldParcel held, Exception? failure, LogLanguageKey reason = LogLanguageKey.PARCEL_NOT_STORED)
        {
            var parcel = held.Parcel;
            logger.LogError(failure, logLanguage[reason], parcel.ItemVNum, parcel.Amount,
                held.CharacterId, JsonSerializer.Serialize(parcel, parcel.GetType().BaseType ?? typeof(object), DetailJson),
                JsonSerializer.Serialize((parcel as IItemWithOptions)?.EquipmentOptions, DetailJson));
        }

        public async Task RetryAsync(bool storageOnly = false)
        {
            var stored = new List<(HeldParcel Parcel, long MailId)>();
            await _retrying.WaitAsync();
            try
            {
                foreach (var held in _held.Values.ToList())
                {
                    if (!storageOnly || held.StoredMailId == null)
                    {
                        await RetryStorageAsync(held, stored);
                    }
                }
            }
            finally
            {
                _retrying.Release();
            }

            // On shutdown the master's missed-mail sweep will pick up the new rows.
            if (storageOnly)
            {
                return;
            }

            foreach (var (held, mailId) in stored)
            {
                if (await ShowAsync(held, mailId))
                {
                    logger.LogInformation(logLanguage[LogLanguageKey.PARCEL_RECOVERED], held.Parcel.ItemVNum, held.Parcel.Amount,
                        held.CharacterId, held.Parcel.Id);
                }
            }
        }

        private async Task RetryStorageAsync(HeldParcel held, List<(HeldParcel Parcel, long MailId)> stored)
        {
            if (held.EndedWithoutSave)
            {
                // Sending it could duplicate items still in the saved bag. Keep the details
                // for the operator and release the place in the box.
                LogNotStored(held, null, LogLanguageKey.PARCEL_SAVE_UNCONFIRMED);
                _held.TryRemove(held.Parcel.Id, out _);
                return;
            }

            var deferred = held.WaitingForSession != null;
            Exception? failure = null;
            try
            {
                if (held.StoredMailId == null)
                {
                    held = await StoreOnRetryAsync(held);
                    if (held.StoredMailId == null && held.WaitingForSession != null)
                    {
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                failure = e;
            }

            if (held.StoredMailId is not { } mailId)
            {
                // Include the item and options when a refund cannot be stored.
                if (deferred)
                {
                    LogNotStored(held, failure);
                    return;
                }

                logger.LogWarning(failure, logLanguage[LogLanguageKey.PARCEL_STILL_NOT_STORED], held.Parcel.ItemVNum,
                    held.Parcel.Amount, held.CharacterId, held.Parcel.Id);
                return;
            }

            _held.TryRemove(held.Parcel.Id, out _);
            stored.Add((held, mailId));
        }

        private async Task<HeldParcel> StoreOnRetryAsync(HeldParcel held)
        {
            var parcel = held with { WaitingForSession = null };
            if (held.WaitingForSession is not { } owner || owner.Save.Succeeded || owner.Payment.Saved)
            {
                return await StoreAsync(parcel, InATransactionAsync);
            }

            // Losing the session does not prove that the spent items were saved.
            if (sessionRegistry.GetSessionByCharacterId(held.CharacterId) is not { HasAccount: true } session
                || session.Account.PlaySessionId != owner.Id || session.Departure.Save != owner.Save)
            {
                return parcel;
            }

            using var packets = session.PacketLock.TryAcquire();
            if (packets == null)
            {
                return held;
            }

            using var writing = owner.Save.Parcels.TryAcquire();
            if (writing == null)
            {
                return held;
            }

            if (owner.Save.Succeeded || owner.Payment.Saved)
            {
                return await StoreAsync(parcel, InATransactionAsync);
            }

            return session.HasPlayerEntity && session.Character.CharacterId == held.CharacterId && !session.IsHandedOver
                ? await StoreAsync(parcel, store => saveService.SaveAsync(session, store))
                : parcel;
        }

        private async Task<bool> InATransactionAsync(Func<Task<bool>> store)
        {
            await using var transaction = transactionScope.Begin();
            if (!await store())
            {
                return false;
            }

            await transaction.CommitAsync();
            return true;
        }

        private async Task<HeldParcel> StoreAsync(HeldParcel held, Func<Func<Task<bool>>, Task<bool>> save)
        {
            if (held.Parcel is IItemWithOptions { EquipmentOptions: null } wearable)
            {
                wearable.EquipmentOptions = (await equipmentOptionDao.Where(o => o.WearableInstanceId == held.OptionsOf).ToListAsync())
                    .Select(o => o.CopyFor(held.Parcel.Id)).ToList();
            }

            long? mailId = null;
            return await save(async () => (mailId = await WriteAsync(held)) != null) ? held with { StoredMailId = mailId } : held;
        }

        private async Task<long?> WriteAsync(HeldParcel held)
        {
            var parcel = held.Parcel;
            // An earlier try whose answer was lost may have been stored all the same.
            if (await mailDao.FirstOrDefaultAsync(m => m.ItemInstanceId == parcel.Id && !m.IsSenderCopy) is { } stored)
            {
                return stored.MailId;
            }

            var options = (parcel as IItemWithOptions)?.EquipmentOptions ?? [];
            if (await itemInstanceDao.TryInsertOrUpdateAsync(parcel) == null
                || options.Count > 0 && !await equipmentOptionDao.TryInsertOrUpdateAsync(options))
            {
                return null;
            }

            // Written from a copy, since storing gives the mail its number and a rollback would not take it back.
            return (await mailDao.TryInsertOrUpdateAsync(GameObjectMapper.ToMailDto(held.Mail)))?.MailId;
        }

        private async Task<bool> ShowAsync(HeldParcel held, long mailId)
        {
            // The mail is safe. A map tick must not wait for the master to list it.
            if (MapExecutor.IsInsideAny && !MapExecutor.CanStepAway)
            {
                _held[held.Parcel.Id] = held;
                return false;
            }

            Exception? failure = null;
            try
            {
                if (await mailHub.ShowStoredMailAsync(mailId))
                {
                    return true;
                }
            }
            catch (Exception e)
            {
                failure = e;
                _held[held.Parcel.Id] = held;
            }

            logger.LogError(failure, logLanguage[LogLanguageKey.PARCEL_RETURN_FAILED], held.Parcel.ItemVNum, held.Parcel.Amount,
                held.Parcel.Rare, held.Parcel.Upgrade, held.CharacterId, held.Parcel.Id);
            return false;
        }
    }
}
