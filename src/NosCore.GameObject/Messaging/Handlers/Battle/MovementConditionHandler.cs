//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BroadcastService;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.SpeedCalculationService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class MovementConditionHandler(ISpeedCalculationService speedCalculationService,
        ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public Task Handle(MovementConditionChangedEvent evt)
        {
            switch (evt.Target)
            {
                case PlayerComponentBundle character:
                    character.Speed = speedCalculationService.CalculateSpeed(character);
                    return character.SendPacketAsync(character.GenerateCond());
                case MateComponentBundle mate:
                    mate.Speed = speedCalculationService.CalculateSpeed(mate);
                    return mate.Mate.IsTeamMember && mate.Owner(sessionRegistry) is { } owner
                        ? owner.SendPacketAsync(mate.GenerateCond())
                        : Task.CompletedTask;
                case INonPlayableEntity entity:
                    entity.Speed = speedCalculationService.CalculateSpeed(entity);
                    return Task.CompletedTask;
                default:
                    return Task.CompletedTask;
            }
        }
    }
}
