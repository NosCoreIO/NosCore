//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;

namespace NosCore.GameObject.Messaging.Events
{
    // Published once per finished Rainbow Battle, with every player still in it who belongs to a family.
    public sealed record RainbowBattleEndedEvent(IReadOnlyCollection<RainbowBattleFinisher> Finishers);

    public sealed record RainbowBattleFinisher(long FamilyId, long CharacterId, bool Won);
}
