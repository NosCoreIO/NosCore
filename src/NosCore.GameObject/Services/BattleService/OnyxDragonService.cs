//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.BattleService;

public interface IOnyxDragonService
{
    // Shows the Onyx Dragon whose extra blow the hit already took from the target.
    Task StrikeAsync(IAliveEntity attacker, IAliveEntity target, SkillInfo skill, int damage);
}

public sealed class OnyxDragonService(INpcMonsterCatalog npcMonsters, TimeProvider time) : IOnyxDragonService, ISingletonService
{
    private const short Offset = 2;
    private static readonly TimeSpan StrikeDelay = TimeSpan.FromMilliseconds(350);

    public Task StrikeAsync(IAliveEntity attacker, IAliveEntity target, SkillInfo skill, int damage)
    {
        if (attacker.MapInstance is not { } map
            || npcMonsters.GetNpcMonster(MonsterRole.OnyxDragon) is not { } onyx)
        {
            return Task.CompletedTask;
        }

        return attacker.OnMapAsync(async () =>
        {
            var x = (short)(attacker.PositionX + Offset);
            var y = (short)(attacker.PositionY + Offset);
            var dragon = map.SpawnMonster(onyx, x, y, false, false);
            await map.SendPacketAsync(new GuriPacket
            {
                Type = GuriPacketType.OnyxDragon,
                Argument = 1,
                EntityId = attacker.VisualId,
                Value = (uint)x,
                SecondValue = (uint)y,
            });
            await map.SendPacketAsync(dragon.GenerateIn());
            // Only drawn: dead, it is neither attacked nor driven by the monster AI.
            dragon.IsAlive = false;
            _ = StrikeLaterAsync(map, dragon, target, skill, damage);
        });
    }

    private async Task StrikeLaterAsync(MapInstance map, MonsterComponentBundle dragon, IAliveEntity target,
        SkillInfo skill, int damage)
    {
        try
        {
            await Task.Delay(StrikeDelay, time);
            await map.Executor.RunAsync(async () =>
            {
                // A target who has left can no longer be read, and the dragon still has to go.
                if (BuffVitals.IsOn(target, map))
                {
                    await map.SendPacketAsync(new SuPacket
                    {
                        VisualType = dragon.VisualType,
                        VisualId = dragon.VisualId,
                        TargetVisualType = target.VisualType,
                        TargetId = target.VisualId,
                        SkillCooldown = 0,
                        SkillEffect = skill.Effect,
                        PositionX = -1,
                        PositionY = -1,
                        TargetIsAlive = target.IsAlive,
                        HpPercentage = BarPercentages.StruckHp(target.Hp, target.MaxHp, target.IsAlive),
                        Damage = (uint)damage,
                        HitMode = SuPacketHitMode.SuccessAttack,
                        SkillTypeMinusOne = 0,
                        TargetCurrentHp = target.Hp,
                        TargetMaxHp = target.MaxHp,
                    });
                }

                var leave = dragon.GenerateOut();
                map.RemoveMonster(dragon);
                await map.SendPacketAsync(leave);
            });
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }
}
