//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.TransformationService;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    // Before the low-level buff refresh, so a buff the untransform lifts is put back.
    [UsedImplicitly]
    [GameEventOrder(-1)]
    public sealed class TimeSpaceSpecialistExitHandler(ISpecialistTransformationService specialistTransformationService)
    {
        [UsedImplicitly]
        public Task Handle(MapInstanceEnteredEvent evt) =>
            specialistTransformationService.EndOutsideItsTimeSpaceAsync(evt.ClientSession);
    }
}
