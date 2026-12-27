//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BaseCampService;

public interface IBaseCampService
{
    // Also while the side's first camp is being planted.
    bool HasCamp(FactionType faction);

    // Where the side's teleport scrolls lead, once its camp is built.
    (Guid MapInstanceId, short X, short Y)? FinishedCamp(FactionType faction);

    // The camp a flag builds where its user stands, or null when there is no such camp or the side is planting another.
    // Nobody else on that side can plant one until EndPlanAsync.
    BaseCampDto? Plan(PlayerComponentBundle builder, short campVNum);

    Task<bool> StoreAsync(BaseCampDto plan);

    // Replaces any camp the side already has.
    Task BuildAsync(BaseCampDto plan);

    Task EndPlanAsync(BaseCampDto plan);

    // Puts the camps back that stood when the last server stopped, with full HP.
    Task RestoreAsync();

    // True when the monster was a side's camp.
    Task<bool> CampFellAsync(MonsterComponentBundle monster);
}
