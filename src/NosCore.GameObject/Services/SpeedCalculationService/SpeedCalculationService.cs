//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using System;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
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
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Services.SpeedCalculationService
{
    public class SpeedCalculationService(ISpeedService speedService, IBuffService buffService, ICardCatalog cardCatalog,
        IItemCatalog itemCatalog, List<MountMapSpeedDto> mountMapSpeeds) : ISpeedCalculationService
    {
        private const int MaxSpeedOnFoot = 59;

        private readonly Dictionary<(short Mount, short Map), byte> _mapSpeeds =
            mountMapSpeeds.ToDictionary(s => (s.ItemVNum, s.MapId), s => s.Speed);

        private byte CalculateSpeed(IAliveEntity aliveEntity, int baseSpeed, int maxSpeed)
        {
            if (buffService.HasEffect(aliveEntity, BCardEffect.MoveMovementImpossible))
            {
                return 0;
            }

            var bonus = 0;
            var percent = 0;
            var inRainbowBattle = aliveEntity.MapInstance?.MapInstanceType == MapInstanceType.RainbowBattleInstance;
            foreach (var buff in buffService.GetActiveBuffs(aliveEntity))
            {
                bonus += SpeedBonus(buff.BCards, inRainbowBattle);
                percent += SpeedPercent(buff.BCards);
            }

            if (aliveEntity is PlayerComponentBundle character)
            {
                foreach (var slot in Enum.GetValues<EquipmentType>())
                {
                    if (character.InventoryService.LoadBySlotAndType(slot, NoscorePocketType.Wear)?.ItemInstance
                        is { } worn)
                    {
                        var cards = cardCatalog.GetItemBCards(worn.ItemVNum);
                        bonus += SpeedBonus(cards, inRainbowBattle);
                        percent += SpeedPercent(cards);
                    }
                }
            }

            return (byte)Math.Clamp((baseSpeed + bonus) * Math.Max(0, 100 + percent) / 100, 0, maxSpeed);
        }

        private static int SpeedBonus(IEnumerable<BCardDto> bCards, bool inRainbowBattle) =>
            bCards.Sum(bCard => bCard.Effect() switch
            {
                BCardEffect.MoveMovementSpeedIncreased => bCard.FirstData,
                BCardEffect.MoveMovementSpeedDecreased => -bCard.FirstData,
                BCardEffect.RainbowBattleDamageAndSpeedBoost when inRainbowBattle => bCard.SecondData,
                BCardEffect.RainbowBattleDamageAndSpeedReduced when inRainbowBattle => -bCard.SecondData,
                _ => 0,
            });

        private static int SpeedPercent(IEnumerable<BCardDto> bCards) =>
            bCards.Sum(bCard => bCard.Effect() switch
            {
                BCardEffect.MoveMoveSpeedIncreased => bCard.FirstData,
                BCardEffect.MoveMoveSpeedDecreased => -bCard.FirstData,
                _ => 0,
            });

        public byte CalculateSpeed(INonPlayableEntity nonPlayableEntity)
        {
            return CalculateSpeed(nonPlayableEntity, nonPlayableEntity.NpcMonster.Speed, MaxSpeedOnFoot);
        }

        public byte CalculateSpeed(PlayerComponentBundle characterEntity)
        {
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
                ? characterEntity.InventoryService.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance.Item.Speed ?? 0
                : 0;
            return CalculateSpeed(characterEntity, speedService.GetSpeed(characterEntity.Class) + specialistSpeed, MaxSpeedOnFoot);
        }
    }
}
