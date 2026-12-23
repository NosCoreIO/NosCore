//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.TalentArenaService;

public enum FighterState
{
    // On the bench, still to fight.
    Waiting,

    // Called in by the teammate who is fighting, and on the way.
    Called,

    // In the ring beside the teammate who called.
    Helping,

    Fighting,

    // Back on the bench, out of the match.
    Defeated,

    // Gone before being defeated, which counts as a surrender.
    Left,
}
