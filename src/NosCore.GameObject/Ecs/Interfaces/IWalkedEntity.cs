//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Interfaces
{
    // A mate or an escort, which a player's client walks.
    public interface IWalkedEntity : INonPlayableEntity
    {
        double WalkMillisecondsOwed { get; set; }
    }
}
