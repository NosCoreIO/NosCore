//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// What a card line held by someone who is hit sends back to the attacker.
public interface IBCardReflectEffect
{
    static abstract void Apply(in BCardLineContext<ReflectTotals> context);
}
