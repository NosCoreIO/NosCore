//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Components;

// Player kills since login, and the same counted since entering the arena the player is in.
public record struct ArenaScoreComponent(int PvpKills, int PvpDeaths, int PvpKillStreak,
    int ArenaStayKills, int ArenaStayDeaths, int ArenaStayKillStreak);
