//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.MateService;

public enum MateState
{
    // In the Miniland.
    Home,

    // In the owner's team, and beside them unless they ride.
    WithOwner,

    // Knocked out, still in the team, and coming back once its time is up.
    Recovering,
}
