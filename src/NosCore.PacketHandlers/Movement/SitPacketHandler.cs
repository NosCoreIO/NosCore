//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using NodaTime;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Movement
{
    public class SitPacketHandler(ILogger<SitPacketHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, ISessionRegistry sessionRegistry,
        IClock clock)
        : PacketHandler<SitPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SitPacket sitpacket, ClientSession clientSession)
        {
            return Task.WhenAll((sitpacket.Users ?? []).OfType<SitSubPacket>().Select(u =>
            {
                switch (u.VisualType)
                {
                    case VisualType.Player:
                        if (!sessionRegistry.TryGetCharacter(s => s.VisualId == u.VisualId, out var player))
                        {
                            return Task.CompletedTask;
                        }
                        if (player.VisualId != clientSession.Character.VisualId)
                        {
                            logger.LogError(
                                logLanguage[LogLanguageKey.DIRECT_ACCESS_OBJECT_DETECTED],
                                clientSession.Character.VisualId, sitpacket);
                            return Task.CompletedTask;
                        }
                        if (!player.IsSitting && !player.CanSitDown(clock.GetCurrentInstant()))
                        {
                            return Task.CompletedTask;
                        }
                        if (!player.IsSitting && player.IsVehicled)
                        {
                            return clientSession.SendPacketAsync(new MsgiPacket
                            {
                                Type = MessageType.Default,
                                Message = Game18NConstString.CantUseInVehicle
                            });
                        }
                        return player.RestAsync();
                    case VisualType.Npc:
                        return clientSession.Character.Mates.TryGetValue(u.VisualId, out var mate) && mate.Entity is { } entity
                            ? entity.RestAsync()
                            : Task.CompletedTask;
                    default:
                        logger.LogError(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN],
                            u.VisualType);
                        return Task.CompletedTask;
                }
            }));
        }
    }
}
