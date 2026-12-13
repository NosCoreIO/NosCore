//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.SkillService;

public enum SkillPurchase
{
    Learned,
    Refused,
    // An upgrade of the same kind is known: the player has to agree to replace it.
    AsksToReplace,
}
