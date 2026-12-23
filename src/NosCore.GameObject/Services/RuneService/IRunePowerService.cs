//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.RuneService;

public interface IRunePowerService
{
    // Rolls the damaging powers of the attacker's runes for a hit that lands.
    RunePowerHit Roll(IAliveEntity attacker);

    // The chances to knock an opponent back, rolled with the other pushes of a hit.
    IReadOnlyList<BCardDto> GetKnockBacks(IAliveEntity attacker);
}

// The damage the powers add to the hit, and the cards they put on whoever survives it.
public readonly record struct RunePowerHit(int Damage, IReadOnlyList<BCardDto> Cards)
{
    public static readonly RunePowerHit None = new(0, []);
}
