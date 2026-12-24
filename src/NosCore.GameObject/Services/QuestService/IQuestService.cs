//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.QuestService
{
    public interface IQuestService
    {
        Task OnMonsterKilledAsync(PlayerComponentBundle character, NpcMonsterDto mob);

        // Kept apart from OnMonsterKilledAsync so a capture never credits a hunt or kill objective.
        Task OnMonsterCapturedAsync(PlayerComponentBundle character, NpcMonsterDto mob, bool tamed = false);

        Task OnEnemyPlayerDefeatedAsync(PlayerComponentBundle character);

        // size is in cm.
        Task OnFishCaughtAsync(PlayerComponentBundle character, short fishVNum, short size);

        Task<bool> AddQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId);

        // Flips CompletedOn (if not already), sends the client-side UI packet
        // trio in the exact order the client expects, and publishes
        // QuestCompletedEvent for decoupled subscribers (chain, rewards...).
        // Subscribers to other domain events (move, kill, item-used) should
        // call this once they have decided a quest is done.
        Task CompleteQuestAsync(PlayerComponentBundle character, CharacterQuest quest);

        // Pays out the quest in that quest window slot whose objectives are met. False when no such quest waits there.
        Task<bool> ClaimQuestAsync(PlayerComponentBundle character, int slot);

        // Pays out the held quest once its objectives are met; true when it is already paid.
        Task<bool> PayQuestAsync(PlayerComponentBundle character, short questId);

        // Pays the finished story quests the story already moved on from: the client stops answering the story while
        // one of them stays in the quest window.
        Task PayPassedStoryQuestsAsync(PlayerComponentBundle character);

        // Whether the held quest's objectives are met.
        Task<bool> ValidateQuestAsync(PlayerComponentBundle character, short questId);

        // As AddQuestAsync, but a quest the story hands out again may be taken once more after it was completed.
        Task<bool> AddStoryQuestAsync(PlayerComponentBundle character, QuestActionType type, short questId);

        // Completes the held quest the client says it achieved (qt 1, a go-to quest's place reached) once its
        // handler agrees. False when the character does not hold the quest.
        Task<bool> AchieveQuestAsync(PlayerComponentBundle character, short questId);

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
