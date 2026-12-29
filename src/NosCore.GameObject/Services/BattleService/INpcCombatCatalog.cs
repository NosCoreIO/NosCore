//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.BattleService;

// The NpcMonsterDto doesn't expose its NpcMonsterSkill / Drop / BCards collections
// publicly (they're internal to NosCore.Data). This catalog indexes them by vnum at
// startup so combat code can reach them without bumping up accessibility or hitting
// the database on every hit.
public interface INpcCombatCatalog
{
    IReadOnlyList<NpcMonsterSkillDto> GetSkills(short npcMonsterVnum);

    IReadOnlyList<DropDto> GetDrops(short npcMonsterVnum);

    // Drops every monster on the map can leave, from the map's types.
    IReadOnlyList<DropDto> GetMapDrops(short mapId);

    // What kill gold on the map is multiplied by, from the map's types; 1 when none sets one.
    int GetGoldMultiplier(short mapId);

    // Only the lands from Act 6 on give champion experience, whatever the monster's level.
    bool GivesChampionExperience(short mapId);

    IReadOnlyList<BCardDto> GetNpcBCards(short npcMonsterVnum);

    IReadOnlyList<BCardDto> GetDeathBCards(short npcMonsterVnum);

    // The cards a monster takes when its HP falls below its mode threshold; never part of GetNpcBCards.
    IReadOnlyList<BCardDto> GetModeBCards(short npcMonsterVnum);

    IReadOnlyList<BCardDto> GetSkillBCards(short skillVnum);

    // Whether another skill names this one as what it opens (68/11).
    bool IsFollowUpSkill(short skillVnum);
}

public static class NpcCombatCatalogExtensions
{
    // The skill the kind strikes with in place of a plain blow, if it has one.
    public static NpcMonsterSkillDto? BasicAttackSkill(this INpcCombatCatalog catalog, short npcMonsterVnum)
    {
        var skills = catalog.GetSkills(npcMonsterVnum);
        for (var i = 0; i < skills.Count; i++)
        {
            if (skills[i].IsBasicAttack)
            {
                return skills[i];
            }
        }

        return null;
    }

    public static IEnumerable<BCardDto> SummonsInPlaceOfABlow(this INpcCombatCatalog catalog, IAliveEntity attacker) =>
        attacker is MonsterComponentBundle { NpcMonster: { } kind }
        && !catalog.CurrentModeBCards(attacker).Any(card => card.Effect() == BCardEffect.ModeDirectDamage)
            ? catalog.GetNpcBCards(kind.NpcMonsterVNum).Where(card => card.Slot == 0 && card.Effect() == BCardEffect.SummonsSummons)
            : [];

    // The mode cards that count for the entity right now: those of a monster that wears its mode look.
    public static IReadOnlyList<BCardDto> CurrentModeBCards(this INpcCombatCatalog catalog, IAliveEntity entity) =>
        entity is MonsterComponentBundle { Morph: not 0, NpcMonster: { } kind } ? catalog.GetModeBCards(kind.NpcMonsterVNum) : [];
}
