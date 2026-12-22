//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// Flat points and a percentage, for a holder who may be in a Rainbow Battle or hidden.
public sealed class SpeedTotals(bool inRainbowBattle, bool hidden)
{
    public bool InRainbowBattle { get; } = inRainbowBattle;

    public bool Hidden { get; } = hidden;

    public int Bonus, Percent;
}
