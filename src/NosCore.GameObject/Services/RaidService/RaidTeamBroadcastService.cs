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
            if (Characters(team).Where(m => m.Character.CharacterId == team.LeaderId).Select(m => m.Session).FirstOrDefault() is { } leader)
            {
                await leader.SendPacketAsync(Draw(team, members => RaidPackets.TeamMembers(team.Raid, members)));
            }

            await BroadcastAsync(team, TeamWindow(team));
        }

        public IPacket TeamWindow(Group team) =>
            Draw(team, members => RaidPackets.TeamWindow(team.Raid, members, (team.RaidRun?.Host as RaidRunHost)?.Falls));

        public IEnumerable<IPacket> MemberStats(Group team) =>
            Draw(team, members => RaidPackets.MemberStats(team.Raid, members).ToList());

        private IEnumerable<(ClientSession Session, PlayerComponentBundle Character)> Characters(Group team)
        {
            foreach (var session in Members(team))
            {
                if (session.TryGetCharacter(out var character))
                {
                    yield return (session, character);
                }
            }
        }

        // A member who logs out while their row is read is left out instead of stopping whoever asked for the window,
        // which can be another member on the way out.
        private T Draw<T>(Group team, Func<List<PlayerComponentBundle>, T> draw)
        {
            while (true)
            {
                var members = Characters(team).Select(m => m.Character).ToList();
                try
                {
                    return draw(members);
                }
                catch (InvalidOperationException) when (members.Exists(m => m.HasLeft))
                {
                }
            }
        }

        public async Task TellAsync(Group team, long? except, Game18NConstString message, string? name)
        {
            foreach (var (member, _) in Characters(team).Where(m => m.Character.CharacterId != except))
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
            foreach (var (member, character) in Characters(team).Where(m => m.Character.CharacterId != except))
            {
                await member.SendPacketAsync(character.GenerateSayi2(SayColorType.Yellow, message, 1, name));
            }
        }

        public async Task TellLeaderAsync(Group team, Game18NConstString message, string name)
        {
            foreach (var (leader, character) in Characters(team).Where(m => m.Character.CharacterId == team.LeaderId))
            {
                await leader.SendPacketAsync(character.GenerateSayi2(SayColorType.Yellow, message, 1, name));
            }
        }

        public async Task AnnounceAsync(Group team, long? except, Game18NConstString message, string name)
        {
            foreach (var (member, character) in Characters(team).Where(m => m.Character.CharacterId != except))
            {
                await member.SendPacketAsync(character.GenerateSayi2(SayColorType.Red, message, 1, name));
            }

            await TellAsync(team, except, message, name);
        }
    }
}
