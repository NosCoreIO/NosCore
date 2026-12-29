//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SaveService
{
    public class SaveService(IDao<CharacterDto, long> characterDao, IDao<AccountDto, long> accountDao,
            IEnumerable<ICharacterPart> parts, IDaoTransactionScope daoTransactionScope,
            ILogger<SaveService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IClock clock)
        : ISaveService, ISingletonService
    {
        // Every save holds a database connection of its own. The periodic save and a shutdown store everyone online
        // at once, which would otherwise take every connection the database allows.
        private const int SavesAtOnce = 16;

        private readonly SemaphoreSlim _slots = new(SavesAtOnce);

        private readonly ICharacterPart[] _parts = parts.OrderBy(p => p.Order).ToArray();

        public Task<bool> SaveAsync(ClientSession session) => SaveAsync(session, () => Task.FromResult(true));

        public Task<bool> SaveWithSurrenderAsync(ClientSession session, CharacterDto fighter) =>
            SaveAsync(() => Task.FromResult(true), fighter, session.Character);

        public Task<bool> SaveAsync(ClientSession session, Func<Task<bool>> alongside) =>
            SaveAsync(alongside, null, session.Character);

        public Task<bool> SaveTogetherAsync(PlayerComponentBundle first, PlayerComponentBundle second) =>
            SaveAsync(() => Task.FromResult(true), null, first, second);

        private async Task<bool> SaveAsync(Func<Task<bool>> alongside, CharacterDto? fighter, params PlayerComponentBundle[] characters)
        {
            var started = Stopwatch.GetTimestamp();
            bool saved;
            await _slots.WaitAsync();
            try
            {
                saved = await TrySaveAsync(characters, alongside, fighter);
            }
            finally
            {
                _slots.Release();
            }

            NosCoreMetrics.SaveDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            if (!saved)
            {
                NosCoreMetrics.SaveFailures.Add(1);
            }

            return saved;
        }

        private async Task<bool> TrySaveAsync(PlayerComponentBundle[] characters, Func<Task<bool>> alongside, CharacterDto? fighter)
        {
            // A partner can have waited for the player's turn until after the hand-over save.
            if (characters.Any(c => c.Sender is ClientSession { IsHandedOver: true }))
            {
                return false;
            }

            var saving = characters[0].CharacterId;
            try
            {
                // Every write shares this scope's transaction; leaving without the commit rolls the whole save back.
                await using var transaction = daoTransactionScope.Begin();
                if (!await alongside())
                {
                    return false;
                }

                List<ItemPayment>? payments = null;
                foreach (var character in characters)
                {
                    saving = character.CharacterId;
                    // Saving the bag covers every debit up to this one, even across several entries.
                    if (await StoreAsync(character, fighter) is { Saved: false } last)
                    {
                        (payments ??= []).Add(last);
                    }
                }

                await transaction.CommitAsync();
                if (payments != null)
                {
                    foreach (var payment in payments)
                    {
                        payment.Confirm();
                    }
                }

                return true;
            }
            catch (AccountTakenOverException e)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.ACCOUNT_TAKEN_OVER], e.AccountId);
                await LetGoAsync(e.CharacterId, characters);
                return false;
            }
            catch (CharacterSaveException e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.SAVE_CHARACTER_FAILED], saving);
                return false;
            }
            catch (DbException e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.SAVE_CHARACTER_FAILED], saving);
                return false;
            }
        }

        // The player plays on in the newer session, so this one ends without saving, as after a hand-over.
        private static async Task LetGoAsync(long characterId, PlayerComponentBundle[] characters)
        {
            if (characters.First(c => c.CharacterId == characterId).Sender is ClientSession session)
            {
                await session.HandOverAsync();
                await session.DisconnectAsync();
            }
        }

        private async Task<ItemPayment?> StoreAsync(PlayerComponentBundle character, CharacterDto? fighter)
        {
            // Read inside the transaction, so the upsert below is refused if another session takes over in between.
            var account = character.Account;
            var stored = await accountDao.FirstOrDefaultAsync(a => a.AccountId == account.AccountId);
            if (stored != null && stored.PlaySessionId != account.PlaySessionId)
            {
                throw new AccountTakenOverException(account.AccountId, character.CharacterId);
            }

            account.BankMoney = character.BankGold;
            character.LastOnlineAt = clock.GetCurrentInstant();
            var characterDto = fighter ?? CharacterMapping.Save(character);
            if (fighter != null)
            {
                fighter.LastOnlineAt = character.LastOnlineAt;
                fighter.TalentSurrender++;
            }

            // Leaving while sealed is leaving dead: the player comes back in their side's citadel.
            if (character.IsSealed)
            {
                characterDto.Hp = 0;
            }

            // A fall in an instance is the instance's to deal with, and leaving it stands the player up;
            // stored dead, they would come back at their save point instead of where they went in.
            if (character.MapInstance is { Kind.IsOpenWorld: false } && characterDto.Hp <= 0)
            {
                characterDto.Hp = 1;
                characterDto.Mp = 1;
            }

            await accountDao.TryInsertOrUpdateAsync(account).OrFailAsync("Account upsert");
            await characterDao.TryInsertOrUpdateAsync(characterDto).OrFailAsync("Character upsert");
            ItemPayment? payment = null;
            foreach (var part in _parts)
            {
                if (part is InventoryPart inventory)
                {
                    payment = await inventory.SaveBagAsync(character);
                }
                else
                {
                    await part.SaveAsync(character);
                }
            }

            return payment;
        }
    }
}
