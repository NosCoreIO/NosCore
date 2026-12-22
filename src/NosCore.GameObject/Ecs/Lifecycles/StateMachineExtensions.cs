//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Stateless;

namespace NosCore.GameObject.Ecs.Lifecycles;

public static class StateMachineExtensions
{
    // False when the move is not allowed from the current state, which is then left as it is.
    public static bool TryFire<TState, TTrigger>(this StateMachine<TState, TTrigger> machine, TTrigger trigger)
        where TState : notnull
        where TTrigger : notnull
    {
        if (!machine.CanFire(trigger))
        {
            return false;
        }

        machine.Fire(trigger);
        return true;
    }
}
