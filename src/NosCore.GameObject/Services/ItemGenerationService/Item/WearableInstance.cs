//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RarityPointService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.ItemGenerationService.Item
{
    public class WearableInstance : WearableInstanceDto, IItemWithOptions
    {
        private readonly ILogger<WearableInstance> _logger;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;

        public WearableInstance(Item item, ILogger<WearableInstance> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        {
            Id = Guid.NewGuid();
            Item = item;
            ItemVNum = item.VNum;
            _logger = logger;
            _logLanguage = logLanguage;
        }


        public Item Item { get; set; }

        // The player's gear a partner's weapon or armour was made from, whose level and values it keeps.
        public Item? MadeFrom { get; set; }

        public Item ValuesItem => MadeFrom ?? Item;

        public List<EquipmentOptionDto>? EquipmentOptions { get; set; }

        public bool HasChangedOptions { get; set; }

        // What an enchantment rolled, until the player says which set the fairy keeps.
        public List<EquipmentOptionDto>? RolledOptions { get; set; }
        public object Clone()
        {
            return (WearableInstance)MemberwiseClone();
        }

        // Whether a fairy is still below the highest level of its kind.
        public bool CanGrow => FairyLevel < Item.MaxElementRate;

        // The Steam Drones are the only champion fairies.
        public bool IsSteamDrone => Item is { EquipmentSlot: EquipmentType.Fairy, IsHeroic: true };

        public int FairyLevel => (ElementRate ?? 0) + Item.ElementRate;

        public void SetRarityPoint(IRarityPointService rarityPoints, IRandomProvider random)
        {
            var points = rarityPoints.GetRarityPoint((sbyte)Rare, (byte)ValuesItem.LevelMinimum, Item.IsHeroic, random.NextDouble());
            switch (Item.EquipmentSlot)
            {
                case EquipmentType.MainWeapon:
                case EquipmentType.SecondaryWeapon:
                    var weapon = Spend(points, rarityPoints.GetWeaponStat, random);
                    Concentrate = HitRate = (short)weapon[(int)RarityStat.HitRate];
                    DamageMinimum = DamageMaximum = (short)(points < 0 ? points : weapon[(int)RarityStat.Damage]);
                    break;

                case EquipmentType.Armor:
                    var armour = Spend(points, rarityPoints.GetArmourStat, random);
                    DefenceDodge = DistanceDefenceDodge = (short)armour[(int)RarityStat.Dodge];
                    CloseDefence = (short)(points < 0 ? points : armour[(int)RarityStat.CloseDefence]);
                    DistanceDefence = (short)(points < 0 ? points : armour[(int)RarityStat.DistanceDefence]);
                    MagicDefence = (short)(points < 0 ? points : armour[(int)RarityStat.MagicDefence]);
                    break;

                default:
                    _logger.LogError(_logLanguage[LogLanguageKey.UNKNOWN_EQUIPMENTTYPE],
                        Item.EquipmentSlot);
                    break;
            }
        }

        private static int[] Spend(int points, Func<double, RarityStat> stat, IRandomProvider random)
        {
            var spent = new int[Enum.GetValues<RarityStat>().Length];
            for (var i = 0; i < points; i++)
            {
                spent[(int)stat(random.NextDouble())]++;
            }

            return spent;
        }
    }
}
