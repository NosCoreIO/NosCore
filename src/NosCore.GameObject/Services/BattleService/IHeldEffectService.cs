//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public interface IHeldEffectService
{
    /// <summary>Every effect line in force on an entity: its lasting ones and those of the cards on it.</summary>
    IReadOnlyList<BCardDto> Of(IAliveEntity entity);
}
