//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService;

// Quest types of the client data that QuestType does not name yet.
public static class UnnamedQuestTypes
{
    // DATA holds the star rating, then how many pets of it to tame.
    public const QuestType TamePets = (QuestType)31;
}
