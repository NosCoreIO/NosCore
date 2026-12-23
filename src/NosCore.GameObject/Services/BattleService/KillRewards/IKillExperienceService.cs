//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public interface IKillExperienceService
{
    Task AwardAsync(MonsterKill kill);

    // One member's part of a party's kill, 1 being the whole of it.
    Task AwardMemberAsync(PlayerComponentBundle player, NpcMonsterDto mob, double share, bool landedFirst);
}
