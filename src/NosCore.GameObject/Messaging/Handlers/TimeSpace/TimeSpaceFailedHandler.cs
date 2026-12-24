//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.DignityService;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Messaging.Handlers.TimeSpace
{
    // A failed run costs each player inside their level in dignity, whether the clock, the lives or a protected
    // NPC ran out. The failed score is followed by the mission waiting time, then from the second failure of that
    // time-space on by the Loser Mode offer, then by the dignity lost.
    [UsedImplicitly]
    public sealed class TimeSpaceFailedHandler(IDignityService dignityService, IEquipmentStatsService equipmentStatsService, IBuffService buffService,
        ICardCatalog cardCatalog, IGameEventDispatcher gameEvents)
    {
        [UsedImplicitly]
        public async Task Handle(TimeSpaceFailedEvent evt)
        {
            if (cardCatalog.GetTriggeredCard(CardTrigger.MissionEnded) is { } waiting)
            {
                await buffService.ApplyAsync(evt.Character, waiting, cardCatalog.GetCardBCards(waiting.CardId), evt.Character);
            }

            var failures = evt.Character.RecordTimeSpaceFailure(evt.TimeSpaceId);
            if (failures >= TimeSpaceAttemptExtensions.LoserModeFailures)
            {
                await evt.Character.SendPacketAsync(evt.Character.GenerateSayi(SayColorType.Red,
                    Game18NConstString.LoserModeAvailable, 4, failures));
            }

            await evt.Character.LoseDignityAsync(dignityService, gameEvents, evt.Character.DignityPenalty(dignityService, equipmentStatsService));
        }
    }
}
