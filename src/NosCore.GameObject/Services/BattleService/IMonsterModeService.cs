//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.BattleService;

public interface IMonsterModeService
{
    // Puts its mode cards on every living monster whose mode is always active and that does not carry them, and
    // moves those whose mode depends on an enemy nearby in and out of it.
    Task TickAsync(MapInstance mapInstance);

    // Shows the monster in the look of its mode, whose cards count from then on.
    Task TakeLookAsync(MonsterComponentBundle monster);

    Task DropLookAsync(MonsterComponentBundle monster);

    // The death of a Ginseng Pot (291) reaches the monsters of the given kind on its map a moment later. Once as
    // many have reached one as its mode asks for, it leaves its mode: Ginseng (284) wakes at the seventh.
    Task CallAfterDeathAsync(MonsterComponentBundle fallen, short vnum);
}
