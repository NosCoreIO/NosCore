//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.InventoryService;
using System;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using NosCore.Algorithm.SpeedService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.Enumerations;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Services.SpeedCalculationService
{
    public class SpeedCalculationService(ISpeedService speedService, IBuffService buffService, ICardCatalog cardCatalog,
        IItemCatalog itemCatalog, List<MountMapSpeedDto> mountMapSpeeds, INpcCombatCatalog npcCombatCatalog,
        IEquipmentSetCatalog equipmentSets) : ISpeedCalculationService
    {
        // In the traces every pet and partner walks this much faster than its monster.dat speed, whoever its owner.
        private const int MateSpeedBonus = 2;

        private readonly Dictionary<(short Mount, short Map), byte> _mapSpeeds =
            mountMapSpeeds.ToDictionary(s => (s.ItemVNum, s.MapId), s => s.Speed);

        private byte CalculateSpeed(IAliveEntity aliveEntity, int baseSpeed, int maxSpeed,
            IReadOnlyList<BCardDto>? modeCards = null)
        {
            modeCards ??= [];
            var inRainbowBattle = aliveEntity.MapInstance?.MapInstanceType == MapInstanceType.RainbowBattleInstance;
            var hidden = buffService.IsHidden(aliveEntity);
            var totals = new SpeedTotals(inRainbowBattle, hidden);
            Add(totals, modeCards, aliveEntity.Level);
            foreach (var buff in buffService.GetActiveBuffs(aliveEntity))
            {
                totals.Buff = buff;
                Add(totals, buff.BCards, aliveEntity.Level);
            }

            totals.Buff = null;

            if (aliveEntity is PlayerComponentBundle character)
            {
                var worn = character.Inventory.LoadWornBySlot();
                foreach (var piece in worn)
                {
                    if (piece?.ItemInstance is { } item)
                    {
                        Add(totals, cardCatalog.GetItemBCards(item.ItemVNum), aliveEntity.Level);
                    }
                }

                Add(totals, equipmentSets.GetWornSets(worn).SelectMany(s => s.BCards), aliveEntity.Level);
                if (character.Titles.FirstOrDefault(t => t.Active) is { } title)
                {
                    Add(totals, cardCatalog.GetItemBCards(title.TitleType), aliveEntity.Level);
                }
            }

            return (byte)Math.Clamp(baseSpeed * Math.Max(0, 100 + totals.Percent) / 100 + totals.Bonus, 0, maxSpeed);
        }

        private static void Add(SpeedTotals totals, IEnumerable<BCardDto> bCards, byte level)
        {
            foreach (var bCard in bCards)
            {
                BCardEffectDispatch.ApplySpeed(new BCardLineContext<SpeedTotals>(totals, bCard, level));
            }
        }

        // A monster in its mode look moves as its mode's Move cards say: a Wiggler speeds up, a Ginseng
        // stands still.
        public byte CalculateSpeed(INonPlayableEntity nonPlayableEntity)
        {
            var modeCards = npcCombatCatalog.CurrentModeBCards(nonPlayableEntity);
            if (buffService.HasEffect(nonPlayableEntity, BCardEffect.MoveMovementImpossible)
                || modeCards.Any(c => c.Effect() == BCardEffect.MoveMovementImpossible))
            {
                return 0;
            }

            var baseSpeed = nonPlayableEntity.NpcMonster.Speed
                + (nonPlayableEntity is MateComponentBundle { Mate: var mate } ? MateSpeedBonus + mate.SpecialistSpeed + SkinSpeed(mate) : 0);
            return CalculateSpeed(nonPlayableEntity, baseSpeed, speedService.MaxSpeedOnFoot, modeCards);
        }

        private byte SkinSpeed(Mate mate) => mate.Skin == 0
            ? (byte)0
            : itemCatalog.GetItemsWithEffect(ItemEffectType.ApplySkinPartner)
                .FirstOrDefault(s => s.EffectValue == mate.VNum && s.Morph == mate.Skin)?.Speed ?? 0;

        // A player held in place keeps their speed: the traces only raise the no-move flag of the condition.
        public byte CalculateSpeed(PlayerComponentBundle characterEntity)
        {
            if (characterEntity.MapInstance?.Kind.WalkingSpeed(speedService.GetSpeed(characterEntity.Class)) is { } walkingSpeed)
            {
                return walkingSpeed;
            }

            if (characterEntity.IsVehicled)
            {
                var boost = buffService.GetActiveBuffs(characterEntity)
                        .Any(b => cardCatalog.IsGrantedBy(b.CardId, ItemEffectType.SpeedBooster))
                    ? itemCatalog.GetItem(characterEntity.VehicleVNum)?.SpeedBoost ?? 0
                    : 0;
                var mapSpeed = characterEntity.MapInstance?.Map is { } map
                    ? _mapSpeeds.GetValueOrDefault((characterEntity.VehicleVNum, map.MapId))
                    : 0;
                return CalculateSpeed(characterEntity, characterEntity.VehicleSpeed + boost + mapSpeed, byte.MaxValue);
            }

            var specialistSpeed = characterEntity.UseSp
                ? characterEntity.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance.Item.Speed ?? 0
                : 0;
            return CalculateSpeed(characterEntity, speedService.GetSpeed(characterEntity.Class) + specialistSpeed, speedService.MaxSpeedOnFoot);
        }
    }
}
