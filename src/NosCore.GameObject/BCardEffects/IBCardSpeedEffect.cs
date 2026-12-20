//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// What a carried card line does to its holder's movement speed.
public interface IBCardSpeedEffect
{
    static abstract void Apply(in BCardLineContext<SpeedTotals> context);
}
