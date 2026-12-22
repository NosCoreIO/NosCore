//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.MovementService;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A companion with nobody to fight stays at its character's side, and gives up a fight that would leave the character behind.
public sealed class CompanionBehaviour(IChasePathService chasePath, IAggroService aggroService) : IMonsterBehaviour
{
    private const int FurthestFight = 20;
    private const int Beside = 2;

    public int Order => 450;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (entity is not MonsterComponentBundle companion || !companion.IsCompanion() || companion.Summoner() is not { } character)
        {
            return BehaviourOutcome.PassOn(target);
        }

        var cells = WalkPath.Steps(companion.PositionX, companion.PositionY, character.PositionX, character.PositionY);
        if (target != null)
        {
            if (cells <= FurthestFight)
            {
                return BehaviourOutcome.PassOn(target);
            }

            aggroService.Clear(companion);
            companion.OrderedSkill = null;
        }

        if (cells > Beside)
        {
            await chasePath.StepTowardAsync(companion, character.PositionX, character.PositionY, Beside,
                ChaseBehaviour.ChaseSpeed(companion.Speed));
        }

        return BehaviourOutcome.Driven;
    }
}
