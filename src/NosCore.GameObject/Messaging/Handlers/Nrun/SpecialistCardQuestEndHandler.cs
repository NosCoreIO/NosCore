//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // n_run 2001 {line}: closing the talk that ends a specialist card quest line hands over its card, by
    // claiming the done quest whose closing talk carries that button.
    [UsedImplicitly]
    public sealed class SpecialistCardQuestEndHandler(IQuestService questService, INpcTalkButtonCatalog npcTalkButtons)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.GetXSPCard;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            var done = character.Quests.Values.FirstOrDefault(q => q.CompletedOn == null && q.ObjectivesCompletedOn != null
                && q.Quest.EndDialogId is { } dialog
                && npcTalkButtons.DialogOffers((short)dialog, packet.Runner, packet.Type));
            if (done != null)
            {
                await questService.ClaimQuestAsync(character, done.Slot);
            }
        }
    }
}
