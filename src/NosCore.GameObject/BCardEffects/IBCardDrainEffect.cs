//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// What a card line of the attacker takes from the target on a hit.
public interface IBCardDrainEffect
{
    static abstract void Apply(in BCardLineContext<DrainTotals> context);
}
