//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.SaveService
{
    public class SaveService(IDao<CharacterDto, long> characterDao, IDao<AccountDto, long> accountDao,
            IEnumerable<ICharacterPart> parts, IDaoTransactionScope daoTransactionScope,
            ILogger<SaveService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : ISaveService
    {
        private readonly ICharacterPart[] _parts = parts.OrderBy(p => p.Order).ToArray();

        public Task<bool> SaveAsync(ClientSession session) => SaveAsync(session, () => Task.FromResult(true));

        public async Task<bool> SaveAsync(ClientSession session, Func<Task<bool>> alongside)
        {
            var started = Stopwatch.GetTimestamp();
            var saved = await TrySaveAsync(session, alongside);
            NosCoreMetrics.SaveDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            if (!saved)
            {
                NosCoreMetrics.SaveFailures.Add(1);
            }

            return saved;
        }

        private async Task<bool> TrySaveAsync(ClientSession session, Func<Task<bool>> alongside)
        {
            var character = session.Character;
            try
            {
                var account = character.Account;
                account.BankMoney = character.BankGold;
                // Off a base map the saved position stays the last base-map one, so leaving an
                // instance or a miniland after a relog still lands there. A player sent to another
                // channel already holds the destination map and spot.
                if (character.MapInstance is { Kind.IsOpenWorld: true } map
                    && map.Map.MapId == character.MapId)
                {
                    character.MapX = character.PositionX;
                    character.MapY = character.PositionY;
                }
                var characterDto = CharacterMapping.Save(character);
                // A fall in an instance is the instance's to deal with, and leaving it stands the player up;
                // stored dead, they would come back at their save point instead of where they went in.
                if (character.MapInstance is { Kind.IsOpenWorld: false } && characterDto.Hp <= 0)
                {
                    characterDto.Hp = 1;
                    characterDto.Mp = 1;
                }

                // Every write shares this scope's transaction; leaving without the commit rolls the whole save back.
                await using var transaction = daoTransactionScope.Begin();
                if (!await alongside())
                {
                    return false;
                }

                await accountDao.TryInsertOrUpdateAsync(account).OrFailAsync("Account upsert");
                await characterDao.TryInsertOrUpdateAsync(characterDto).OrFailAsync("Character upsert");
                foreach (var part in _parts)
                {
                    await part.SaveAsync(character);
                }

                await transaction.CommitAsync();
                return true;
            }
            catch (CharacterSaveException e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.SAVE_CHARACTER_FAILED], character.CharacterId);
                return false;
            }
            catch (DbException e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.SAVE_CHARACTER_FAILED], character.CharacterId);
                return false;
            }
        }
    }
}
