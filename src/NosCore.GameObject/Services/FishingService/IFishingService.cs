//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.FishingService;

public interface IFishingService
{
    // Tells the player why the line cannot be cast or reeled in here and now. False for any other skill.
    Task<bool> RefusesAsync(PlayerComponentBundle character, SkillDto skill);

    // Runs the cast of a skill, then casts the line or reels it in when the skill does so.
    Task<bool> CastAsync(PlayerComponentBundle character, SkillDto? skill, Func<Task<bool>> cast);

    // Has a fish bite when it is due, and takes the line back in when its time is up.
    Task TickAsync(PlayerComponentBundle character, Instant now);
}
