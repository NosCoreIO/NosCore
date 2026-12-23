//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Services.BattleService;

public interface ILastingEffectService
{
    /// <summary>What an entity carries whatever cards are on it: a player's gear, medals, training and family
    /// bonuses, a NosMate's share of its owner's, or a monster's own effects.</summary>
    LastingEffects Of(IAliveEntity entity);
}

// Lines holds every effect line, the gear's included.
public readonly record struct LastingEffects(EquipmentStats Gear, IReadOnlyList<BCardDto> Lines);
