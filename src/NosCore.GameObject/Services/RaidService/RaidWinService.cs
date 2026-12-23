//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.RaidService
{
    // The count starts again at midnight UTC.
    public class RaidWinService(IDao<RaidWinDto, Guid> raidWinDao, IClock clock, ILogger<RaidWinService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IRaidWinService
    {
        private const byte RaidByBoss = 8;
        private const byte RaidByText = 16;

        public async Task<byte> WinsLeftAsync(long characterId, short raidId, byte perDay) =>
            Left(await FindAsync(characterId, raidId), clock.GetCurrentInstant(), perDay);

        public async Task<byte> CountWinAsync(long characterId, short raidId, byte perDay)
        {
            var now = clock.GetCurrentInstant();
            var win = await FindAsync(characterId, raidId);
            var wins = (byte)(WinsOn(win, now) + 1);
            win ??= new RaidWinDto { Id = Guid.NewGuid(), CharacterId = characterId, RaidId = raidId };
            win.LastWonAt = now;
            win.Wins = wins;
            if (await raidWinDao.TryInsertOrUpdateAsync(win) == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.RAID_WIN_NOT_SAVED], characterId, raidId);
            }

            return Left(win, now, perDay);
        }

        public async Task<bool> RefuseSpentMembersAsync(IReadOnlyCollection<ClientSession> members, ScriptedInstanceDefinition definition)
        {
            if (definition.WinsPerDay == 0)
            {
                return false;
            }

            var refused = false;
            foreach (var member in members)
            {
                if (await WinsLeftAsync(member.Character.CharacterId, definition.Id, definition.WinsPerDay) == 0)
                {
                    refused = true;
                    await SendLimitLineAsync(member.Character, Game18NConstString.RaidEntriesLimitReached, definition, 0);
                }
            }

            return refused;
        }

        public async Task TellWinsLeftAsync(PlayerComponentBundle member, ScriptedInstanceDefinition definition)
        {
            if (definition is { WinsPerDay: > 0 })
            {
                await SendWinsLeftAsync(member, definition,
                    await WinsLeftAsync(member.CharacterId, definition.Id, definition.WinsPerDay));
            }
        }

        public async Task CountWinAsync(ClientSession winner, ScriptedInstanceDefinition definition)
        {
            if (definition is { WinsPerDay: > 0 })
            {
                await SendWinsLeftAsync(winner.Character, definition,
                    await CountWinAsync(winner.Character.CharacterId, definition.Id, definition.WinsPerDay));
            }
        }

        private static Task SendWinsLeftAsync(PlayerComponentBundle member, ScriptedInstanceDefinition definition, byte left) =>
            SendLimitLineAsync(member, Game18NConstString.DailyEntriesLimitInfo, definition, left);

        private static Task SendLimitLineAsync(PlayerComponentBundle member, Game18NConstString line,
            ScriptedInstanceDefinition definition, byte left) => definition switch
            {
                { RaidName: { } name } => member.SendPacketAsync(member.GenerateSayi(SayColorType.Yellow, line, RaidByText, (short)name, left)),
                { BossVNum: { } boss } => member.SendPacketAsync(member.GenerateSayi(SayColorType.Yellow, line, RaidByBoss, boss, left)),
                _ => Task.CompletedTask
            };

        private Task<RaidWinDto?> FindAsync(long characterId, short raidId) =>
            raidWinDao.Where(w => w.CharacterId == characterId && w.RaidId == raidId).FirstOrDefaultAsync();

        private static byte WinsOn(RaidWinDto? win, Instant now) =>
            win != null && win.LastWonAt.InUtc().Date == now.InUtc().Date ? win.Wins : (byte)0;

        private static byte Left(RaidWinDto? win, Instant now, byte perDay) =>
            (byte)Math.Max(0, perDay - WinsOn(win, now));
    }
}
