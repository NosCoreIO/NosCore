//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using Stateless;

namespace NosCore.GameObject.Services.MateService;

// Where a pet or partner stands with its owner. The state is on the mate; a move that is not listed here
// is refused and changes nothing.
public static class MateLife
{
    public static StateMachine<MateState, MateTrigger> Of(Mate mate, Instant? revivesAt = null)
    {
        var life = new StateMachine<MateState, MateTrigger>(() => mate.State, state => Enter(mate, state, revivesAt));

        life.Configure(MateState.Home)
            .Permit(MateTrigger.Join, MateState.WithOwner);

        life.Configure(MateState.WithOwner)
            .Permit(MateTrigger.KnockOut, MateState.Recovering)
            .Permit(MateTrigger.GoHome, MateState.Home);

        life.Configure(MateState.Recovering)
            .Permit(MateTrigger.Recover, MateState.WithOwner)
            .Permit(MateTrigger.GoHome, MateState.Home);

        return life;
    }

    public static bool TryJoin(this Mate mate) => Of(mate).TryFire(MateTrigger.Join);

    public static bool TryKnockOut(this Mate mate, Instant revivesAt, int revivalHealth = 100)
    {
        if (!Of(mate, revivesAt).TryFire(MateTrigger.KnockOut))
        {
            return false;
        }

        mate.Hp = 0;
        mate.RevivalHealth = revivalHealth;
        return true;
    }

    public static bool TryRecover(this Mate mate) => Rested(mate, MateTrigger.Recover);

    // A mate sent home while it recovers is rested by the time its owner sees it again.
    public static bool TryGoHome(this Mate mate) => mate.State == MateState.Recovering
        ? Rested(mate, MateTrigger.GoHome)
        : Of(mate).TryFire(MateTrigger.GoHome);

    private static bool Rested(Mate mate, MateTrigger trigger)
    {
        if (!Of(mate).TryFire(trigger))
        {
            return false;
        }

        mate.Refill();
        return true;
    }

    private static void Enter(Mate mate, MateState state, Instant? revivesAt)
    {
        mate.IsTeamMember = state != MateState.Home;
        mate.RevivesAt = state == MateState.Recovering ? revivesAt : null;
    }
}
