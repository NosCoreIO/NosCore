//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Items;

namespace NosCore.Parser.Parsers
{
    // The upgrade and crafting materials the server asks for by kind rather than by item.
    public static class ItemMaterials
    {
        public static readonly IReadOnlyDictionary<short, MaterialType> ByVNum = new Dictionary<short, MaterialType>
        {
            [1013] = MaterialType.GillionStone,
            [1014] = MaterialType.CellaPowder,
            [1015] = MaterialType.SoulGem,
            [1016] = MaterialType.CompleteSoulGem,
            [2774] = MaterialType.DimensionalForce,
            [2748] = MaterialType.DimensiolithShard,
            [1218] = MaterialType.EquipmentProtectionScroll,
            [9458] = MaterialType.EquipmentProtectionScroll,
            [5369] = MaterialType.GoldenEquipmentProtectionScroll,
            [9459] = MaterialType.GoldenEquipmentProtectionScroll,
            [2282] = MaterialType.AngelsFeather,
            [1030] = MaterialType.FullMoonCrystal,
            [9131] = MaterialType.FullMoonCrystal,
            [2283] = MaterialType.GreenSoul,
            [2284] = MaterialType.RedSoul,
            [2285] = MaterialType.BlueSoul,
            [2511] = MaterialType.DragonSkin,
            [2512] = MaterialType.DragonBlood,
            [2513] = MaterialType.DragonHeart,
            [2630] = MaterialType.DragonGem,
            [2622] = MaterialType.OrcSoulstone,
            [2620] = MaterialType.AncientHerosSoul,
            [2621] = MaterialType.GleamingAncientHerosSoul,
            [1363] = MaterialType.LowerSpProtectionScroll,
            [9463] = MaterialType.LowerSpProtectionScroll,
            [1364] = MaterialType.HigherSpProtectionScroll,
            [9464] = MaterialType.HigherSpProtectionScroll,
            [1027] = MaterialType.RiverSand,
            [2514] = MaterialType.SmallRubyOfCompletion,
            [2515] = MaterialType.SmallSapphireOfCompletion,
            [2516] = MaterialType.SmallObsidianOfCompletion,
            [2517] = MaterialType.SmallTopazOfCompletion,
            [2518] = MaterialType.RubyOfCompletion,
            [2519] = MaterialType.SapphireOfCompletion,
            [2520] = MaterialType.ObsidianOfCompletion,
            [2521] = MaterialType.TopazOfCompletion,
            [1012] = MaterialType.SeedOfPower,
            [1211] = MaterialType.Saver,
            [2411] = MaterialType.LoaRunicPowder,
            [2416] = MaterialType.MoritiusObsidian,
            [2408] = MaterialType.OccultBonePowder,
            [2410] = MaterialType.Jade,
            [2474] = MaterialType.FernonMagicCrystal,
            [2412] = MaterialType.SpiritKingFragment,
            [5799] = MaterialType.TattooRemover,
            [2689] = MaterialType.MysticPowerCrystal,
            [2701] = MaterialType.TimeSpaceShard,
            [2707] = MaterialType.PowerfulTimeSpaceShard,
            [13200] = MaterialType.FairyProtectionScroll,
            [13201] = MaterialType.FairyConverter,
            [13253] = MaterialType.FairyEffectSelectionScroll,
            [2430] = MaterialType.BlackTitaniumBar,
            [2475] = MaterialType.MagicDivineCrystal,
            [2413] = MaterialType.BeastKingHornFragment,
            [2462] = MaterialType.BelialRunestone,
            [2483] = MaterialType.PaimonShadowSliver,
            [2482] = MaterialType.PaimonSoulSliver,
            [2660] = MaterialType.RunicDragonPowder,
            [2631] = MaterialType.Dratanium,
            [2627] = MaterialType.IceDragonEnergy,
            [2626] = MaterialType.FireDragonEnergy,
            [2628] = MaterialType.MoonlightDragonEnergy,
            [2629] = MaterialType.SkyDragonEnergy,
            [2661] = MaterialType.AncientDragonRunestone,
            [2484] = MaterialType.CorruptedCelestialSpireFragment,
            [5812] = MaterialType.RuneRemovalHammer,
            [5813] = MaterialType.PremiumFortuneRuneScroll,
            [5823] = MaterialType.FortuneRuneScroll,
            [9460] = MaterialType.FortuneRuneScroll,
            [9574] = MaterialType.PremiumRuneScroll,
            [9582] = MaterialType.PremiumRuneScroll,
            [9461] = MaterialType.PremiumRuneScroll,
            [2723] = MaterialType.SimpleShellPowder,
            [2724] = MaterialType.ShellPowder,
            [2725] = MaterialType.ImprovedShellPowder,
            [2726] = MaterialType.LegendaryShellPowder,
            [2727] = MaterialType.ShellStabiliser,
            [13448] = MaterialType.ShellProtectionScroll,
            [13589] = MaterialType.PowerfulShellProtectionScroll,
            [13590] = MaterialType.DivineShellUpgradeScroll,
        };
    }
}
