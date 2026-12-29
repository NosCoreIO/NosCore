//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.StandingCards;

/// <summary>Cards a character holds for as long as something about them is true.</summary>
public interface IStandingCardRule
{
    /// <summary>Whether the card also appears on the buff bar with the character as its caster.</summary>
    bool UsesBuffIcon => false;

    /// <summary>Whether that card only comes from this rule, so it goes once it is no longer due.</summary>
    bool Owns(short cardId);

    IEnumerable<short> CardsDue(PlayerComponentBundle character, IReadOnlySet<short> held);
}
