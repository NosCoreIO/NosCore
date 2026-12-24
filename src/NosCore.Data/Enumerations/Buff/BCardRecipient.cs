//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Buff
{
    // Who the effect of a monster or an item lands on.
    public enum BCardRecipient : byte
    {
        None = 0,
        // Whoever its holder fights.
        Enemy = 1,
        // The monster itself, or the item's wearer.
        Caster = 2
    }
}
