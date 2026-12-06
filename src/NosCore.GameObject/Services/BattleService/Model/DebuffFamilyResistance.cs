//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.BattleService.Model;

// Percentage points taken off the chance of a bad card of one of these groups landing, up to the
// given card level.
public readonly record struct DebuffFamilyResistance(IReadOnlyList<short> Groups, byte MaxLevel, int Percent)
{
    public bool Covers(CardDto card)
    {
        if (card.Level > MaxLevel)
        {
            return false;
        }

        for (var i = 0; i < Groups.Count; i++)
        {
            if (Groups[i] == card.GroupId)
            {
                return true;
            }
        }

        return false;
    }
}
