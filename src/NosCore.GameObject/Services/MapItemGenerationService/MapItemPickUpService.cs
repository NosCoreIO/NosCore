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
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;

namespace NosCore.GameObject.Services.MapItemGenerationService
{
    public interface IMapItemPickUpService
    {
        Task PickUpAsync(ClientSession clientSession, GetPacket getPacket);
    }

    public class MapItemPickUpService(ILogger<MapItemPickUpService> logger, IHeuristic distanceCalculator, IGroupLootService groupLootService,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IGameEventDispatcher gameEvents, IMapButtonService mapButtonService, IClock clock)
        : IMapItemPickUpService
    {
        private static readonly Duration PickUpLockAfterSkill = Duration.FromSeconds(1);

        public async Task PickUpAsync(ClientSession clientSession, GetPacket getPacket)
        {
            var now = clock.GetCurrentInstant();
            if (clientSession.Character.IsVehicled
                || clientSession.Character.Skills.Values.Any(s => s.LastUse is { } used && now - used < PickUpLockAfterSkill))
            {
                return;
            }

            var mapInstance = clientSession.Character.MapInstance;
            var mapItemNullable = mapInstance.TryGetMapItem(getPacket.VisualId);
            if (mapItemNullable == null)
            {
                if (getPacket.PickerType == VisualType.Player)
                {
                    await mapButtonService.PressAsync(clientSession.Character, getPacket.VisualId);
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
                    logger.LogError(logLanguage[LogLanguageKey.UNKNOWN_PICKERTYPE]);
                    return;
            }

            var canpick = distanceCalculator.GetDistance(pickerPosition, (mapItem.PositionX, mapItem.PositionY)) < 8;
            if (!canpick)
            {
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
                getPacket));
        }
    }
}
