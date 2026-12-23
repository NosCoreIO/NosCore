//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.MateService;

public interface IMateStatsService
{
    // Sets the experience bar, the HP and MP maxima, and the attack, defence and dodge for the mate's current level.
    void ApplyLevel(Mate mate);

    // The kind as it stands at that level, grown the way a pet grows.
    NpcMonsterDto Grown(NpcMonsterDto kind, byte level);
}
