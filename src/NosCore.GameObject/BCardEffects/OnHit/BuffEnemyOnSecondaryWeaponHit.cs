//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.OnHit;

[HandlesBCard(BCardEffect.SpecialEffects2SecondaryWeaponCausingChance)]
public sealed class BuffEnemyOnSecondaryWeaponHit : IBCardOnHitEffect
{
    public static OnHitTrigger Trigger => OnHitTrigger.EnemyWhenHittingWithSecondaryWeapon;
}
