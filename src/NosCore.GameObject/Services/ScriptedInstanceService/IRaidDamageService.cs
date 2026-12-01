//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public interface IRaidDamageService
    {
        // Called by the hit queue as each blow is applied, so the ranking sees hits in the order they landed.
        void Landed(IAliveEntity origin, IAliveEntity target, int damage);
    }
}
