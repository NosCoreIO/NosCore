//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.ImprovementRules
{
    // What can be true of a piece of gear that some improvement minds. When several stand in the way, the first one
    // here gives the answer.
    public enum GearCondition : byte
    {
        LookChanged,
        Timed,
        Limited,
        Untradable,
        Unbound,
        Ordinary,
        BoundToAnother,
        PartnerGear,
        Champion,
        FixedLevel,
        SoulDestroyed,
        RuneDamaged,
        RuneDissolved,
        ShellDissolved,
        Overcharged,
        Restored,
        EffectLocked,
        HasOptions,
        HasRunes,
        CombinesOnlyWithItself,
    }
}
