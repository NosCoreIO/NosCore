//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;

public sealed record SummonVerb(int Room, MonsterSpawn[] Monsters);

public sealed record SummonWaveVerb(int Room, byte Wave);

public sealed record SummonNpcsVerb(int Room, NpcSpawn[] Npcs);

// The monster appears on the player who entered the room last, and goes for them.
public sealed record HuntVerb(int Room, short VNum);

public sealed record EscortNpcsVerb(int Room, short VNum);

public sealed record PlaceNpcVerb(int Room, short VNum, Spot At);
