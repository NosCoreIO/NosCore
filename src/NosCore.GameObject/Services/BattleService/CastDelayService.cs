//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.BattleService;

public sealed class CastDelayService(TimeProvider time) : ICastDelayService, ISingletonService
{
    public Task WaitAsync(Duration castTime) => Task.Delay(castTime.ToTimeSpan(), time);
}
