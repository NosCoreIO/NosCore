//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.QuestService
{
    public interface IStoryScriptService
    {
        Task RunScriptAsync(PlayerComponentBundle character);

        Task RunScriptAsync(PlayerComponentBundle character, ScriptClientPacket? packet);

        // Goes on with the story when the player closes the talk of the step they are at.
        Task CloseTalkAsync(PlayerComponentBundle character);

        // Picks the story up where the character left it. The client only answers a q_complete step as the quest
        // completes, so one whose quest is already done moves on by itself.
        Task ResumeAsync(PlayerComponentBundle character);

        // Validates or achieves the script step the character is currently on.
        Task RunCurrentScriptStepAsync(PlayerComponentBundle character, QuestActionType type);

        // Whether the NPC offers this story chapter to a character of this level on the chapter before it; one that
        // cannot take it is told why.
        Task<bool> CheckScriptOfferAsync(PlayerComponentBundle character, short npcVNum, byte scriptId);

        // Starts the story chapter an NPC offers once the character has the level and has finished the chapter before it.
        Task<bool> TakeScriptOfferAsync(PlayerComponentBundle character, short npcVNum, byte scriptId);

        // qt 1: a held quest the client achieved, or else the current script step.
        Task AchieveAsync(PlayerComponentBundle character, short questId);

        // qt 4: the quest waiting in that slot is paid out, or else the current script step is validated.
        Task ClaimAsync(PlayerComponentBundle character, int slot);
    }
}
