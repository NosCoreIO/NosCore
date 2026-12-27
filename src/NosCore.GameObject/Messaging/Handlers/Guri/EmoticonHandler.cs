//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    [UsedImplicitly]
    [OnGuri(GuriPacketType.TextInput)]
    public sealed class EmoticonHandler(ISessionRegistry sessionRegistry, IBlacklistCacheService blacklistCache)
    {
        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            if (packet.Data < 973 || packet.Data > 999)
            {
                return;
            }

            var session = evt.ClientSession;
            if (session.Character.EmoticonsBlocked)
            {
                return;
            }

            var visualId = packet.VisualId.GetValueOrDefault();
            IAliveEntity? emoter = visualId == session.Character.CharacterId ? session.Character
                : session.Character.Mates.TryGetValue(visualId, out var mate) ? mate.Entity : null;
            if (emoter == null)
            {
                return;
            }

            var mapInstance = session.Character.MapInstance;
            var blocking = await blacklistCache.GetChannelsBlockingAsync(sessionRegistry,
                mapInstance.MapInstanceId, session.Character.CharacterId);
            blocking.UnionWith(sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId)
                .WherePlayer(p => p.EmoticonsBlocked)
                .Select(s => s.Channel)
                .OfType<IChannel>()
                .Select(channel => channel.Id));
            await mapInstance.SendPacketAsync(
                emoter.GenerateEff(Convert.ToInt32(packet.Data) + 4099), new EveryoneExcept(blocking));
        }
    }
}
