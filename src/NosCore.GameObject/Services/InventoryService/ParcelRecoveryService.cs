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
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ParcelRecoveryService(IMailHub mailHub, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
        IDao<EquipmentOptionDto, Guid> equipmentOptionDao, ILogger<ParcelRecoveryService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IParcelRecoveryService, ISingletonService
    {
        private readonly ConcurrentDictionary<Guid, HeldParcel> _held = new();
        private readonly SemaphoreSlim _retrying = new(1, 1);

        public IReadOnlyCollection<HeldParcel> Held => _held.Values.ToList();

        public void Hold(HeldParcel parcel) => _held[parcel.Parcel.Id] = parcel;

        public async Task RetryAsync()
        {
            await _retrying.WaitAsync();
            try
            {
                foreach (var held in _held.Values.ToList())
                {
                    await RetryAsync(held);
                }
            }
            finally
            {
                _retrying.Release();
            }
        }

        private async Task RetryAsync(HeldParcel held)
        {
            var parcel = held.Parcel;
            var options = held.Options;
            try
            {
                options ??= await LoadOptionsAsync(held.OptionsOf, parcel);
                if (!await StoreAsync(parcel, options))
                {
                    _held[parcel.Id] = held with { Options = options };
                    return;
                }
            }
            catch (Exception e)
            {
                _held[parcel.Id] = held with { Options = options };
                logger.LogWarning(e, logLanguage[LogLanguageKey.PARCEL_STILL_NOT_STORED], parcel.ItemVNum, parcel.Amount,
                    held.CharacterId, parcel.Id);
                return;
            }

            _held.TryRemove(parcel.Id, out _);
            Exception? failure = null;
            try
            {
                if (held.Mail != null && await mailHub.SendMailAsync(held.Mail))
                {
                    logger.LogInformation(logLanguage[LogLanguageKey.PARCEL_RECOVERED], parcel.ItemVNum, parcel.Amount,
                        held.CharacterId, parcel.Id);
                    return;
                }
            }
            catch (Exception e)
            {
                failure = e;
            }

            // A refused mail removes its attachment, so the copy is written again; it is then kept unsent.
            try
            {
                if (failure != null || held.Mail == null || await StoreAsync(parcel, options))
                {
                    logger.LogError(failure, logLanguage[LogLanguageKey.PARCEL_RETURN_FAILED], parcel.ItemVNum,
                        parcel.Amount, parcel.Rare, parcel.Upgrade, held.CharacterId, parcel.Id);
                    return;
                }
            }
            catch (Exception)
            {
                // Held again below, as a copy that is no longer written.
            }

            _held[parcel.Id] = held with { Options = options, Mail = null };
        }

        private async Task<List<EquipmentOptionDto>> LoadOptionsAsync(Guid optionsOf, IItemInstance parcel) =>
            parcel is WearableInstance wearable
                ? wearable.EquipmentOptions = (await equipmentOptionDao.Where(o => o.WearableInstanceId == optionsOf).ToListAsync())
                    .Select(o => o.CopyFor(parcel.Id)).ToList()
                : [];

        private async Task<bool> StoreAsync(IItemInstance parcel, List<EquipmentOptionDto> options) =>
            await itemInstanceDao.TryInsertOrUpdateAsync(parcel) != null
            && (options.Count == 0 || await equipmentOptionDao.TryInsertOrUpdateAsync(options));
    }
}
