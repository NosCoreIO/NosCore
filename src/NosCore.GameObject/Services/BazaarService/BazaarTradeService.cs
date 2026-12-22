//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SaveService;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    public enum BazaarTradeState
    {
        Unreachable,
        Refused,
        NotApplied,
        NotSaved,
        Settled
    }

    public interface IBazaarTradeService
    {
        // Reserves the operation on the master, applies the answer on this channel, saves the character with
        // the operation recorded, then settles it; any step that fails compensates on the master instead.
        // apply returns how to undo what it applied, or null when it could not apply it.
        Task<(BazaarTradeState State, T? Answer)> TradeAsync<T>(ClientSession session, LogLanguageKey failure,
            Func<Guid, Task<T>> request, Func<T, bool> accepted, Func<T, Task<Func<Task>?>> apply);

        // Takes back an item placed by a trade that could not be saved.
        Task TakeBackAsync(ClientSession session, IReadOnlyCollection<PlacedStack> placed, IItemInstance item);
    }

    // The channel side of a trade: reserve on the master, compensate when the master cannot be
    // reached or the channel cannot apply the answer, otherwise apply and settle.
    public class BazaarTradeService(IBazaarHub bazaarHub, IDao<IItemInstanceDto?, Guid> itemInstanceDao, ISaveService saveService,
            ILogger<BazaarTradeService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IBazaarTradeService
    {
        public async Task<(BazaarTradeState State, T? Answer)> TradeAsync<T>(ClientSession session, LogLanguageKey failure,
            Func<Guid, Task<T>> request, Func<T, bool> accepted, Func<T, Task<Func<Task>?>> apply)
        {
            var operationId = Guid.NewGuid();
            T answer;
            try
            {
                answer = await BazaarHubOperations.RequestAsync(() => request(operationId));
            }
            catch (MasterUnreachableException e)
            {
                logger.LogError(e, logLanguage[failure]);
                await bazaarHub.CompensateAsync(operationId, logger, logLanguage);
                return (BazaarTradeState.Unreachable, default);
            }

            if (!accepted(answer))
            {
                return (BazaarTradeState.Refused, answer);
            }

            if (await apply(answer) is not { } undo)
            {
                await bazaarHub.CompensateAsync(operationId, logger, logLanguage);
                return (BazaarTradeState.NotApplied, answer);
            }

            // Settled with a character the database still holds as before, the master's side would outlive
            // a channel that stops before its next save. Any save from here on records the operation with the
            // character, which is how the master settles it should this channel stop before it does.
            var character = session.Character;
            character.AppliedBazaarOperations = (character.AppliedBazaarOperations ?? []).Add(operationId);
            var saved = await saveService.SaveAsync(session);
            character.AppliedBazaarOperations = character.AppliedBazaarOperations?.Remove(operationId);
            if (!saved)
            {
                await undo();
                await bazaarHub.CompensateAsync(operationId, logger, logLanguage);
                return (BazaarTradeState.NotSaved, answer);
            }

            await bazaarHub.SettleAsync(operationId, logger, logLanguage);
            return (BazaarTradeState.Settled, answer);
        }

        // Runs right after the placement, under the same packet lock, so nothing can have used it since.
        public async Task TakeBackAsync(ClientSession session, IReadOnlyCollection<PlacedStack> placed, IItemInstance item)
        {
            if (session.Character.Inventory.TryUndoPlacement(placed))
            {
                await BazaarHubOperations.DropAsync(itemInstanceDao, item);
            }
        }
    }
}
