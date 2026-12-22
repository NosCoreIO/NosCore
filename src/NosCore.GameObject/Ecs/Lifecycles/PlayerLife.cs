//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Infrastructure;
using Stateless;

namespace NosCore.GameObject.Ecs.Lifecycles;

// A player's life, from the killing blow until they stand again. The state itself is on the player's
// components; a move that is not listed here is refused and changes nothing. Moves run on the map's
// executor, so an answer and its timeout never both start a revival.
public static class PlayerLife
{
    public static StateMachine<LifeState, LifeTrigger> Of(PlayerComponentBundle player)
    {
        var life = new StateMachine<LifeState, LifeTrigger>(() => player.Life, state => Enter(player, state));

        life.Configure(LifeState.Alive)
            .Permit(LifeTrigger.Fall, LifeState.Fallen);

        life.Configure(LifeState.Fallen)
            .Permit(LifeTrigger.Ask, LifeState.AwaitingAnswer)
            .Permit(LifeTrigger.Revive, LifeState.Reviving)
            .Permit(LifeTrigger.StandUp, LifeState.Alive);

        life.Configure(LifeState.AwaitingAnswer)
            .Permit(LifeTrigger.Revive, LifeState.Reviving)
            .Permit(LifeTrigger.TimeOut, LifeState.Reviving)
            .Permit(LifeTrigger.StandUp, LifeState.Alive);

        life.Configure(LifeState.Reviving)
            .Permit(LifeTrigger.FailToRevive, LifeState.Fallen)
            .Permit(LifeTrigger.StandUp, LifeState.Alive);

        return life;
    }

    public static bool Fall(this PlayerComponentBundle player) => Of(player).TryFire(LifeTrigger.Fall);

    public static bool TryAskToRevive(this PlayerComponentBundle player, Instant askedAt)
    {
        if (!Of(player).TryFire(LifeTrigger.Ask))
        {
            return false;
        }

        player.ReviveAskedAt = askedAt;
        return true;
    }

    // Only the question asked at that moment times out: the player may have been revived and have
    // fallen again since.
    public static bool TryTimeOut(this PlayerComponentBundle player, Instant askedAt) =>
        player.ReviveAskedAt == askedAt && Of(player).TryFire(LifeTrigger.TimeOut);

    public static bool TryStartReviving(this PlayerComponentBundle player) => Of(player).TryFire(LifeTrigger.Revive);

    public static void FailToRevive(this PlayerComponentBundle player) => Of(player).TryFire(LifeTrigger.FailToRevive);

    // A living player stays as they are and only takes the HP and MP.
    public static void StandUp(this PlayerComponentBundle player, int hp, int mp)
    {
        player.SetVitals(hp, mp);
        player.StandUp();
    }

    public static void StandUp(this PlayerComponentBundle player) => Of(player).TryFire(LifeTrigger.StandUp);

    public static void SetVitals(this PlayerComponentBundle player, int hp, int mp)
    {
        player.Mp = mp;
        player.Hp = hp;
    }

    private static void Enter(PlayerComponentBundle player, LifeState state)
    {
        player.DownState = state == LifeState.Alive ? LifeState.Fallen : state;
        player.IsAlive = state == LifeState.Alive;
    }
}
