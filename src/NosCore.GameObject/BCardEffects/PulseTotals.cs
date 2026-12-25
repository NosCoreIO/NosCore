//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects;

// Debuffs is how many bad cards the bearer holds. DrainedHp and DrainedMp are per buff: the caller
// hands them to the buff's caster and clears them before the next buff.
public sealed class PulseTotals(IAliveEntity bearer, int goodBuffs, int debuffs, IRandomProvider random)
{
    public IAliveEntity Bearer { get; } = bearer;

    public int GoodBuffs { get; } = goodBuffs;

    public int Debuffs { get; } = debuffs;

    public long HpGainPercent, HpGainFixed, HpLossFixed, MpGainFixed, DrainedHp, DrainedMp, GaugePoints, SecondGaugePoints;

    public bool SpeedChanged;

    public bool DrawsAttention;

    // Shares of the MP left, taken one after the other.
    public List<int>? MpLosses;

    public long Successes(long times, int percent)
    {
        long successes = 0;
        for (var i = 0; i < times; i++)
        {
            if (random.RollsPercent(percent))
            {
                successes++;
            }
        }

        return successes;
    }
}
