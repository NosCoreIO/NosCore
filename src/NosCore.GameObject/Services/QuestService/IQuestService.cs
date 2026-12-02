//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.QuestService
{
    public interface IQuestService
    {
        Task RunScriptAsync(PlayerComponentBundle character);
        Task RunScriptAsync(PlayerComponentBundle character, ScriptClientPacket? packet);
        Task OnMonsterKilledAsync(PlayerComponentBundle character, NpcMonsterDto mob);

        // Kept apart from OnMonsterKilledAsync so a capture never credits a hunt or kill objective.
        Task OnMonsterCapturedAsync(PlayerComponentBundle character, NpcMonsterDto mob);

        Task OnEnemyPlayerDefeatedAsync(PlayerComponentBundle character);

        Task<bool> AddQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId);

        // Flips CompletedOn (if not already), sends the client-side UI packet
        // trio in the exact order the client expects, and publishes
        // QuestCompletedEvent for decoupled subscribers (chain, rewards...).
        // Subscribers to other domain events (move, kill, item-used) should
        // call this once they have decided a quest is done.
        Task CompleteQuestAsync(PlayerComponentBundle character, CharacterQuest quest);

        // Validates or achieves the script step the character is currently on.
        Task RunCurrentScriptStepAsync(PlayerComponentBundle character, QuestActionType type);

        // Pays out the quest in that quest window slot whose objectives are met, or validates the current
        // script step when no such quest waits there.
        Task ClaimQuestAsync(PlayerComponentBundle character, int slot);

        // Whether the NPC offers this story chapter to a character of this level on the chapter before it.
        bool CanTakeScriptOffer(PlayerComponentBundle character, short npcVNum, byte scriptId);

        // Starts the story chapter an NPC offers once the character has the level and has finished the chapter before it.
        Task<bool> TakeScriptOfferAsync(PlayerComponentBundle character, short npcVNum, byte scriptId);

        // Completes the held quest the client says it achieved (qt 1, a go-to quest's place reached) once its
        // handler agrees; a quest the character does not hold falls back to the current script step.
        Task AchieveQuestAsync(PlayerComponentBundle character, short questId);

        // qt 3 names the quest window slot, as qt 4 does.
        Task GiveUpQuestAsync(PlayerComponentBundle character, int slot);

        // Whether an open quest takes this item straight into its counter rather than the bag. For a harvest,
        // fromVNum is the map object the item came from.
        bool TakesQuestItem(PlayerComponentBundle character, short vNum, QuestItemSource source, short? fromVNum = null);

        // Counts the item for the first open quest that takes it, prints the quest's "<item> n/m" line, then refreshes
        // or completes the quest. False when no quest took it, so it belongs in the bag.
        Task<bool> CountQuestItemAsync(PlayerComponentBundle character, short vNum, short amount, QuestItemSource source,
            short? fromVNum = null);
    }
}
