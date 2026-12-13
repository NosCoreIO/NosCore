//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Picks the right SkillDto for a given caster + cast intent. For characters this indexes
// into their learned skill dictionary; for monsters/pets it picks from NpcMonsterSkill
// (or falls back to their basic attack). Null return = the caster cannot use this skill now.
public interface ISkillResolver
{
    SkillInfo? Resolve(IAliveEntity caster, long castId);

    SkillInfo? ResolveBasic(IAliveEntity caster);

    // A partner skill's rank picks which card of a ranked family its buffs cause; NotIdentifiedYet for any other caster.
    SkillInfo Describe(SkillDto skill, SpPartnerRank rank);
}
