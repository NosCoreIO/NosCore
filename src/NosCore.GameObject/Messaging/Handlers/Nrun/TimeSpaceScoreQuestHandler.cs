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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // n_run 3002 {option}: one of the score quest buttons, one per level range. Each stands for the first quest of its line
    // the character has yet to do.
    [UsedImplicitly]
    public sealed class TimeSpaceScoreQuestHandler(IQuestService questService, List<QuestDto> quests, IQuestCatalog questCatalog)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.GetQuestHigherTimeSpaceScore;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            if (packet.Type is not { } option
                || quests.FirstOrDefault(q => q.OfferedBy == packet.Runner && q.OfferOption == option) is not { } quest)
            {
                return Task.CompletedTask;
            }

            return questCatalog.FirstToDo(session.Character, quest) is { } next
                ? questService.AddQuestAsync(session.Character, QuestActionType.Achieve, next.QuestId)
                : session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SubQuestDone));
        }
    }
}
