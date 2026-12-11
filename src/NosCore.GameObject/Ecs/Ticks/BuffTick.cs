//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(140)]
public sealed class BuffTick(IBuffService buffs, IVitalityService vitality, IBattleStatsProvider battleStats,
    ISpeedCalculationService speedCalculation, IHeatService heat) : IMapTick
{
    private readonly BuffSystem _system = new();
    private readonly List<(Entity Entity, VisualType VisualType)> _due = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        var world = map.EcsWorld;
        _due.Clear();
        _system.FindDue(world, now, _due);
        foreach (var (entity, visualType) in _due)
        {
            try
            {
                switch (visualType)
                {
                    case VisualType.Monster:
                        await buffs.TickAsync(new MonsterComponentBundle(entity, world));
                        break;
                    case VisualType.Npc when world.TryGetComponent<MateStateComponent>(entity) != null:
                        await buffs.TickAsync(new MateComponentBundle(entity, world));
                        break;
                    case VisualType.Npc:
                        await buffs.TickAsync(new NpcComponentBundle(entity, world));
                        break;
                    case VisualType.Player:
                        await TickPlayerAsync(new PlayerComponentBundle(entity, world));
                        break;
                }
            }
            catch (Exception e)
            {
                map.LogEntityFailure(e, $"{visualType} buffs", world.TryGetComponent<EntityIdentityComponent>(entity)?.VisualId ?? 0);
            }
        }
    }

    private async Task TickPlayerAsync(PlayerComponentBundle character)
    {
        var expired = await buffs.TickAsync(character);
        if (expired.Count == 0)
        {
            return;
        }

        await vitality.RefreshAndNotifyAsync(character);
        await character.SendPacketAsync(character.GenerateSc(battleStats));
        if (character.IsVehicled)
        {
            character.Speed = speedCalculation.CalculateSpeed(character);
            await character.SendPacketAsync(character.GenerateCond());
        }

        await heat.RefreshAsync(character);
    }
}
