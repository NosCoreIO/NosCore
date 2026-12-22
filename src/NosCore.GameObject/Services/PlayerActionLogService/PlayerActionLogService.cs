//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.Shared.I18N;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.PlayerActionLogService
{
    public sealed class PlayerActionLogService(IDao<PlayerActionLogDto, long> playerActionLogDao, IClock clock,
            ILogger<PlayerActionLogService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IPlayerActionLogService, ISingletonService
    {
        private const int BatchSize = 500;
        private const int CommandMaxLength = 255;

        private readonly ConcurrentQueue<PlayerActionLogDto> _pending = new();
        private readonly SemaphoreSlim _flushing = new(1, 1);

        public void Record(PlayerComponentBundle character, PlayerAction action) =>
            _pending.Enqueue(new PlayerActionLogDto
            {
                CharacterId = character.CharacterId,
                PlayerActionType = action.Type,
                Time = clock.GetCurrentInstant(),
                MapId = character.MapInstance.Map.MapId,
                OtherCharacterId = action.OtherCharacterId,
                ItemVNum = action.ItemVNum,
                ItemInstanceId = action.ItemInstanceId,
                Amount = action.Amount,
                Gold = action.Gold,
                Command = action.Command is { Length: > CommandMaxLength } command
                    ? command[..CommandMaxLength]
                    : action.Command,
                UpgradeKind = action.UpgradeKind,
                Warehouse = action.Warehouse
            });

        public async Task FlushAsync()
        {
            await _flushing.WaitAsync();
            try
            {
                while (!_pending.IsEmpty)
                {
                    var batch = new List<PlayerActionLogDto>(BatchSize);
                    while (batch.Count < BatchSize && _pending.TryDequeue(out var row))
                    {
                        batch.Add(row);
                    }

                    if (!await playerActionLogDao.TryInsertOrUpdateAsync(batch))
                    {
                        logger.LogError(logLanguage[LogLanguageKey.PLAYER_ACTION_LOG_LOST], batch.Count);
                    }
                }
            }
            finally
            {
                _flushing.Release();
            }
        }
    }
}
