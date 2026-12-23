//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using NodaTime;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MovementService
{
    public class SitService(ILogger<SitService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, ISessionRegistry sessionRegistry,
        IClock clock) : ISitService
    {
        public Task ToggleAsync(ClientSession clientSession, VisualType visualType, long visualId)
        {
            switch (visualType)
            {
                case VisualType.Player:
                    if (!sessionRegistry.TryGetCharacter(s => s.VisualId == visualId, out var player))
                    {
                        return Task.CompletedTask;
                    }
                    if (player.VisualId != clientSession.Character.VisualId)
                    {
                        logger.LogWarning(
                            logLanguage[LogLanguageKey.DIRECT_ACCESS_OBJECT_DETECTED],
                            clientSession.Character.VisualId, visualId);
                        return Task.CompletedTask;
                    }
                    if (!player.IsSitting && !player.CanSitDown(clock.GetCurrentInstant()))
                    {
                        return Task.CompletedTask;
                    }
                    if (!player.IsSitting && player.IsVehicled)
                    {
                        return clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseInVehicle));
                    }
                    return player.RestAsync();
                case VisualType.Npc:
                    return clientSession.Character.Mates.TryGetValue(visualId, out var mate) && mate.Entity is { } entity
                        ? entity.RestAsync()
                        : Task.CompletedTask;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN], visualType);
                    return Task.CompletedTask;
            }
        }
    }
}
