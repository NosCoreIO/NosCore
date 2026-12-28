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
        // Keep half the save capacity available for players staying or logging out while the master answers.
        private readonly SemaphoreSlim _moves = new(SavesAtOnce / 2);

        private readonly ICharacterPart[] _parts = parts.OrderBy(p => p.Order).ToArray();

        public Task<bool> SaveAsync(ClientSession session) => SaveAsync(null, null, session.Character);

        public Task<bool> SaveAsync(ClientSession session, Func<Task<bool>> alongside) =>
            SaveAsync(alongside, null, session.Character);

        public async Task<bool> SaveForChannelChangeAsync(ClientSession session, Func<Task<bool>> confirm)
        {
            await _moves.WaitAsync();
            try
            {
                return await SaveAsync(null, confirm, session.Character);
            }
            finally
            {
                _moves.Release();
            }
        }

        public Task<bool> SaveTogetherAsync(PlayerComponentBundle first, PlayerComponentBundle second) =>
            SaveAsync(null, null, first, second);

        private async Task<bool> SaveAsync(Func<Task<bool>>? alongside, Func<Task<bool>>? confirm, params PlayerComponentBundle[] characters)
        {
            var started = Stopwatch.GetTimestamp();
            bool saved;
            await _slots.WaitAsync();
            try
            {
                saved = await TrySaveAsync(characters, alongside, confirm);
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

        private async Task<bool> TrySaveAsync(PlayerComponentBundle[] characters, Func<Task<bool>>? alongside, Func<Task<bool>>? confirm)
        {
            var saving = characters[0].CharacterId;
            try
            {
                // Every write shares this scope's transaction; leaving without the commit rolls the whole save back.
                await using var transaction = daoTransactionScope.Begin();
                if (alongside != null && !await alongside())
                {
                    return false;
                }

                foreach (var character in characters)
                {
                    saving = character.CharacterId;
                    await StoreAsync(character);
                }

                if (confirm != null && !await confirm())
                {
                    return false;
                }

                await transaction.CommitAsync();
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

        private async Task StoreAsync(PlayerComponentBundle character)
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
            var characterDto = CharacterMapping.Save(character);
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
            foreach (var part in _parts)
            {
                await part.SaveAsync(character);
            }
        }
    }
}
