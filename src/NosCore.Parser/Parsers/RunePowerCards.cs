//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RuneCarvingService;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Parser.Parsers
{
    // The card each rune power puts on its target, from the rune's first level to its last.
    public static class RunePowerCards
    {
        public static readonly IReadOnlyDictionary<short, (RuneType Power, byte Level)> ByCardId = new Dictionary<RuneType, short[]>
            {
                [RuneType.WeaponApocalypsePower] = [1900, 1901, 1902, 1903, 1904, 1950],
                [RuneType.WeaponReflectionPower] = [1905, 1906, 1907, 1908, 1909, 1951],
                [RuneType.WeaponWolfPower] = [1910, 1911, 1912, 1913, 1914, 1952],
                [RuneType.WeaponExplosionPower] = [1920, 1921, 1922, 1923, 1924, 1954],
                [RuneType.WeaponAgilityPower] = [1925, 1926, 1927, 1928, 1929, 1955],
                [RuneType.WeaponLightningPower] = [1930, 1931, 1932, 1933, 1934, 1956],
                [RuneType.WeaponCursePower] = [1935, 1936, 1937, 1938, 1939, 1957],
                [RuneType.WeaponBearPower] = [1940, 1941, 1942, 1943, 1944, 1958],
                [RuneType.WeaponFrostPower] = [1945, 1946, 1947, 1948, 1949, 1959],
                [RuneType.ArmorCleansingArmourPower] = [1960, 1961, 1962, 1963, 1964, 1965],
                [RuneType.ArmorRegenerationPower] = [1966, 1967, 1968, 1969, 1970, 1971],
                [RuneType.ArmorFlamePower] = [1972, 1973, 1974, 1975, 1976, 1977],
                [RuneType.ArmorPurityPower] = [1978, 1979, 1980, 1981, 1982, 1983],
                [RuneType.ArmorResistancePower] = [1984, 1985, 1986, 1987, 1988, 1989],
                [RuneType.ArmorBloodPower] = [1990, 1991, 1992, 1993, 1994, 1995],
                [RuneType.ArmorConversionPower] = [1996, 1997, 1998, 1999, 1400, 1401],
                [RuneType.ArmorUnyieldingPower] = [1402, 1403, 1404, 1405, 1406, 1407],
                [RuneType.ArmorInstinctPower] = [1408, 1409, 1410, 1411, 1412, 1413],
                [RuneType.ArmorHealingPower] = [1414, 1415, 1416, 1417, 1418, 1419],
            }
            .SelectMany(power => power.Value.Select((card, index) => (card, power.Key, Level: (byte)(index + 1))))
            .ToDictionary(row => row.card, row => (row.Key, row.Level));
    }
}
