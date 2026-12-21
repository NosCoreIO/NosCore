//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using NosCore.Packets.Enumerations;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // What the NPC dialog exchanges take and give, as their option texts, dialog lines, the
    // materials' descriptions and packet traces show it. A choice listed several times gives the first
    // item that fits the player's class, for a row that names a dialog is offered by that NPC's dialog,
    // and whose materials the player holds.
    public static class NpcExchanges
    {
        private const short SeedOfPower = 1012;
        private const short GillionStone = 1013;
        private const short DonaRiverSand = 1027;
        private const short IceCubes = 2307;
        private const short DracosClaw = 2522;
        private const short GlacerusMane = 2523;
        private const short AkamurCoupon = 5910;
        private const short IceFlower = 5911;
        private const short HalloweenCostumeScroll = 1915;
        private const short JackOLanternRaidSeal = 1916;
        private const short YellowPumpkinSweet = 2322;
        private const short BlackPumpkinSweet = 2324;
        private const short HappyWord = 1611;
        private const short NewYearWord = 1612;
        private const short HappyNewYearGoldenBox = 1621;
        private const short HappyNewYearBox = 1622;
        private const short NewYearsGiftBox = 5083;
        private const short StolenGiftBag = 5085;
        private const short StolenLuckyCharm = 5086;
        private const short ChristmasStocking = 1367;
        private const short FallingStar = 1368;
        private const short JingleBell = 1369;
        private const short RaidSealOfSnowman = 1371;
        private const short FreshCreamCake = 2327;
        private const short ChocolateCake = 2326;
        private const short SealedChristmasVessel = 5064;
        private const short Pumpkin = 2314;
        private const short WinterEventGiftBox = 1370;
        private const short RudolphsAntlers = 1576;
        private const short SantasBigGiftBox = 1578;
        private const short EggFairy = 538;
        private const short SoulOfEaster = 1410;
        private const short RedEasterEgg = 1406;
        private const short BlueEasterEgg = 1407;
        private const short WhiteEasterEgg = 1408;
        private const short YellowEasterEgg = 1409;
        private const short ChickenDrumstick = 1230;
        private const short Bamboo = 1231;
        private const short Rice = 1233;
        private const short RaidSealOfGrasslin = 1234;
        private const short RedMagicalFairy = 920;
        private const short RedMooncake = 1300;
        private const short MalcolmsHalloweenBox = 1539;
        private const short EvasHalloweenBox = 1540;
        private const short SorayasHalloweenBox = 1541;
        private const short PotatoMonsterSeedling = 5038;
        private const short ThanksgivingGiftBox = 5040;
        private const short BagOfSweets = 1917;
        private const short HalloweenBlessing = 375;
        private const short LentBattleMonkCard = 4494;
        private const short LentScoutCard = 4495;
        private const short LentTideLordCard = 4496;
        private const short MysticalGlacierStone = 4504;
        private const short ScrollOfIcyColdness = 5518;
        private const short MalcolmMixDialog = 6;
        private const short EvaEnergyDialog = 9;
        private const short SorayaStyleDialog = 10;

        public static readonly IReadOnlyList<NpcExchange> All =
        [
            new(NrunRunnerType.ExchangeForGrenigasRaidSeal, 5922, 1, [(5917, 1), (5918, 1)]),
            new(NrunRunnerType.ExchangeFor10xIceFlowerOil, 5929, 10, [(AkamurCoupon, 5)]),
            new(NrunRunnerType.ExchangeForMagicCamel, 5914, 1, [(AkamurCoupon, 90)]),
            new(NrunRunnerType.ExchangeForMagicCamelBox, 5915, 1, [(AkamurCoupon, 300)]),
            new(NrunRunnerType.ExchangeForLordDracosRaidSeal, 5500, 1, [(SeedOfPower, 20), (DonaRiverSand, 20), (GillionStone, 20)]),
            new(NrunRunnerType.ExchangeForGlacerusRaidSeal, 5512, 1, [(SeedOfPower, 20), (IceCubes, 20), (IceFlower, 20)]),
            new(NrunRunnerType.ExchangeForSP5, 4500, 1, [(DracosClaw, 50)]),
            new(NrunRunnerType.ExchangeForSP5, 4501, 1, [(DracosClaw, 50)]),
            new(NrunRunnerType.ExchangeForSP5, 4502, 1, [(DracosClaw, 50)]),
            new(NrunRunnerType.ExchangeForRubyOfCompletion, 2518, 1, [(DracosClaw, 5)]),
            new(NrunRunnerType.ExchangeForSP6, 4497, 1, [(GlacerusMane, 50)]),
            new(NrunRunnerType.ExchangeForSP6, 4498, 1, [(GlacerusMane, 50)]),
            new(NrunRunnerType.ExchangeForSP6, 4499, 1, [(GlacerusMane, 50)]),
            new(NrunRunnerType.ExchangeForSapphireOfCompletion, 2519, 1, [(GlacerusMane, 5)]),
            new(NrunRunnerType.ExchangeForCleansingPowder, 5984, 3, [(5986, 3)]),
            new(NrunRunnerType.ExchangeFor2xWitchLaurenaSeal, 5977, 2, [(5987, 5)]),
            new(NrunRunnerType.ExchangeForHalloweenCostumeScroll, HalloweenCostumeScroll, 1, [(YellowPumpkinSweet, 10)]),
            new(NrunRunnerType.ExchangeForHalloweenCostumeScroll2, HalloweenCostumeScroll, 1, [(BlackPumpkinSweet, 10)]),
            new(NrunRunnerType.ExchangeForJackOLanternSeal, JackOLanternRaidSeal, 1, [(YellowPumpkinSweet, 30)]),
            new(NrunRunnerType.ExchangeForJackOLanternSeal2, JackOLanternRaidSeal, 1, [(BlackPumpkinSweet, 30)]),
            new(NrunRunnerType.ExchangeForHappyNewYearGoldenBox, HappyNewYearGoldenBox, 1, [(HappyWord, 1)]),
            new(NrunRunnerType.ExchangeForHappyNewYearGoldenBox_x10, HappyNewYearGoldenBox, 10, [(HappyWord, 10)]),
            new(NrunRunnerType.ExchangeForHappyNewYearBox, HappyNewYearBox, 1, [(NewYearWord, 1)]),
            new(NrunRunnerType.ExchangeForHappyNewYearBox_x10, HappyNewYearBox, 10, [(NewYearWord, 10)]),
            new(NrunRunnerType.ExchangeForNewYearGiftBox, NewYearsGiftBox, 1, [(StolenGiftBag, 5), (StolenLuckyCharm, 5)]),
            new(NrunRunnerType.ExchangeForJackOLanternSealPlusHalloweenBlessing, JackOLanternRaidSeal, 1, [(BagOfSweets, 1)],
                CardId: HalloweenBlessing),
            new(NrunRunnerType.OldExchangeForChristmasGiftBox, WinterEventGiftBox, 1, [(ChristmasStocking, 5), (FallingStar, 5), (JingleBell, 5)]),
            new(NrunRunnerType.OldExchangeForChristmasSnowmanRaidSeal, RaidSealOfSnowman, 1,
                [(ChristmasStocking, 8), (FallingStar, 8), (JingleBell, 8)]),
            new(NrunRunnerType.ExchangeForSealedChristmasVessel, SealedChristmasVessel, 1, [(FreshCreamCake, 30)]),
            new(NrunRunnerType.ExchangeForSealedChristmasVessel2, SealedChristmasVessel, 1, [(ChocolateCake, 30)]),
            new(NrunRunnerType.ExchangeForChristmasSnowmanRaidSeal, RaidSealOfSnowman, 1, [(FreshCreamCake, 30)]),
            new(NrunRunnerType.ExchangeForChristmasSnowmanRaidSeal2, RaidSealOfSnowman, 1, [(ChocolateCake, 30)]),
            new(NrunRunnerType.OldExchangeForChristmasReindeerAntlers, SantasBigGiftBox, 1, [(RudolphsAntlers, 3)]),
            new(NrunRunnerType.ExchangeForEasterEggFairy, EggFairy, 1,
                [(SoulOfEaster, 1), (RedEasterEgg, 1), (BlueEasterEgg, 1), (YellowEasterEgg, 1), (WhiteEasterEgg, 1)]),
            new(NrunRunnerType.ExchangeForEasterGrasslinSeal, RaidSealOfGrasslin, 1, [(Rice, 3), (ChickenDrumstick, 3), (Bamboo, 3)],
                Gold: 20000),
            new(NrunRunnerType.ExchangeForRedMagicalFairy, RedMagicalFairy, 1, [(RedMooncake, 20)]),
            new(NrunRunnerType.ExchangeForHalloweenBox, MalcolmsHalloweenBox, 1, [(Pumpkin, 10)], Dialog: MalcolmMixDialog),
            new(NrunRunnerType.ExchangeForHalloweenBox, EvasHalloweenBox, 1, [(Pumpkin, 10)], Dialog: EvaEnergyDialog),
            new(NrunRunnerType.ExchangeForHalloweenBox, SorayasHalloweenBox, 1, [(Pumpkin, 10)], Dialog: SorayaStyleDialog),
            new(NrunRunnerType.ExchangeForThanksgivingGiftBox, ThanksgivingGiftBox, 1, [(PotatoMonsterSeedling, 5)]),
            new(NrunRunnerType.GetQuestReturnBorrowedPowder, MysticalGlacierStone, 1, [(LentBattleMonkCard, 1)], Bonus: (ScrollOfIcyColdness, 1)),
            new(NrunRunnerType.GetQuestReturnBorrowedPowder, MysticalGlacierStone, 1, [(LentScoutCard, 1)], Bonus: (ScrollOfIcyColdness, 1)),
            new(NrunRunnerType.GetQuestReturnBorrowedPowder, MysticalGlacierStone, 1, [(LentTideLordCard, 1)], Bonus: (ScrollOfIcyColdness, 1)),
        ];
    }

    public sealed record NpcExchange(NrunRunnerType Runner, short ItemVNum, short Amount, (short ItemVNum, short Amount)[] Materials,
        short? Dialog = null, long Gold = 0, short? CardId = null, (short ItemVNum, short Amount)? Bonus = null);
}
