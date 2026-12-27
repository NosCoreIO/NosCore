//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.Parser.Parsers
{
    // Cards whose effect rows leave out an effect the card has, added unless Card.dat already lists it.
    public static class CardEffects
    {
        public static readonly IReadOnlyDictionary<short, SkillFollowUp[]> ByCardId = new Dictionary<short, SkillFollowUp[]>
        {
            // Sleep ends with the first hit its bearer takes.
            [36] = [new(BCardEffect.BuffEndsAfterHitCount, 1, 36)],
            [131] = [new(BCardEffect.IncreaseFairyElement, 30, 0)],
            // The first attack out of an Ambush turns it into the seven seconds of the Ambush Raid.
            [559] = [new(BCardEffect.SniperAttackProduceChance, 100, 560)],
            // Magical Fetters break with the first blow that hurts, which opens the five element skills to their bearer.
            [608] =
            [
                new(BCardEffect.BuffEndsAfterHitCount, 1, 608),
                new(BCardEffect.MeditationSkillCausingChance, 100, 1191),
                new(BCardEffect.MeditationSkillCausingChance, 100, 1192),
                new(BCardEffect.MeditationSkillCausingChance, 100, 1193),
                new(BCardEffect.MeditationSkillCausingChance, 100, 1194),
                new(BCardEffect.MeditationSkillCausingChance, 100, 1195),
            ],
            // Call of the Wild brings a fallen Sun Wolf back.
            [909] = [new(BCardEffect.BossMonstersSkillSunWolfResurrected, 100, 0)],
        };
    }
}
