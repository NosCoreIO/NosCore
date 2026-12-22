//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using Stateless;
using Stateless.Reflection;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // How far a run has come. A move that is not listed here is refused and changes nothing. Only the run's
    // own triggers move it, one at a time; any thread may read where it stands.
    public sealed class RunLife(bool asksToStart)
    {
        private volatile RunState _state = RunState.Waiting;

        public RunState State => _state;

        // From the moment it is built, so a party member can join before its opener has walked in.
        public bool AwaitsStart => _state == RunState.AwaitingConfirmation || (asksToStart && _state == RunState.Waiting);

        public bool IsOver => _state is RunState.Ending or RunState.Ended or RunState.Abandoned;

        public StateMachineInfo Moves => Machine().GetInfo();

        public bool TryFire(RunTrigger trigger) => Machine().TryFire(trigger);

        private StateMachine<RunState, RunTrigger> Machine()
        {
            var machine = new StateMachine<RunState, RunTrigger>(() => _state, state => _state = state);

            machine.Configure(RunState.Waiting)
                .Permit(RunTrigger.Begin, asksToStart ? RunState.AwaitingConfirmation : RunState.UnderWay)
                .Permit(RunTrigger.End, RunState.Ending)
                .Permit(RunTrigger.Abandon, RunState.Abandoned);

            if (asksToStart)
            {
                machine.Configure(RunState.AwaitingConfirmation)
                    .Permit(RunTrigger.Confirm, RunState.UnderWay)
                    .Permit(RunTrigger.End, RunState.Ending)
                    .Permit(RunTrigger.Abandon, RunState.Abandoned);
            }

            machine.Configure(RunState.UnderWay)
                .Permit(RunTrigger.End, RunState.Ending)
                .Permit(RunTrigger.Abandon, RunState.Abandoned);

            machine.Configure(RunState.Ending)
                .Permit(RunTrigger.ShowEnding, RunState.Ended)
                .Permit(RunTrigger.Abandon, RunState.Abandoned);

            machine.Configure(RunState.Ended)
                .Permit(RunTrigger.Abandon, RunState.Abandoned);

            return machine;
        }
    }
}
