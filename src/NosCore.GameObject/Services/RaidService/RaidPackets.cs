//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Event;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.RaidService
{
    // The raid team's window and HUD, as the client draws them for a raid.
    public static class RaidPackets
    {
        public const byte MemberIds = 0;
        public const byte InTeam = 1;
        public const byte Leader = 2;
        public const byte HudShown = 4;
        public const byte Inside = 5;
        public const long NoLeader = -1;
        // raidfhp and raidfmp keep the number of raid 3, which carries the members' HP and MP in other raids.
        private const byte MemberStatsType = 3;

        public static IEnumerable<IPacket> TeamPackets(ScriptedInstance? raid, long leaderId) =>
        [
            TeamState(raid, Leader, leaderId),
            TeamState(raid, InTeam, 1)
        ];

        public static IEnumerable<IPacket> LeftTeamPackets(ScriptedInstance? raid) =>
        [
            TeamState(raid, InTeam, 0),
            TeamState(raid, Leader, NoLeader)
        ];

        // Zenas sends raidf where the others send raid.
        public static IPacket TeamState(ScriptedInstance? raid, byte type, long? value) =>
            raid?.Definition?.UsesRaidfPackets == true
                ? new RaidfPacket { Type = type, Value = value }
                : new RaidPacket { Type = type, Value = value };

        // Only the leader gets it: the client lets them kick nobody it does not name.
        public static IPacket TeamMembers(ScriptedInstance? raid, IEnumerable<PlayerComponentBundle> members)
        {
            var ids = members.Select(c => (long?)c.CharacterId).ToList();
            return raid?.Definition?.UsesRaidfPackets == true
                ? new RaidfPacket { Type = MemberIds, Values = ids }
                : new RaidPacket { Type = MemberIds, Values = ids };
        }

        public static IPacket HudShownState(ScriptedInstance raid) =>
            raid.Definition?.UsesRaidfPackets == true
                ? new RaidfPacket { Type = HudShown }
                : new RaidPacket { Type = HudShown, Value = null };

        // The team window, with each member's falls in this run.
        public static IPacket TeamWindow(ScriptedInstance? raid, IEnumerable<PlayerComponentBundle> members,
            IReadOnlyDictionary<long, int>? falls)
        {
            var levelMinimum = raid?.EffectiveLevelMinimum ?? 0;
            var levelMaximum = raid?.EffectiveLevelMaximum ?? 0;
            var raidId = raid?.Definition?.Id ?? 0;
            var rows = MemberRows(members, falls);
            return raid?.Definition?.UsesRaidfPackets == true
                ? new RdlstfPacket { LevelMinimum = levelMinimum, LevelMaximum = levelMaximum, RaidId = raidId, Members = rows }
                : new RdlstPacket { LevelMinimum = levelMinimum, LevelMaximum = levelMaximum, RaidId = raidId, Members = rows };
        }

        public static RdlstvPacket ListedTeam(ScriptedInstance? raid, IEnumerable<PlayerComponentBundle> members) => new()
        {
            LevelMinimum = raid?.EffectiveLevelMinimum ?? 0,
            LevelMaximum = raid?.EffectiveLevelMaximum ?? 0,
            RaidId = raid?.Definition?.Id ?? 0,
            Members = MemberRows(members, null)
        };

        private static List<RdlstSubPacket?> MemberRows(IEnumerable<PlayerComponentBundle> members, IReadOnlyDictionary<long, int>? falls) =>
            members.Select(c => (RdlstSubPacket?)new RdlstSubPacket
            {
                Level = c.Level,
                Morph = Morph(c),
                Class = c.Class,
                Deaths = (short)(falls?.GetValueOrDefault(c.CharacterId) ?? 0),
                Name = c.Name,
                Gender = c.Gender,
                CharacterId = c.CharacterId,
                HeroLevel = c.HeroLevel
            }).ToList();

        public static IEnumerable<IPacket> MemberStats(ScriptedInstance? raid, IReadOnlyCollection<PlayerComponentBundle> members)
        {
            if (raid?.Definition?.UsesRaidfPackets != true)
            {
                return
                [
                    new RaidMemberStatsPacket
                    {
                        Members = members.Select(c => (RaidMemberStatSubPacket?)new RaidMemberStatSubPacket
                        {
                            CharacterId = c.CharacterId,
                            HpPercent = Percent(c.Hp, c.MaxHp),
                            MpPercent = Percent(c.Mp, c.MaxMp)
                        }).ToList()
                    }
                ];
            }

            return
            [
                new RaidfhpPacket { Type = MemberStatsType, Members = members.Select(c => Member(c.CharacterId, Percent(c.Hp, c.MaxHp))).ToList() },
                new RaidfmpPacket { Type = MemberStatsType, Members = members.Select(c => Member(c.CharacterId, Percent(c.Mp, c.MaxMp))).ToList() }
            ];

            static RaidfMemberSubPacket? Member(long id, byte percent) => new() { CharacterId = id, Percent = percent };
        }

        public static byte HudValue(ScriptedInstance raid) => raid.Definition?.RaidHudValue ?? 0;

        public static short? Morph(PlayerComponentBundle player) =>
            player.UseSp || player.IsVehicled ? player.Morph : null;

        // The teams still looking for members, as the raid board lists them.
        public static ServerRlPacket RaidBoard(RlPacketType mode, IEnumerable<Group> groups, ISessionRegistry sessionRegistry)
        {
            var teams = new List<ServerRlSubPacket?>();
            foreach (var team in groups.Where(s => s is { Listed: true, Raid: not null, RaidRun: null }))
            {
                if (team.LeaderId is not { } head
                    || sessionRegistry.GetSessionByCharacterId(head) is not { HasPlayerEntity: true } leader)
                {
                    continue;
                }

                teams.Add(new ServerRlSubPacket
                {
                    RaidId = team.Raid?.Definition?.Id ?? 0,
                    LevelMinimum = team.Raid?.EffectiveLevelMinimum ?? 0,
                    LevelMaximum = team.Raid?.EffectiveLevelMaximum ?? 0,
                    LeaderName = leader.Character.Name,
                    LeaderLevel = leader.Character.Level,
                    LeaderMorph = Morph(leader.Character),
                    LeaderClass = leader.Character.Class,
                    LeaderGender = leader.Character.Gender,
                    MemberCount = (short)team.Count,
                    LeaderHeroLevel = leader.Character.HeroLevel
                });
            }

            return new ServerRlPacket { Mode = (byte)mode, Teams = teams };
        }

        public static Task MessageAsync(ClientSession session, Game18NConstString message) =>
            session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));

        private static byte Percent(long value, long maximum) =>
            maximum > 0 ? (byte)Math.Clamp(value * 100 / maximum, 0, 100) : (byte)0;
    }
}
