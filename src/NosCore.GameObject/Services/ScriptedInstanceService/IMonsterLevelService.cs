//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.ScriptedInstanceService;

public interface IMonsterLevelService
{
    // The monster as it is at another level than its own; the given row is left as it is.
    NpcMonsterDto AtLevel(NpcMonsterDto npcMonster, byte level, int? maxHp = null);

    // NPCs brought into a time-space have twice the HP of their kind, however many players are in it.
    NpcMonsterDto AsTimeSpaceNpc(NpcMonsterDto npcMonster);
}
