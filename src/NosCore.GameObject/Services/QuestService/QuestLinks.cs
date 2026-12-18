//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.QuestService;

public static class QuestLinks
{
    public static short? NextQuestFor(this QuestDto quest, CharacterClassType characterClass) =>
        quest.NextQuestId ?? characterClass switch
        {
            CharacterClassType.Swordsman => quest.SwordsmanNextQuestId,
            CharacterClassType.Archer => quest.ArcherNextQuestId,
            CharacterClassType.Mage => quest.MageNextQuestId,
            CharacterClassType.MartialArtist => quest.MartialArtistNextQuestId,
            _ => null
        };
}
