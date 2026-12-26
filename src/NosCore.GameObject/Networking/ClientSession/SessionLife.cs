//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading;
using NosCore.GameObject.Infrastructure;
using Stateless;
using Stateless.Reflection;

namespace NosCore.GameObject.Networking.ClientSession
{
    // Where a connection stands. A move that is not listed here is refused and changes nothing. A disconnect
    // that gave up on the packet lock can cross a hand-over, so moves take turns, and whichever comes
    // first the session ends up handed over.
    public sealed class SessionLife
    {
        private readonly Lock _moving = new();
        private readonly StateMachine<SessionState, SessionTrigger> _machine;
        private volatile SessionState _state = SessionState.SigningIn;

        public SessionLife()
        {
            _machine = new StateMachine<SessionState, SessionTrigger>(() => _state, state => _state = state);

            _machine.Configure(SessionState.SigningIn)
                .Permit(SessionTrigger.AskForCode, SessionState.AwaitingCode)
                .Permit(SessionTrigger.SignIn, SessionState.ChoosingCharacter)
                .Permit(SessionTrigger.Close, SessionState.Closing);

            _machine.Configure(SessionState.AwaitingCode)
                .Permit(SessionTrigger.SignIn, SessionState.ChoosingCharacter)
                .Permit(SessionTrigger.Close, SessionState.Closing);

            _machine.Configure(SessionState.ChoosingCharacter)
                .Permit(SessionTrigger.SelectCharacter, SessionState.LoadingCharacter)
                .Permit(SessionTrigger.Close, SessionState.Closing);

            _machine.Configure(SessionState.LoadingCharacter)
                .Permit(SessionTrigger.FinishLoading, SessionState.EnteringGame)
                .Permit(SessionTrigger.Close, SessionState.Closing);

            _machine.Configure(SessionState.EnteringGame)
                .Permit(SessionTrigger.StartGame, SessionState.Arriving)
                .Permit(SessionTrigger.Close, SessionState.Closing)
                .Permit(SessionTrigger.HandOver, SessionState.HandedOver);

            _machine.Configure(SessionState.Arriving)
                .Permit(SessionTrigger.ShowMap, SessionState.ReceivingLists)
                .Permit(SessionTrigger.Close, SessionState.Closing)
                .Permit(SessionTrigger.HandOver, SessionState.HandedOver);

            _machine.Configure(SessionState.ReceivingLists)
                .Permit(SessionTrigger.Arrive, SessionState.InGame)
                .Permit(SessionTrigger.Close, SessionState.Closing)
                .Permit(SessionTrigger.HandOver, SessionState.HandedOver);

            _machine.Configure(SessionState.InGame)
                .Permit(SessionTrigger.Close, SessionState.Closing)
                .Permit(SessionTrigger.HandOver, SessionState.HandedOver);

            _machine.Configure(SessionState.Closing)
                .Permit(SessionTrigger.HandOver, SessionState.HandedOver);
        }

        public SessionState State => _state;

        public StateMachineInfo Moves => _machine.GetInfo();

        public bool TryFire(SessionTrigger trigger)
        {
            lock (_moving)
            {
                return _machine.TryFire(trigger);
            }
        }
    }
}
