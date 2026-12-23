//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// Keeps a Sun Wolf with its owner between fights, and puts it within reach for a skill its owner ordered.
public sealed class SunWolfBehaviour(IAggroService aggroService, IChasePathService chasePath, ISkillCatalog skills) : IMonsterBehaviour
{
    private const int FollowDistance = 3;
    private const int LeftBehindDistance = 16;
    private const int LeapDistance = 3;

    private const int LeapEffect = 626;

    // After the target is known, and before the wolf could pick a fight of its own.
    public int Order => 350;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (entity is not NpcComponentBundle wolf || !wolf.IsSunWolf())
        {
            return BehaviourOutcome.PassOn(target);
        }

        if (wolf.Summoner() is not { } owner)
        {
            return BehaviourOutcome.Driven;
        }

        if (Steps(wolf, owner) > LeftBehindDistance)
        {
            aggroService.Clear(wolf);
            wolf.ForgetOrder();
            wolf.ChasePath = null;
            var (x, y) = CellBeside(wolf, owner);
            await wolf.TeleportAsync(x, y);
            return BehaviourOutcome.Driven;
        }

        await RestLikeAsync(wolf, sitting: target == null && owner.IsSitting);
        if (target == null)
        {
            wolf.ForgetOrder();
            if (!wolf.IsSitting && Steps(wolf, owner) > FollowDistance)
            {
                await chasePath.StepTowardAsync(wolf, owner.PositionX, owner.PositionY, cellsToLeave: 1, wolf.Speed);
            }

            return BehaviourOutcome.Driven;
        }

        if (wolf.OrderedSkillVNum() is { } ordered && skills.GetSkill(ordered) is { } skill && wolf.Speed > 0)
        {
            await CloseInAsync(wolf, target, skill);
        }

        return BehaviourOutcome.PassOn(target);
    }

    // A dash says where it lands in the blow itself; any other skill is preceded by a leap.
    private static async Task CloseInAsync(NpcComponentBundle wolf, IAliveEntity target, SkillDto skill)
    {
        var distance = Steps(wolf, target);
        if (skill.Type == SkillInfo.DashType)
        {
            if (distance > 1 && distance <= skill.Range)
            {
                (wolf.PositionX, wolf.PositionY) = CellBeside(wolf, target);
                wolf.ChasePath = null;
            }

            return;
        }

        if (distance < LeapDistance)
        {
            return;
        }

        var (x, y) = CellBeside(wolf, target);
        wolf.ChasePath = null;
        await wolf.TeleportAsync(x, y);
        await wolf.MapInstance.SendPacketAsync(wolf.GenerateEff(LeapEffect));
    }

    private static async Task RestLikeAsync(NpcComponentBundle wolf, bool sitting)
    {
        if (wolf.IsSitting == sitting)
        {
            return;
        }

        wolf.IsSitting = sitting;
        await wolf.MapInstance.SendPacketAsync(wolf.GenerateRest());
    }

    // The walkable cell around the entity nearest to the wolf.
    private static (short X, short Y) CellBeside(NpcComponentBundle wolf, IAliveEntity entity)
    {
        var map = wolf.MapInstance.Map;
        (short X, short Y) best = (entity.PositionX, entity.PositionY);
        var bestDistance = int.MaxValue;
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                var (x, y) = ((short)(entity.PositionX + dx), (short)(entity.PositionY + dy));
                var (awayX, awayY) = (wolf.PositionX - x, wolf.PositionY - y);
                var distance = awayX * awayX + awayY * awayY;
                if ((dx == 0 && dy == 0) || distance >= bestDistance || !map.IsWalkable(x, y))
                {
                    continue;
                }

                best = (x, y);
                bestDistance = distance;
            }
        }

        return best;
    }

    private static int Steps(IAliveEntity one, IAliveEntity other) =>
        Math.Max(Math.Abs(one.PositionX - other.PositionX), Math.Abs(one.PositionY - other.PositionY));
}
