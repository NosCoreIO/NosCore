//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class ArenaScoreExtensions
    {
        // The client labels the three rows "All battle records", "Battle Record in Arena" and, for a
        // group, "Battle Record in Party".
        public static AscrPacket GenerateAscr(this PlayerComponentBundle player, AscrPacketType type, int teamKills, int teamDeaths) => new()
        {
            CurrentKill = player.PvpKills,
            CurrentDie = player.PvpDeaths,
            CurrentTc = player.PvpKillStreak,
            ArenaKill = player.ArenaStayKills,
            ArenaDie = player.ArenaStayDeaths,
            ArenaTc = player.ArenaStayKillStreak,
            KillGroup = teamKills,
            DieGroup = teamDeaths,
            Type = type
        };

        public static void CountPvpKill(this PlayerComponentBundle killer, bool inArena) =>
            killer.Update((ref Components.ArenaScoreComponent score) => score = score with
            {
                PvpKills = score.PvpKills + 1,
                PvpKillStreak = score.PvpKillStreak + 1,
                ArenaStayKills = score.ArenaStayKills + (inArena ? 1 : 0),
                ArenaStayKillStreak = inArena ? score.ArenaStayKillStreak + 1 : score.ArenaStayKillStreak
            });

        public static void CountPvpDeath(this PlayerComponentBundle victim, bool inArena) =>
            victim.Update((ref Components.ArenaScoreComponent score) => score = score with
            {
                PvpDeaths = score.PvpDeaths + 1,
                PvpKillStreak = 0,
                ArenaStayDeaths = score.ArenaStayDeaths + (inArena ? 1 : 0),
                ArenaStayKillStreak = inArena ? 0 : score.ArenaStayKillStreak
            });

        public static void StartArenaStay(this PlayerComponentBundle player) =>
            player.Update((ref Components.ArenaScoreComponent score) => score = score with
            {
                ArenaStayKills = 0,
                ArenaStayDeaths = 0,
                ArenaStayKillStreak = 0
            });
    }
}
