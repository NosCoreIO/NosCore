//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Services.BattleService;

public sealed class LastingEffectService(IEquipmentStatsService equipmentStats, IPassiveSkillService passiveSkills,
    INpcCombatCatalog npcCombatCatalog, IItemCatalog itemCatalog, ICardCatalog cardCatalog, ISessionRegistry sessionRegistry)
    : ILastingEffectService, ISingletonService
{
    public LastingEffects Of(IAliveEntity entity)
    {
        switch (entity)
        {
            case PlayerComponentBundle player:
                var worn = equipmentStats.Resolve(player);
                return new LastingEffects(worn,
                    [.. worn.BCards ?? [], .. player.MedalBCards(itemCatalog, cardCatalog), .. passiveSkills.GetBCards(player)]);
            case MateComponentBundle mate:
                var owner = mate.Owner(sessionRegistry);
                var gear = mate.Mate.MateType == MateType.Partner && owner is { } partnerOwner
                    ? mate.Mate.GearStats(partnerOwner.Inventory) with
                    {
                        BCards = [.. mate.Mate.GearMadeFrom(partnerOwner.Inventory).SelectMany(cardCatalog.GetItemBCards)]
                    }
                    : EquipmentStats.None;
                return new LastingEffects(gear,
                    [.. gear.BCards ?? [], .. MonsterBCards(mate.Mate.VNum), .. mate.FamilyBonusBCards(sessionRegistry), .. owner is { } holder ? OwnerGearBCards(holder) : []]);
            case INonPlayableEntity { NpcMonster: { } monster }:
                return new LastingEffects(EquipmentStats.None,
                    [.. MonsterBCards(monster.NpcMonsterVNum), .. npcCombatCatalog.CurrentModeBCards(entity)]);
            default:
                return new LastingEffects(EquipmentStats.None, []);
        }
    }

    // What the owner wears to strengthen their NosMates' attack.
    private IEnumerable<BCardDto> OwnerGearBCards(PlayerComponentBundle owner) =>
        (equipmentStats.Resolve(owner).BCards ?? [])
            .Where(c => c.Effect() == BCardEffect.MateAttackIncreased)
            .Select(c => new BCardDto
            {
                Type = BCardEffect.ItemAttackIncreased.Type(), SubType = BCardEffect.ItemAttackIncreased.SubType(), FirstData = c.FirstData
            });

    // A monster's or NosMate's BASIC cards are always on; its CARD ones fire on triggers such as its death.
    private IReadOnlyList<BCardDto> MonsterBCards(short vnum) =>
        npcCombatCatalog.GetNpcBCards(vnum).Where(card => card.Slot == 0).ToArray();
}
