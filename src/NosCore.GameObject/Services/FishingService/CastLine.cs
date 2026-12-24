//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NodaTime;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.FishingService;

/// <summary>A line in the water.</summary>
/// <param name="Hooked">The fish on the line, once one has bitten.</param>
/// <param name="IsReelingIn">The player already pulls, so nothing changes on the line any more.</param>
public sealed record CastLine(FishingGroundDto Ground, short X, short Y, short CardId, Instant BitesAt, Instant EndsAt,
    IReadOnlyList<BCardDto> SkillEffects, FishDto? Hooked = null, bool IsReelingIn = false);
