//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Messaging.Handlers.Nrun;

// Where the client sends an n_run from. Both NPC origins are only taken from an NPC on the player's
// map whose dialog the player opened and who still stands within reach.
public enum NrunOrigin
{
    // An item, a quest or a window that belongs to no NPC.
    Anywhere,

    // A line of the NPC's dialog: refused unless that dialog, or a talk of one of the player's quests, has the runner.
    DialogLine,

    // A window the NPC opens that npctalk.dat does not list, such as its shop menu, a quest talk or
    // a list of story offers: the handler checks the NPC serves it.
    NpcWindow,
}
