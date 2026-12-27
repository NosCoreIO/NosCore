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
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using System;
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

        IPacket TeamWindow(Group team);

        // The same members, for a player who clicked the team on the raid board.
        IPacket ListedTeam(Group team);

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

        public Task BroadcastAsync(Group team, IPacket packet) =>
            Members(team).ForEachPlayerAsync((member, _) => member.SendPacketAsync(packet));

        public async Task RefreshAsync(Group team)
        {
            if (Members(team).WherePlayer(m => m.CharacterId == team.LeaderId).FirstOrDefault() is { } leader)
            {
                await leader.SendPacketAsync(Draw(team, members => RaidPackets.TeamMembers(team.Raid, members)));
            }

            await BroadcastAsync(team, TeamWindow(team));
        }

        public IPacket TeamWindow(Group team) =>
            Draw(team, members => RaidPackets.TeamWindow(team.Raid, members, (team.RaidRun?.Host as RaidRunHost)?.Falls));

        public IPacket ListedTeam(Group team) => Draw(team, members => RaidPackets.ListedTeam(team.Raid, members));

        public IEnumerable<IPacket> MemberStats(Group team) =>
            Draw(team, members => RaidPackets.MemberStats(team.Raid, members).ToList());

        private IEnumerable<ClientSession> Others(Group team, long? except) =>
            Members(team).WherePlayer(m => m.CharacterId != except);

        // A member who logs out while their row is read is left out instead of stopping whoever asked for the window,
        // which can be another member on the way out.
        private T Draw<T>(Group team, Func<List<PlayerComponentBundle>, T> draw)
        {
            while (true)
            {
                var members = Members(team).Characters().ToList();
                try
                {
                    return draw(members);
                }
                catch (InvalidOperationException) when (members.Exists(m => m.HasLeft))
                {
                }
            }
        }

        public Task TellAsync(Group team, long? except, Game18NConstString message, string? name) =>
            Others(team, except).ForEachPlayerAsync((member, _) => member.SendPacketAsync(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = message,
                ArgumentType = 1,
                Game18NArguments = new Game18NArguments(1) { name ?? string.Empty }
            }));

        public Task ChatAsync(Group team, long? except, Game18NConstString message, string name) =>
            Others(team, except).ForEachPlayerAsync((member, character) =>
                member.SendPacketAsync(character.GenerateSayi2(SayColorType.Yellow, message, 1, name)));

        public Task TellLeaderAsync(Group team, Game18NConstString message, string name) =>
            Members(team).WherePlayer(m => m.CharacterId == team.LeaderId).ForEachPlayerAsync((leader, character) =>
                leader.SendPacketAsync(character.GenerateSayi2(SayColorType.Yellow, message, 1, name)));

        public async Task AnnounceAsync(Group team, long? except, Game18NConstString message, string name)
        {
            await Others(team, except).ForEachPlayerAsync((member, character) =>
                member.SendPacketAsync(character.GenerateSayi2(SayColorType.Red, message, 1, name)));

            await TellAsync(team, except, message, name);
        }
    }
}
