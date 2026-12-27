//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.BattleService.Model;

// Percentage points taken off the chance of a bad card of this family landing, up to the given card level.
// Without a family it covers every bad card.
public readonly record struct DebuffFamilyResistance(DebuffFamily? Family, byte MaxLevel, int Percent)
{
    public bool Covers(CardDto card) => (Family == null || card.DebuffFamily == Family) && card.Level <= MaxLevel;
}
