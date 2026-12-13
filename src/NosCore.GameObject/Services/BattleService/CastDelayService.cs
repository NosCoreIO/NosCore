//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.BattleService;

// A player's wind-up gives the map back, so the blows that can break it land while it runs.
public sealed class CastDelayService(TimeProvider time) : ICastDelayService, ISingletonService
{
    public Task WaitAsync(Duration castTime) => MapExecutor.StepAwayAsync(() => Task.Delay(castTime.ToTimeSpan(), time));
}
