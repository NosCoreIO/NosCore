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
        // The daily limit lines name the raid by its boss.
        private const byte RaidByBoss = 8;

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
            if (definition is not { WinsPerDay: > 0, BossVNum: { } boss })
            {
                return false;
            }

            var refused = false;
            foreach (var member in members)
            {
                if (await WinsLeftAsync(member.Character.CharacterId, definition.Id, definition.WinsPerDay) == 0)
                {
                    refused = true;
                    await member.SendPacketAsync(member.Character.GenerateSayi(SayColorType.Yellow,
                        Game18NConstString.RaidEntriesLimitReached, RaidByBoss, boss, 0));
                }
            }

            return refused;
        }

        public async Task TellWinsLeftAsync(ClientSession member, ScriptedInstanceDefinition definition)
        {
            if (definition is { WinsPerDay: > 0 })
            {
                await SendWinsLeftAsync(member, definition,
                    await WinsLeftAsync(member.Character.CharacterId, definition.Id, definition.WinsPerDay));
            }
        }

        public async Task CountWinAsync(ClientSession winner, ScriptedInstanceDefinition definition)
        {
            if (definition is { WinsPerDay: > 0 })
            {
                await SendWinsLeftAsync(winner, definition,
                    await CountWinAsync(winner.Character.CharacterId, definition.Id, definition.WinsPerDay));
            }
        }

        private static Task SendWinsLeftAsync(ClientSession member, ScriptedInstanceDefinition definition, byte left) =>
            definition.BossVNum is { } boss
                ? member.SendPacketAsync(member.Character.GenerateSayi(SayColorType.Red,
                    Game18NConstString.DailyEntriesLimitInfo, RaidByBoss, boss, left))
                : Task.CompletedTask;

        private Task<RaidWinDto?> FindAsync(long characterId, short raidId) =>
            raidWinDao.Where(w => w.CharacterId == characterId && w.RaidId == raidId).FirstOrDefaultAsync();

        private static byte WinsOn(RaidWinDto? win, Instant now) =>
            win != null && win.LastWonAt.InUtc().Date == now.InUtc().Date ? win.Wins : (byte)0;

        private static byte Left(RaidWinDto? win, Instant now, byte perDay) =>
            (byte)Math.Max(0, perDay - WinsOn(win, now));
    }
}
