//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// A line that gives FirstData percent chance, when Trigger happens to its holder, to put the card
// SecondData names on whoever Trigger says.
public interface IBCardOnHitEffect
{
    static abstract OnHitTrigger Trigger { get; }
}
