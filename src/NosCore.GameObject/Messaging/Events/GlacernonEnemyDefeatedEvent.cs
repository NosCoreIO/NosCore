//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Messaging.Events
{
    // Published for the family of a player who defeated one of the other side, as the missions it counts for are the master's.
    public sealed record GlacernonEnemyDefeatedEvent(long FamilyId, long CharacterId);
}
