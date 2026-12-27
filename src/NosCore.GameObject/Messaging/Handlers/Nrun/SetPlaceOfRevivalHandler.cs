//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    [UsedImplicitly]
    public sealed class SetPlaceOfRevivalHandler(IRespawnService respawnService, INpcDialogService npcDialogService,
        IGameLanguageLocalizer localizer, List<TeleporterDto> teleporters)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.SetPlaceOfRevival;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            if (target is not NpcComponentBundle npc)
            {
                return;
            }

            // The dialog button and the question's Yes send the same n_run, so the open window tells them apart.
            if (!npcDialogService.IsOpenWith(character, npc, NpcDialogWindow.RevivalQuestion))
            {
                npcDialogService.Open(character, npc, NpcDialogWindow.RevivalQuestion);
                await session.SendPacketAsync(new QnaPacket
                {
                    YesPacket = new NrunPacket
                    {
                        Runner = NrunRunnerType.SetPlaceOfRevival,
                        Type = packet.Type,
                        VisualType = VisualType.Npc,
                        VisualId = npc.VisualId,
                    },
                    Question = localizer[LanguageKey.ASK_CHANGE_RESPAWN_LOCATION, character.AccountLanguage],
                });
                return;
            }

            npcDialogService.Open(character, npc, NpcDialogWindow.Conversation);
            var mapId = character.MapInstance.Map.MapId;
            var (x, y) = teleporters.FirstOrDefault(t => t.LeadsToTown() && t.MapId == mapId) is { } trip
                ? (trip.MapX, trip.MapY)
                : (npc.PositionX, npc.PositionY);
            if (!respawnService.SetRespawnPoint(character, mapId, x, y))
            {
                return;
            }

            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RevivalPlaceChanged));
        }
    }
}
