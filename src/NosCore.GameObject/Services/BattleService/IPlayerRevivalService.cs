//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.BattleService;

public interface IPlayerRevivalService
{
    // Brings the player back where they fell with this share of their HP and MP.
    Task ReviveHereAsync(ClientSession session, int percent);

    Task ReviveAtSavePointAsync(ClientSession session);

    // The fallen player's answer to the revive question: on the spot, at the save point, or in an arena.
    Task AnswerAsync(ClientSession session, RevivalType type);

    // Asks once the body has lain for a moment. A question left unanswered sends the fallen player to the
    // save point once it times out, or back to the entrance of the Land of Death.
    void AskHowToRevive(PlayerComponentBundle player, DlgiPacket question);

    // A fall to an enemy player in Glacernon asks nothing: the player gets up sealed, and goes back to their
    // side's citadel with half their HP and MP once the seal breaks.
    void SealUntilReturn(PlayerComponentBundle player);

    // A fall in an Instant Combat takes the player out of it, back where they came from with 1 HP, a moment later.
    void ReturnFromInstantCombatSoon(PlayerComponentBundle player);
}
