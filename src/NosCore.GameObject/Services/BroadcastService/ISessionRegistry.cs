//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BroadcastService
{
    public interface ISessionRegistry
    {
        bool TryAdmit(string channelId, int limit);
        // Refused once the channel has started to stop.
        bool Register(SessionInfo sessionInfo);
        IReadOnlyCollection<SessionInfo> StopRegistering();
        void Unregister(string channelId);
        void UpdateCharacter(string channelId, long characterId, Guid? mapInstanceId);

        IPacketSender? GetSenderByChannelId(string channelId);
        IPacketSender? GetSenderByCharacterId(long characterId);
        ClientSession? GetSessionByCharacterId(long characterId);
        ClientSession? GetClientSessionOnMap(Guid mapInstanceId, long characterId);
        ClientSession? GetSession(Func<ClientSession, bool> predicate);

        // By name when it is given, by id otherwise; also while the server still reads the character.
        ClientSession? GetSessionPlaying(Data.WebApi.Character character);
        IEnumerable<ClientSession> GetSessions(Func<ClientSession, bool>? predicate = null);
        IEnumerable<SessionInfo> GetSessionsByMapInstance(Guid mapInstanceId);
        IEnumerable<SessionInfo> GetSessionsByGroup(long groupId);
        IEnumerable<SessionInfo> GetAllSessions();
        IEnumerable<ClientSession> GetClientSessionsByMapInstance(Guid mapInstanceId);
        PlayerComponentBundle GetCharacter(Func<PlayerComponentBundle, bool> predicate);
        bool TryGetCharacter(Func<PlayerComponentBundle, bool> predicate, out PlayerComponentBundle character);
        IEnumerable<PlayerComponentBundle> GetCharacters(Func<PlayerComponentBundle, bool>? predicate = null);

        Task BroadcastPacketAsync(IPacket packet);
        Task BroadcastPacketAsync(IPacket packet, string excludeChannelId);
        Task DisconnectByCharacterIdAsync(long characterId);

        List<Subscriber> GetConnectedAccounts();
    }

    public class SessionInfo
    {
        public required string ChannelId { get; init; }
        public required long SessionId { get; init; }
        public required IPacketSender Sender { get; init; }
        public required string AccountName { get; init; }
        public required Func<Task> Disconnect { get; init; }

        public long? CharacterId { get; set; }
        public Guid? MapInstanceId { get; set; }
        public long? GroupId { get; set; }
    }
}
