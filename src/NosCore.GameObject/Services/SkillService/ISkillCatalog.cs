//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.SkillService;

public interface ISkillCatalog
{
    SkillDto? GetSkill(int skillVNum);

    SkillDto? GetTriggeredSkill(SkillTrigger trigger);
}
