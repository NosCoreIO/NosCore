//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public sealed class HeldEffectService(IBuffService buffService, ILastingEffectService lastingEffects) : IHeldEffectService
{
    public IReadOnlyList<BCardDto> Of(IAliveEntity entity) =>
        [.. buffService.GetActiveBuffs(entity).SelectMany(b => b.BCards), .. lastingEffects.Of(entity).Lines];
}
