//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Services.IdService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static NosCore.GameObject.Services.RaidService.RaidPackets;

namespace NosCore.GameObject.Services.RaidService
{
    // The raid board, where a leader lists their team and anyone may join a listed team.
    public interface IRaidBoardService
    {
        Task ShowAsync(ClientSession session);

        Task ListAsync(ClientSession leader);

        Task UnlistAsync(ClientSession leader);

        Task JoinListedAsync(ClientSession joiner, string leaderName);
    }

    public sealed class RaidBoardService(ISessionRegistry sessionRegistry, IIdService<Group> groupIdService, IRaidTeamService raidTeams)
        : IRaidBoardService
    {
        // The third field of a raid team's call for members, as traces show it for a normal and a hardcore raid.
        private const byte RaidCall = 11;
        private const byte HardcoreRaidCall = 13;

        public async Task ShowAsync(ClientSession session)
        {
            var team = session.Character.Group;
            var isLeader = team.Raid != null && team.Leader?.VisualId == session.Character.CharacterId;
            var mode = isLeader
                ? team.Listed ? RlPacketType.WantToRegister : RlPacketType.WantToUnregister
                : team.Raid != null ? RlPacketType.MemberAndAlreadyInList : RlPacketType.Normal;
            await session.SendPacketAsync(Board(mode));
        }

        public async Task ListAsync(ClientSession leader)
        {
            var team = leader.Character.Group;
            if (team.Raid == null || team.RaidRun != null || team.Leader?.VisualId != leader.Character.CharacterId)
            {
                return;
            }

            if (team.Listed)
            {
                await MessageAsync(leader, Game18NConstString.AlreadyRegistered2);
                return;
            }

            team.Listed = true;
            await leader.SendPacketAsync(Board(RlPacketType.WantToRegister));
            await leader.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyRegistered2));
            await CallForMembersAsync(leader, team);
        }

        public async Task UnlistAsync(ClientSession leader)
        {
            var team = leader.Character.Group;
            if (team.Raid == null || !team.Listed)
            {
                return;
            }

            if (team.Leader?.VisualId != leader.Character.CharacterId)
            {
                await MessageAsync(leader, Game18NConstString.OnlyLeaderCanDeleteRaid);
                return;
            }

            team.Listed = false;
            await leader.SendPacketAsync(Board(RlPacketType.WantToUnregister));
            await MessageAsync(leader, Game18NConstString.RemovedFromRaidList);
        }

        // A listed team takes anyone who asks from the board, without an invitation.
        public async Task JoinListedAsync(ClientSession joiner, string leaderName)
        {
            var leader = sessionRegistry.GetSession(s => s.HasPlayerEntity && s.Character.Name == leaderName);
            if (leader == null)
            {
                await MessageAsync(joiner, Game18NConstString.RaidDoesNotExist);
                return;
            }

            await raidTeams.AdmitAsync(joiner, leader, team => team.Listed);
        }

        // Everyone outside the team is asked once whether to join; yes opens the raid board.
        private async Task CallForMembersAsync(ClientSession leader, Group team)
        {
            if (team.Raid?.Definition?.BossVNum is not { } boss)
            {
                return;
            }

            var call = new Qnamli2Packet
            {
                Type = QnamlType.RaidListing,
                YesPacket = new RlPacket(),
                Question = Game18NConstString.PlayerSearchingMembersForRaidX,
                ArgumentType = team.IsHardcore ? HardcoreRaidCall : RaidCall,
                Game18NArguments = { boss, leader.Character.Name },
            };
            var outsiders = sessionRegistry.GetSessions(s => s.TryGetCharacter(out var character) && character.Group != team).ToList();
            foreach (var session in outsiders)
            {
                await session.SendPacketAsync(call);
            }
        }

        private ServerRlPacket Board(RlPacketType mode)
        {
            var teams = new List<ServerRlSubPacket?>();
            foreach (var team in groupIdService.Items.Values.Where(s => s is { Listed: true, Raid: not null, RaidRun: null }))
            {
                if (team.Leader is not { } head
                    || sessionRegistry.GetSessionByCharacterId(head.VisualId) is not { HasPlayerEntity: true } leader)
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
    }
}
