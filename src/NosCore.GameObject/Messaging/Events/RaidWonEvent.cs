//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.GameObject.Messaging.Events
{
    // Published once per won raid run, with every player still inside who belongs to a family. RaidId is the
    // client's id for the raid, as the quest data uses it. WithoutLoss when no member of the team fell during the run,
    // BossInFiveMinutes when the boss fell within five minutes of the team first facing it.
    public sealed record RaidWonEvent(IReadOnlyCollection<RaidWinner> Winners, short RaidId, bool IsHardcore, bool WithoutLoss = false,
        bool BossInFiveMinutes = false);

    // Helped when the winner was above the raid's recommended level and had not helped in it yet that day.
    public sealed record RaidWinner(long FamilyId, long CharacterId, bool Helped = false);
}
