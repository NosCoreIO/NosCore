//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects;

// Times is how many intervals of the line came due since the last pulse.
public readonly record struct BCardPulseContext(PulseTotals Totals, BCardDto Card, BuffInstance Buff, long Times, bool Reduces = false);
