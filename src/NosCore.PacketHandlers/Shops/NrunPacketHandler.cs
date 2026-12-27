//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;

namespace NosCore.PacketHandlers.Shops
{
    public class NrunPacketHandler(
            ILogger<NrunPacketHandler> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry,
            INpcDialogService npcDialogService,
            INpcTalkButtonCatalog npcTalkButtons,
            IEnumerable<INrunEventHandler> handlers)
        : PacketHandler<NrunPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(NrunPacket packet, ClientSession session)
        {
            var handler = handlers.Where(h => h.Handles(packet.Runner) && (h.Option is not { } option || option == packet.Type))
                .MinBy(h => h.ServesFromData);
            if (handler is null)
            {
                logger.LogDebug(logLanguage[LogLanguageKey.UNHANDLED_NRUN_RUNNER], packet.Runner);
                return Task.CompletedTask;
            }

            var character = session.Character;
            if (handler.Origin == NrunOrigin.NpcWindow && packet.VisualType == VisualType.Player
                && packet.VisualId == character.VisualId && npcDialogService.FindRemoteShopType(character) is not null)
            {
                return handler.HandleAsync(session, character, packet);
            }

            if (handler.Origin != NrunOrigin.Anywhere)
            {
                var npc = packet.VisualType == VisualType.Npc
                    ? character.MapInstance.FindNpc(s => s.VisualId == packet.VisualId)
                    : handler.Origin == NrunOrigin.DialogLine ? FindQuestTalkNpc(character, packet) : null;
                if (npc is not { } dialogNpc || !npcDialogService.IsOpenWith(character, dialogNpc)
                    || (handler.Origin == NrunOrigin.DialogLine && !Offers(character, dialogNpc, packet)))
                {
                    logger.LogDebug(logLanguage[LogLanguageKey.NRUN_WITHOUT_DIALOG], packet.Runner, packet.VisualId);
                    return Task.CompletedTask;
                }

                return handler.HandleAsync(session, dialogNpc, packet);
            }

            IAliveEntity? target;
            switch (packet.VisualType)
            {
                case VisualType.Player:
                    target = sessionRegistry.TryGetCharacter(
                        s => s.VisualId == packet.VisualId && s.MapInstanceId == character.MapInstanceId,
                        out var player) ? player : null;
                    break;
                case VisualType.Npc:
                    target = character.MapInstance.FindNpc(s => s.VisualId == packet.VisualId);
                    break;
                case VisualType.Monster:
                    target = character.MapInstance.FindMonster(s => s.VisualId == packet.VisualId);
                    break;
                case null:
                    target = null;
                    break;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN], packet.VisualType);
                    return Task.CompletedTask;
            }

            return handler.HandleAsync(session, target, packet);
        }

        // Yes to the Land of Death question sends the dialog line's runner with an argument of its own.
        private bool Offers(PlayerComponentBundle character, NpcComponentBundle npc, NrunPacket packet) =>
            npcTalkButtons.Offers(character, npc, packet.Runner,
                npcDialogService.IsOpenWith(character, npc, NpcDialogWindow.LandOfDeathQuestion) ? null : packet.Type ?? 0);

        // The client plays a quest's closing talk itself and sends its buttons with the player as the target,
        // so the NPC is the one the quest was handed in to.
        private NpcComponentBundle? FindQuestTalkNpc(PlayerComponentBundle character, NrunPacket packet) =>
            packet.VisualType == VisualType.Player && packet.VisualId == character.VisualId
                ? npcDialogService.FindOpenNpc(character, NpcDialogWindow.Conversation)
                : null;
    }
}
