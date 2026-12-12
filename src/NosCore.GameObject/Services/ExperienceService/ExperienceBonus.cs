//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.ExperienceService
{
    // Percentages added to what a character earns. Job experience also takes the experience bonus.
    // NoExperience (129/31) zeroes every kind of experience but leaves reputation alone.
    public readonly record struct ExperienceBonus(int Experience, int JobExperience, int HeroExperience, int Reputation,
        bool NoExperience = false, int FairyExperience = 0)
    {
        public int ApplyToFairyExperience(int amount) => NoExperience ? 0 : (int)Apply(amount, FairyExperience);

        public long ApplyToExperience(long amount) => NoExperience ? 0 : Apply(amount, Experience);

        public long ApplyToJobExperience(long amount) => NoExperience ? 0 : Apply(amount, Experience + JobExperience);

        public long ApplyToHeroExperience(long amount) => NoExperience ? 0 : Apply(amount, HeroExperience);

        public long ApplyToReputation(long amount) => Apply(amount, Reputation);

        private static long Apply(long amount, int percent) => amount * Math.Max(0, 100 + percent) / 100;
    }
}
