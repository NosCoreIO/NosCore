//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Ecs.Extensions
{
    // Every HP and MP percentage rounds down, but a blow and the selected target count in whole hundredths of the
    // maximum: 641 HP out of 680 is 106 hundredths of 6 HP, and a maximum below 100 HP has no hundredths at all.
    public static class BarPercentages
    {
        private const int Full = 100;

        public static int Mp(int current, int maximum) => Percent(current, maximum);

        public static int PartyHp(int current, int maximum) => Math.Max(1, Percent(current, maximum));

        public static int SelectedHp(int current, int maximum) =>
            maximum < Full ? 0 : Math.Clamp(Hundredths(current, maximum), 1, Full);

        public static byte StruckHp(int current, int maximum, bool isAlive) => (isAlive, maximum) switch
        {
            (false, _) => 0,
            (_, < Full) => 1,
            _ => (byte)Math.Clamp(Hundredths(current, maximum), 1, byte.MaxValue),
        };

        private static int Percent(int current, int maximum) => maximum > 0 ? (int)((long)current * Full / maximum) : 0;

        private static int Hundredths(int current, int maximum) => current / (maximum / Full);
    }
}
