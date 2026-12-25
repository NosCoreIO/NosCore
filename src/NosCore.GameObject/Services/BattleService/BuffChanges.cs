//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// The events a card raises as it starts or ends, for whatever it changes about its bearer.
public static class BuffChanges
{
    public static async Task RaiseAsync(IGameEventDispatcher gameEvents, IAliveEntity target, BuffInstance buff)
    {
        if (buff.BCards.Any(b => b.Effect() is BCardEffect.SpecialAttackNoAttack or BCardEffect.MoveMovementImpossible
                or BCardEffect.MoveMovementSpeedIncreased or BCardEffect.MoveMovementSpeedDecreased
                or BCardEffect.MoveMoveSpeedIncreased or BCardEffect.MoveMoveSpeedDecreased
                or BCardEffect.RainbowBattleDamageAndSpeedBoost or BCardEffect.RainbowBattleDamageAndSpeedReduced
                or BCardEffect.SummonedMonsterAttackMovementSpeedCapped or BCardEffect.SummonedMonsterAttackMovementSpeedCappedNegated)
            || buff.BCards.Any(b => Hiding.Hides(b.Effect())))
        {
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(target));
        }

        if (buff.BCards.Any(b => b.Effect() is BCardEffect.IncreaseFairyElement or BCardEffect.DecreaseFairyElement))
        {
            await gameEvents.RaiseAsync(new FairyLookChangedEvent(target));
        }

        if (buff.BCards.Any(b => Hiding.Hides(b.Effect()) || b.Effect() == Hiding.HalfHides))
        {
            await gameEvents.RaiseAsync(new HiddenChangedEvent(target));
        }

        if (buff.BCards.Any(b => SkillReach.ChangesRange(b.Effect())))
        {
            await gameEvents.RaiseAsync(new AttackRangeChangedEvent(target));
        }

        if (SpecialistStance.HeldBy(buff.BCards) != null)
        {
            await gameEvents.RaiseAsync(new StanceChangedEvent(target));
        }
    }
}
