//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Messaging.Events
{
    // Published for the member list of a player's family, which other channels show too. The levels are read when it is
    // handled, as two of these can overtake each other.
    public sealed record FamilyMemberLevelChangedEvent(long CharacterId);
}
