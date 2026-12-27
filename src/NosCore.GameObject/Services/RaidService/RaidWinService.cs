//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.RaidService
{
    // The count starts again at midnight.
    public class RaidWinService(IClock clock) : IRaidWinService
    {
        private const byte ItemName = 2;
        private const byte RaidByBoss = 8;
        private const byte RaidByText = 16;

        public byte WinsLeft(PlayerComponentBundle player, short raidId, byte perDay) =>
            (byte)Math.Max(0, perDay - WinsToday(player, raidId));

        public byte CountWin(PlayerComponentBundle player, short raidId, byte perDay)
        {
            var wins = (byte)(WinsToday(player, raidId) + 1);
            player.RaidWins = (player.RaidWins ?? ImmutableDictionary<short, RaidWins>.Empty)
                .SetItem(raidId, new RaidWins(clock.GetCurrentInstant(), wins));
            return WinsLeft(player, raidId, perDay);
        }

        public async Task<bool> RefuseSpentMembersAsync(IReadOnlyCollection<ClientSession> members, ScriptedInstanceDefinition definition)
        {
            if (definition.WinsPerDay == 0)
            {
                return false;
            }

            var refused = false;
            await members.ForEachPlayerAsync(async (_, player) =>
            {
                if (WinsLeft(player, definition.Id, definition.WinsPerDay) == 0)
                {
                    refused = true;
                    await SendLimitLineAsync(player, Game18NConstString.RaidEntriesLimitReached, definition, 0);
                    if (definition.WinsResetItem is { } ticket)
                    {
                        await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow,
                            Game18NConstString.UseItemToJoinRaid, ItemName, ticket));
                    }
                }
            });

            return refused;
        }

        public async Task TellWinsLeftAsync(PlayerComponentBundle member, ScriptedInstanceDefinition definition, SayColorType color)
        {
            if (definition is { WinsPerDay: > 0 })
            {
                await SendWinsLeftAsync(member, definition, WinsLeft(member, definition.Id, definition.WinsPerDay), color);
            }
        }

        public async Task<bool> ResetWinsAsync(PlayerComponentBundle player, IEnumerable<ScriptedInstanceDefinition> raids)
        {
            var used = raids.Where(raid => WinsToday(player, raid.Id) > 0).ToList();
            foreach (var raid in used)
            {
                player.RaidWins = player.RaidWins?.SetItem(raid.Id, new RaidWins(clock.GetCurrentInstant(), 0));
                await SendLimitLineAsync(player, Game18NConstString.RaidEntriesLimitReset, raid, raid.WinsPerDay);
            }

            return used.Count > 0;
        }

        public async Task CountWinAsync(ClientSession winner, ScriptedInstanceDefinition definition)
        {
            if (definition is { WinsPerDay: > 0 })
            {
                await SendWinsLeftAsync(winner.Character, definition,
                    CountWin(winner.Character, definition.Id, definition.WinsPerDay), SayColorType.Yellow);
            }
        }

        private static Task SendWinsLeftAsync(PlayerComponentBundle member, ScriptedInstanceDefinition definition, byte left,
            SayColorType color) =>
            SendLimitLineAsync(member, Game18NConstString.DailyEntriesLimitInfo, definition, left, color);

        private static Task SendLimitLineAsync(PlayerComponentBundle member, Game18NConstString line,
            ScriptedInstanceDefinition definition, byte left, SayColorType color = SayColorType.Yellow) => definition switch
            {
                { RaidName: { } name } => member.SendPacketAsync(member.GenerateSayi(color, line, RaidByText, (short)name, left)),
                { BossVNum: { } boss } => member.SendPacketAsync(member.GenerateSayi(color, line, RaidByBoss, boss, left)),
                _ => Task.CompletedTask
            };

        private byte WinsToday(PlayerComponentBundle player, short raidId) =>
            player.RaidWins?.GetValueOrDefault(raidId) is { } wins
            && ServerCalendar.Local.IsSameDay(wins.LastWonAt, clock.GetCurrentInstant()) ? wins.Count : (byte)0;
    }
}
