//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // What the pieces of a set add while worn together, as their English descriptions list it under "[Set Effect]".
    // Left out: the Puppet Master's bear, whose effect the client calls mysterious.
    public static class EquipmentSets
    {
        private const short HandOfDeath = 59;
        private const short Shock = 70;
        private const short SlightHorror = 203;
        private const short DoctorsPrescription = 975;
        private const short EggcentricCrown = 4127;
        private const short TerrorTime = 4224;
        private const short PharaohsBlessing = 4250;
        private const short Possession = 4303;
        private const short SpiritualBlessing = 4304;
        private const short OminousPrayer = 4332;
        private const short IcySnowball = 4460;
        private const short MagicalSnowflake = 4461;

        private static readonly short[] PixieWings = [4442, 4443, 8395, 8396];
        private static readonly short[] TropicalWings = [4530, 4531, 8406, 8407];
        private static readonly short[] PumpkinWings = [4556, 4557, 8425, 8426];
        private static readonly short[] LancerSkullcap = [4567, 4568, 8431, 8432];
        private static readonly short[] LancerRibCage = [4569, 4570, 8433, 8434];
        private static readonly short[] HoneybeeWings = [4607, 4608, 8465, 8466];
        private static readonly short[] RocketeerWings = [4682, 4683, 8492, 8493];
        private static readonly short[] DinoWings = [8567, 8568, 8576, 8577];
        private static readonly short[] NekhbetWings = [8786, 8787];
        private static readonly short[] ApostleWings = [8887, 8888];

        // A set lists, for each slot it covers, the pieces that fill it.
        public static readonly IReadOnlyList<EquipmentSetBonus> All =
        [
            // Fire Devil Costume and Mask; only the mask mentions the set.
            new([[4408, 4409, 8370, 8371], [4410, 4411, 8372, 8373]], [Speed(1)]),
            // Pixie Costume, then Hat, with the Wings.
            new([[4440, 4441, 8391, 8392], PixieWings], [Speed(1)]),
            new([[4438, 4439, 8393, 8394], PixieWings], [Speed(1)]),
            // Tropical Costume, then Hat, with the Wings.
            new([[4528, 4529, 8404, 8405], TropicalWings], [Speed(1)]),
            new([[4526, 4527, 8402, 8403], TropicalWings], [ChampionExperience(20)]),
            // Ice Witch Costume and Hat.
            new([[4535, 4536, 8410, 8411], [4533, 4534, 8408, 8409]], [Speed(1)]),
            // The same with the Wings.
            new([[4535, 4536, 8410, 8411], [4533, 4534, 8408, 8409], [4537, 4538, 8412, 8413]], [],
                Recovery: new(Chance: 10, Percent: 3, MinDamagePercent: 1)),
            // Wizard of Noz Costume and Hat.
            new([[4541, 4543, 8416, 8418], [4540, 4542, 8415, 8417]], [Speed(1)]),
            // Pumpkin Witch/Pumpkin Knight Costume, then Hat, with the Wings.
            new([[4552, 4553, 8421, 8422], PumpkinWings], [ChampionExperience(20)]),
            new([[4554, 4555, 8423, 8424], PumpkinWings], [Speed(1)]),
            // Death Lancer Skullcap and Rib Cage, then with the Murderwings.
            new([LancerSkullcap, LancerRibCage], [new(BCardEffect.IncreaseDamageVsSealed, 5, 10)]),
            new([LancerSkullcap, LancerRibCage, [4571, 4572, 8435, 8436]], [Speed(1), InflictsOnAttack(2, HandOfDeath)]),
            // Wonderland Costume and Headwear.
            new([[4576, 4577, 8439, 8440], [4578, 4579, 8441, 8442]], [Attack(5), Speed(1)]),
            // The first Honeybee Crown (30 Days) with any Honeybee Wings.
            new([[4597, 8455], [4599, 4600, 8457, 8458, .. HoneybeeWings]], [Speed(1)]),
            // Honeybee Crown, Costume, then Shades, with the Wings.
            new([[4605, 4606, 8463, 8464], HoneybeeWings], [InflictsOnAttack(3, Shock)]),
            new([[4603, 4604, 8461, 8462], HoneybeeWings], [ChampionExperience(15)]),
            new([[4609, 4610, 8467, 8468], HoneybeeWings], [new(BCardEffect.DebuffResistanceNeverBadEffectChance, 4, 10)]),
            // Plague Doctor/Nurse Costume and Mask/Hat.
            new([[4659, 4660, 8475, 8476], [4615, 4616, 8473, 8474]],
                [ChampionExperience(20), Speed(1), ReceivesOnAttack(8, DoctorsPrescription)]),
            // Rocketeer Costume, then Headset, with the Wings.
            new([[4678, 4679, 8490, 8491], RocketeerWings], [ChampionExperience(30)]),
            new([[4680, 4681, 8488, 8489], RocketeerWings], [Speed(1)]),
            // Any of the Rafting, Sailing, Scuba and Snorkelling suits with any of their hats.
            new([
                    [4784, 4785, 4786, 4787, 4788, 4789, 4790, 4791, 8494, 8495, 8496, 8497, 8498, 8499, 8500, 8501],
                    [4792, 4793, 4794, 4795, 4796, 4797, 4798, 4799, 8502, 8503, 8504, 8505, 8506, 8507, 8508, 8509],
                ],
                [ChampionExperience(30), new(BCardEffect.IncreaseDamageVsHigherLevelMonster, 10, 30)]),
            // Skeleton Costume and Mask.
            new([[8517, 8518, 8525, 8526], [8519, 8520, 8527, 8528]], [new(BCardEffect.ItemExpIncreased, 30), Attack(5)]),
            // Dino Costume, then Cuddly Dino Head, with the Wings.
            new([[8563, 8564, 8572, 8573], DinoWings], [ChampionExperience(30)]),
            new([[8565, 8566, 8574, 8575], DinoWings], [Attack(5), Speed(1)]),
            // Creepy Monk Costume and Headgear.
            new([[8679, 8680, 8683, 8684], [8681, 8682, 8685, 8686]],
                [Speed(1), ChampionExperience(55), InflictsOnAttack(2, SlightHorror)]),
            // Easter Monarch Costume and Crown.
            new([[8706, 8707], [8708, 8709]], [ChampionExperience(55), Speed(1), ReceivesOnAttack(8, EggcentricCrown)]),
            // Tiny Terror Costume and Hood.
            new([[8756, 8757], [8758, 8759]], [ChampionExperience(60), ReceivesOnAttack(8, TerrorTime), Speed(1)]),
            // Pharaoh Costume, then Nemes Headdress, with the Nekhbet Wings.
            new([[8782, 8783], NekhbetWings], [ReceivesOnAttack(5, PharaohsBlessing)]),
            new([[8784, 8785], NekhbetWings], [Speed(1), new(BCardEffect.IncreaseFairyElement, 7)]),
            // Dimensionite Bracelet, Ring and Necklace.
            new([[8850], [8853], [8856]], [Attack(3)]),
            // Spirit Guide Costume and Hat.
            new([[8859, 8860], [8861, 8862]],
            [
                ChampionExperience(50), new(BCardEffect.IncreaseFairyElementOnAttack, 10, 60), Speed(1),
                InflictsOnAttack(5, Possession), ReceivesOnAttack(8, SpiritualBlessing),
            ]),
            // Dimensional Apostle Costume, then Halo, with the Wings.
            new([[8883, 8884], ApostleWings], [ReceivesOnAttack(8, OminousPrayer), ChampionExperience(50)]),
            new([[8885, 8886], ApostleWings], [ChampionExperience(20), Speed(1)]),
            // Winter Wonderland Costume and Hat.
            new([[8927, 8928], [8929, 8930]],
                [ReceivesOnAttack(8, MagicalSnowflake), ChampionExperience(80), Speed(1)],
                Splash: new(Chance: 5, IcySnowball, Percent: 50, Radius: 3)),
        ];

        private static EquipmentSetEffect Speed(int value) => new(BCardEffect.MoveMovementSpeedIncreased, value);

        private static EquipmentSetEffect Attack(int percent) => new(BCardEffect.ItemAttackIncreased, percent);

        private static EquipmentSetEffect ChampionExperience(int percent) => new(BCardEffect.IncreaseHeroXpReceived, percent);

        private static EquipmentSetEffect InflictsOnAttack(int chance, short card) =>
            new(BCardEffect.ChanceCausingXBuffOnEnemyOnAttack, chance, card);

        private static EquipmentSetEffect ReceivesOnAttack(int chance, short card) =>
            new(BCardEffect.ChanceReceivingXBuffOnAttack, chance, card);
    }

    public sealed record EquipmentSetBonus(IReadOnlyList<short[]> Pieces, IReadOnlyList<EquipmentSetEffect> Effects,
        EquipmentSetRecovery? Recovery = null, EquipmentSetSplash? Splash = null);

    // Neither has a BCard.dat line, so they are kept on the set itself.
    public sealed record EquipmentSetRecovery(byte Chance, byte Percent, byte MinDamagePercent);

    public sealed record EquipmentSetSplash(byte Chance, short CardId, byte Percent, byte Radius);

    public sealed record EquipmentSetEffect(BCardEffect Effect, int FirstData, int SecondData = 0);
}
