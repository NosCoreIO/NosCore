//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// What a buff's card line does to its bearer each time its interval comes due.
public interface IBCardPulseEffect
{
    static abstract void Apply(in BCardPulseContext context);
}
