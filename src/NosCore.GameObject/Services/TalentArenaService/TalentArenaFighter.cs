//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Infrastructure;
using NosCore.Packets.Enumerations;
using Stateless;
using Stateless.Reflection;

namespace NosCore.GameObject.Services.TalentArenaService;

// One fighter of a match. A move that is not listed here is refused and changes nothing.
public sealed class TalentArenaFighter
{
    private readonly StateMachine<FighterState, FighterTrigger> _life = new(FighterState.Waiting);

    public TalentArenaFighter(TalentArenaSeat seat, ArenaTeamType team)
    {
        Seat = seat;
        Team = team;

        _life.Configure(FighterState.Waiting)
            .Permit(FighterTrigger.Call, FighterState.Called)
            .Permit(FighterTrigger.Fight, FighterState.Fighting)
            .Permit(FighterTrigger.Leave, FighterState.Left);

        _life.Configure(FighterState.Called)
            .Permit(FighterTrigger.Arrive, FighterState.Helping)
            .Permit(FighterTrigger.EndCall, FighterState.Waiting)
            .Permit(FighterTrigger.Fight, FighterState.Fighting)
            .Permit(FighterTrigger.Leave, FighterState.Left);

        _life.Configure(FighterState.Helping)
            .Permit(FighterTrigger.EndCall, FighterState.Waiting)
            .Permit(FighterTrigger.Fight, FighterState.Fighting)
            .Permit(FighterTrigger.Leave, FighterState.Left);

        _life.Configure(FighterState.Fighting)
            .Permit(FighterTrigger.Fall, FighterState.Defeated)
            .Permit(FighterTrigger.Leave, FighterState.Left);

        _life.Configure(FighterState.Defeated)
            .Permit(FighterTrigger.Leave, FighterState.Left);
    }

    public TalentArenaSeat Seat { get; }

    public long CharacterId => Seat.CharacterId;

    public ArenaTeamType Team { get; }

    // Kept from the entry on, for the teammates who are told about a fighter already gone.
    public string Name { get; set; } = string.Empty;

    // Null until the fighter stands on an order tile or the draw gives them a place.
    public byte? Order { get; set; }

    public FighterState State => _life.State;

    public StateMachineInfo Moves => _life.GetInfo();

    public bool IsOut => State is FighterState.Defeated or FighterState.Left;

    public bool IsOnCall => State is FighterState.Called or FighterState.Helping;

    // When a call in progress moves on: the arrival while Called, the way back while Helping.
    public TimeSpan CallMovesOnAt { get; private set; }

    public bool TryCall(TimeSpan arrivesAt) => TryMove(FighterTrigger.Call, arrivesAt);

    public bool TryArrive(TimeSpan endsAt) => TryMove(FighterTrigger.Arrive, endsAt);

    public bool TryFire(FighterTrigger trigger) => _life.TryFire(trigger);

    private bool TryMove(FighterTrigger trigger, TimeSpan movesOnAt)
    {
        if (!TryFire(trigger))
        {
            return false;
        }

        CallMovesOnAt = movesOnAt;
        return true;
    }
}
