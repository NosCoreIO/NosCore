//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

public sealed record MonstersAliveQuery(int Room);

public sealed record WasClearedQuery(int Room);

public sealed record PlayersInQuery(int Room);

public sealed record KillsInQuery(int Room);

public sealed record CountNpcFallsVerb(int Room);

public sealed record OneSideStandingQuery(int Room);

// Without Around, any walkable cell of the room kept clear of the doors along its edges.
public sealed record RandomCellQuery(int Room, Spot? Around = null, short Radius = 0);

public sealed record SetPvpVerb(int Room, bool IsPvp);

public sealed record SetRatesVerb(int Room, int Experience, int Drops);

public sealed record DropWaveVerb(int Room, byte Wave);

public sealed record ThrowVerb(int Room, Spot Around, int Spread, ItemPile[] Piles);

public sealed record ThrowWhereFellVerb(int Room, short VNum, int Spread, ItemPile[] Piles);

public sealed record PlaceItemVerb(int Room, short VNum, Spot At);

// Without VNum, every living monster of the room goes.
public sealed record DismissVerb(int Room, short? VNum = null);

public sealed record WhereIsQuery(int Room, short VNum);

public sealed record RandomPlayerCellQuery(int Room);
