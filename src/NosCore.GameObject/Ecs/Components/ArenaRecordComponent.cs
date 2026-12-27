//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

public record struct ArenaRecordComponent(int TalentWin, int TalentLose, int TalentSurrender, int ArenaWinner, int Elo,
    int MasterPoints, int MasterTicket, Instant MasterArenaResetAt,
    int TalentEntriesLeft, Instant TalentEntriesResetAt);
