//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NodaTime;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class TimedItemExtensions
    {
        private static readonly Duration[] LastHours = [Duration.FromHours(2), Duration.FromHours(1)];

        // Two hours and one hour before a bonus item runs out, asked once every period.
        public static IEnumerable<IPacket> GenerateLastHoursWarnings(this PlayerComponentBundle player, Instant now, Duration period) =>
            from bonus in player.StaticBonusList
            where bonus.ItemVNum != null
            let left = (bonus.DateEnd ?? Instant.MaxValue) - now
            from mark in LastHours
            where left <= mark && left > mark - period
            select player.GenerateSayi(SayColorType.Red, Game18NConstString.RemainingTimeHours, 2,
                bonus.ItemVNum.ToString() ?? "", (int)mark.TotalHours);

        // The whole hours left on each bonus item in use (-1 for a permanent one), then a line with the
        // minutes left on each item buff still running.
        public static IEnumerable<IPacket> GenerateTimedItemReminders(this PlayerComponentBundle player, Instant now)
        {
            var items = player.StaticBonusList
                .Where(s => s.ItemVNum != null && (s.DateEnd == null || s.DateEnd > now))
                .Select(s => new UmiSubPacket
                {
                    ItemVNum = s.ItemVNum ?? 0,
                    Time = s.DateEnd is { } end ? (int)(end - now).TotalHours : -1
                })
                .ToList<UmiSubPacket?>();
            if (items.Count > 0)
            {
                yield return new UmiPacket { Items = items };
            }

            var running = player.BuffState()?.Values
                .Where(b => b.Static && b.ItemVNum != null && b.ExpiresAt > now && b.ExpiresAt != Instant.MaxValue)
                .OrderBy(b => b.StartedAt) ?? Enumerable.Empty<Services.BattleService.Model.BuffInstance>();
            foreach (var buff in running)
            {
                yield return player.GenerateSayi(SayColorType.Red, Game18NConstString.RemainingTimeMinutes, 2,
                    buff.ItemVNum.ToString() ?? "", (int)Math.Ceiling((buff.ExpiresAt - now).TotalMinutes));
            }
        }
    }
}
