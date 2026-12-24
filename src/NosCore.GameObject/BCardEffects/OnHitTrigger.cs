//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects;

public enum OnHitTrigger
{
    // On the opponent, when the holder lands a hit.
    EnemyWhenHitting,
    EnemyWhenHittingWithMainWeapon,
    EnemyWhenHittingWithSecondaryWeapon,

    // On the holder, when the holder lands a hit.
    SelfWhenHitting,
    SelfWhenHittingWithMainWeapon,
    SelfWhenHittingWithSecondaryWeapon,

    // On the holder, when a hit lands on the holder.
    SelfWhenHit,
    SelfWhenHitByDarkness,
    SelfWhenHitBySunWolf,

    // On the attacker, when a hit lands on the holder.
    AttackerWhenHit,

    // On the holder, when the holder dodges.
    SelfWhenDodging,
}
