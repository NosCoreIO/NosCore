//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // A dialog button that hands out one of its NPC's quests at random. A quest of that NPC still
    // held, or done today, stands for all of them, so the NPC gives one a day. A quest that follows
    // another is only offered once that one is done. Once the quest a button starts a line with is done, the
    // button stands for the first quest after it the character has yet to do. Asking again the day a daily quest was done is
    // only told so.
    public sealed class DialogQuestOfferHandler(
        IQuestService questService,
        List<QuestDto> quests,
        IQuestCatalog questCatalog,
        IRandomProvider random,
        IClock clock) : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => quests.Any(q => q.OfferedBy == runner);

        public bool ServesFromData => true;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            var runner = packet.Runner;
            var offers = quests.Where(q => q.OfferedBy == runner && character.HasDoneRequiredQuest(q)).ToList();
            if (offers.Count == 0)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CompletePreviousQuest));
                return;
            }

            var now = clock.GetCurrentInstant();
            var taken = character.Quests.Values.FirstOrDefault(q =>
                q.Quest.OfferedBy == runner && (q.CompletedOn == null || q.IsDoneAt(now)));
            if (taken is { CompletedOn: not null, Quest.IsDaily: true })
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.DailyQuestAlredyCompleted));
                return;
            }

            if (taken is { CompletedOn: not null })
            {
                var next = questCatalog.FirstToDo(character, taken.Quest);
                if (next == null || character.Quests.Values.Any(q => q.QuestId == next.QuestId && q.CompletedOn == null))
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SubQuestDone));
                }
                else if (character.HasDoneRequiredQuest(next))
                {
                    await questService.RetakeQuestAsync(character, QuestActionType.Achieve, next.QuestId);
                }
                else
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CompletePreviousQuest));
                }

                return;
            }

            var fitting = offers.Where(q => q.LevelMin <= character.Level && character.Level <= q.LevelMax).ToList();
            var questId = taken?.QuestId
                ?? (fitting.Count == 0 ? offers[0] : fitting[random.Next(0, fitting.Count)]).QuestId;
            await questService.AddQuestAsync(character, QuestActionType.Achieve, questId);
            if (taken is { CompletedOn: null, ObjectivesCompletedOn: null })
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.AlreadyCompletingSameQuestType));
            }
        }
    }
}
