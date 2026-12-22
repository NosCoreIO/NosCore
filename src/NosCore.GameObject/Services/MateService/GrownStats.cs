//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.MateService;

// What a monster kind that grows as a pet does is worth at a level.
public sealed record GrownStats(int MaxHp, int MaxMp, short DamageMinimum, short DamageMaximum, short Concentrate,
    short CloseDefence, short DistanceDefence, short MagicDefence, short Dodge);
