//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.RaidService
{
    public interface IRaidTeamBroadcastService
    {
        // The members still online, in the order they joined.
        IEnumerable<ClientSession> Members(Group team);

        Task BroadcastAsync(Group team, IPacket packet);

        // Redraws the raid team window of every member.
        Task RefreshAsync(Group team);

        IEnumerable<IPacket> MemberStats(Group team);

        Task TellAsync(Group team, long? except, Game18NConstString message, string? name);

        Task ChatAsync(Group team, long? except, Game18NConstString message, string name);

        Task TellLeaderAsync(Group team, Game18NConstString message, string name);

        // In red in the chat as well as in the middle of the screen.
        Task AnnounceAsync(Group team, long? except, Game18NConstString message, string name);
    }

    public sealed class RaidTeamBroadcastService(ISessionRegistry sessionRegistry) : IRaidTeamBroadcastService
    {
        public IEnumerable<ClientSession> Members(Group team) =>
            team.MemberIdsInJoiningOrder
                .Select(sessionRegistry.GetSessionByCharacterId)
                .OfType<ClientSession>()
                .Where(s => s.HasPlayerEntity);

        public async Task BroadcastAsync(Group team, IPacket packet)
        {
            foreach (var member in Members(team))
            {
                await member.SendPacketAsync(packet);
            }
        }

        public async Task RefreshAsync(Group team)
        {
            var sessions = Members(team).ToList();
            var members = sessions.Select(s => s.Character).ToList();
            if (sessions.Find(s => s.Character.CharacterId == team.LeaderId) is { } leader)
            {
                await leader.SendPacketAsync(RaidPackets.TeamMembers(team.Raid, members));
            }

            await BroadcastAsync(team, RaidPackets.TeamWindow(team.Raid, members, (team.RaidRun?.Host as RaidRunHost)?.Falls));
        }

        public IEnumerable<IPacket> MemberStats(Group team) =>
            RaidPackets.MemberStats(team.Raid, Members(team).Select(s => s.Character).ToList());

        public async Task TellAsync(Group team, long? except, Game18NConstString message, string? name)
        {
            foreach (var member in Members(team).Where(s => s.Character.CharacterId != except))
            {
                await member.SendPacketAsync(new Msgi2Packet
                {
                    Type = MessageType.Default,
                    Message = message,
                    ArgumentType = 1,
                    Game18NArguments = new Game18NArguments(1) { name ?? string.Empty }
                });
            }
        }

        public async Task ChatAsync(Group team, long? except, Game18NConstString message, string name)
        {
            foreach (var member in Members(team).Where(s => s.Character.CharacterId != except))
            {
                await member.SendPacketAsync(member.Character.GenerateSayi2(SayColorType.Yellow, message, 1, name));
            }
        }

        public Task TellLeaderAsync(Group team, Game18NConstString message, string name) =>
            Members(team).FirstOrDefault(s => s.Character.CharacterId == team.LeaderId) is { } leader
                ? leader.SendPacketAsync(leader.Character.GenerateSayi2(SayColorType.Yellow, message, 1, name))
                : Task.CompletedTask;

        public async Task AnnounceAsync(Group team, long? except, Game18NConstString message, string name)
        {
            foreach (var member in Members(team).Where(s => s.Character.CharacterId != except))
            {
                await member.SendPacketAsync(member.Character.GenerateSayi2(SayColorType.Red, message, 1, name));
            }

            await TellAsync(team, except, message, name);
        }
    }
}
