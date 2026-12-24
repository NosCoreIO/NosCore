//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.FishingService;

public interface IFishingCatalog
{
    IReadOnlyCollection<FishingGroundDto> Grounds { get; }

    /// <summary>The ground that cell belongs to, or null when nobody can fish from it.</summary>
    FishingGroundDto? FindGround(short mapId, short x, short y);

    FishDto? GetFish(short itemVNum);

    /// <summary>The fish of a ground, one of which is on the line at each bite.</summary>
    IReadOnlyList<(FishDto Fish, int Chance)> FishOf(short groundId);

    /// <summary>What a ground gives on top of the fish.</summary>
    IReadOnlyList<FishingCatchDto> ExtrasOf(short groundId);
}
