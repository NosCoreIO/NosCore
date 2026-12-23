//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class SizePacketHandler(ILogger<SizePacketHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : PacketHandler<SizePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SizePacket sizePacket, ClientSession session)
        {
            IAliveEntity? entity;
            switch (sizePacket.VisualType)
            {
                case VisualType.Player:
                    entity = session.Character;
                    break;
                case VisualType.Monster:
                    entity = session.Character.MapInstance.FindMonster(s => s.VisualId == sizePacket.VisualId);
                    break;
                case VisualType.Npc:
                    entity = session.Character.MapInstance.FindNpc(s => s.VisualId == sizePacket.VisualId);
                    break;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN],
                        sizePacket.VisualType);
                    return Task.CompletedTask;
            }

            if (entity == null)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.VISUALENTITY_DOES_NOT_EXIST],
                    sizePacket.VisualId);
                return Task.CompletedTask;
            }
            entity.Size = sizePacket.Size;
            return session.Character.MapInstance.SendPacketAsync(entity.GenerateCharSc());
        }
    }
}
