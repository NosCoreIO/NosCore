//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

// What a card line gives back to its holder for the damage they take.
public interface IBCardDamageTakenEffect
{
    static abstract void Apply(in BCardLineContext<HitRecoveryTotals> context);
}
