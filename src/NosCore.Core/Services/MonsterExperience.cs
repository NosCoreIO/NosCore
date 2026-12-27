//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Core.Services;

// What a kill is worth by the monster's level alone; its kind adds to it or takes from it.
public static class MonsterExperience
{
    public static int OfLevel(byte level) => level * (level >= 19 ? 70 : 60);

    // A quest prize paid per kill counts each kill at the player's own level, whatever they hunted.
    public static int OfQuestKill(byte playerLevel) => playerLevel * 60;

    public static int JobOfLevel(byte level) => level <= 60 ? 120 : 105;
}
