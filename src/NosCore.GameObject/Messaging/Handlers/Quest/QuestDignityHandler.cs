//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.DignityService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Quest
{
    [UsedImplicitly]
    public sealed class QuestDignityHandler(IDignityService dignityService)
    {
        [UsedImplicitly]
        public Task Handle(QuestCompletedEvent evt)
        {
            var character = evt.Character;
            if (!dignityService.CanGainDignity(character.Level))
            {
                return Task.CompletedTask;
            }

            // Only a gain that fits whole under the maximum is announced; a quest that is a time-space fills the bar.
            var announced = evt.Quest.Quest.QuestType != QuestType.TimesSpace
                && character.Dignity + dignityService.QuestGain <= character.Ladders.MaxDignity;
            return announced ? character.GainDignityAsync(dignityService.QuestGain) : character.RestoreDignityAsync();
        }
    }
}
