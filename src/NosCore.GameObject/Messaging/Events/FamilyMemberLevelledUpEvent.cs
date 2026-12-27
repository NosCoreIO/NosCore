//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Messaging.Events
{
    // Published, not raised: what it brings the family waits for the database and the master, and a level can be reached
    // in map work that cannot let go of its map.
    public sealed record FamilyMemberLevelledUpEvent(long FamilyId, long CharacterId, string CharacterName, byte PreviousLevel, byte Level,
        byte PreviousHeroLevel, byte HeroLevel, bool Boosted);
}
