//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // A dialog button whose argument is the id of the quest it hands out; the NPC's dialog must offer
    // that quest under the button's runner. The button only names the first quest of a chain, so once that
    // one is done it stands for the first quest after it the character has yet to do.
    [UsedImplicitly]
    public sealed class TakeQuestFromDialogHandler(IQuestService questService, IQuestCatalog quests,
        INpcTalkButtonCatalog npcTalkButtons) : INrunEventHandler
    {
        private static readonly HashSet<NrunRunnerType> Runners =
        [
            NrunRunnerType.GetXQuest,
            NrunRunnerType.GetXSPQuest,
            NrunRunnerType.GetQuestTheMerlingsCurse,
            NrunRunnerType.GetQuestASpecialEnergy,
            NrunRunnerType.GetQuestTheTalkingMouse,
            NrunRunnerType.GetQuestACuriousRabbit,
        ];

        public bool Handles(NrunRunnerType runner) => Runners.Contains(runner);

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            if (packet.Type is not { } questId || quests.GetQuest(questId) is not { } offered
                || target is not NpcComponentBundle npc || !npcTalkButtons.Offers(npc, packet.Runner, questId))
            {
                return;
            }

            if (NextToDo(session.Character, offered) is not { } quest || !session.Character.HasDoneRequiredQuest(quest))
            {
                return;
            }

            if (session.Character.Quests.Values.Any(q => q.CompletedOn == null && q.Quest.QuestLineId == quest.QuestLineId))
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow,
                    Game18NConstString.AlreadyCompletingSameQuestType));
                return;
            }

            await questService.AddQuestAsync(session.Character, QuestActionType.Achieve, quest.QuestId);
        }

        private QuestDto? NextToDo(PlayerComponentBundle character, QuestDto offered)
        {
            var done = character.Quests.Values.Where(q => q.CompletedOn != null && !q.Quest.IsRepeatable)
                .Select(q => q.QuestId).ToHashSet();
            var passed = new HashSet<short>();
            QuestDto? quest = offered;
            while (quest != null && done.Contains(quest.QuestId))
            {
                if (!passed.Add(quest.QuestId))
                {
                    return null;
                }

                quest = quest.NextQuestFor(character.Class) is { } next ? quests.GetQuest(next) : null;
            }

            return quest;
        }
    }
}
