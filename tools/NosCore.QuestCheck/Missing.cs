//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.QuestCheck;

// What a quest asks for that the world does not have.
public enum Missing
{
    Monster,
    Npc,
    Item,
    Recipe,
    TimeSpace,
    Raid,

    // No server code completes this type of quest.
    Rule,
}
