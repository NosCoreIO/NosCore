//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapItemGenerationService
{
    public interface IMapItemPickUpService
    {
        Task PickUpAsync(ClientSession clientSession, GetPacket getPacket);
    }

    public class MapItemPickUpService(ILogger<MapItemPickUpService> logger, IHeuristic distanceCalculator, IGroupLootService groupLootService,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IGameEventDispatcher gameEvents, IMapButtonService mapButtonService)
        : IMapItemPickUpService
    {
        public async Task PickUpAsync(ClientSession clientSession, GetPacket getPacket)
        {
            if (clientSession.Character.IsVehicled)
            {
                await EndPickUpAsync(clientSession, getPacket);
                return;
            }

            var mapInstance = clientSession.Character.MapInstance;
            var mapItemNullable = mapInstance.TryGetMapItem(getPacket.VisualId);
            if (mapItemNullable == null)
            {
                // An item already taken, by this player's earlier get or by someone else, ends the client's pick-up.
                if (getPacket.PickerType == VisualType.Player
                    && !await mapButtonService.PressAsync(clientSession.Character, getPacket.VisualId))
                {
                    await EndPickUpAsync(clientSession, getPacket);
                }

                return;
            }

            var mapItem = mapItemNullable.Value;

            var character = clientSession.Character;
            (short X, short Y) pickerPosition;
            switch (getPacket.PickerType)
            {
                case VisualType.Player:
                    pickerPosition = (character.PositionX, character.PositionY);
                    break;

                case VisualType.Npc when character.Mates.TryGetValue(getPacket.PickerId, out var mate)
                    && mate.CanPickUp && mate.Entity is { } pet:
                    pickerPosition = (pet.PositionX, pet.PositionY);
                    break;

                case VisualType.Npc:
                    return;

                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.UNKNOWN_PICKERTYPE]);
                    return;
            }

            var canpick = distanceCalculator.GetDistance(pickerPosition, (mapItem.PositionX, mapItem.PositionY)) < 8;
            if (!canpick)
            {
                await EndPickUpAsync(clientSession, getPacket);
                return;
            }

            if (!groupLootService.CanPickUp(clientSession.Character, mapItem))
            {
                await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow,
                    groupLootService.PickUpRefusal(clientSession.Character, mapItem)));
                return;
            }

            await gameEvents.RaiseAsync(new MapItemPickedUpEvent(
                clientSession,
                mapItem.VisualId,
                mapItem.VNum,
                mapItem.Amount,
                mapItem.ItemInstance,
                getPacket,
                mapItem.ForQuest));
        }

        private static async Task EndPickUpAsync(ClientSession session, GetPacket request)
        {
            if (request.PickerType == VisualType.Player)
            {
                await session.SendPacketAsync(new CancelPacket { Type = CancelPacketType.CancelPicking, TargetId = request.VisualId });
            }
        }
    }
}
