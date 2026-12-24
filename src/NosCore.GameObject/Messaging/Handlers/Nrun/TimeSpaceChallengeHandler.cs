//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // n_run 1000 {timeSpaceId}: the "Time-Space Challenge" of a held quest's dialog enters the time-space
    // the quest asks the player to complete, from where the player stands.
    [UsedImplicitly]
    public sealed class TimeSpaceChallengeHandler(ITimeSpaceEntryService timeSpaceEntryService, IClock clock) : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.GoToXTimeSpace;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            if (packet.Type is not { } timeSpaceId
                || !character.MapInstance.Kind.IsOpenWorld
                || !character.Quests.Values.Any(q => q.CompletedOn == null && q.ObjectivesCompletedOn == null
                    && q.Quest.QuestType is QuestType.TimesSpace or QuestType.TsPoint
                    && q.Quest.QuestObjectives.Any(o => o.FirstData == timeSpaceId)))
            {
                return;
            }

            if (character.IsInCombat(clock.GetCurrentInstant()))
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantEnterInCombat));
                return;
            }

            await timeSpaceEntryService.EnterAsync(session, new ScriptedInstance
            {
                MapId = character.MapId,
                PositionX = character.PositionX,
                PositionY = character.PositionY,
                Type = ScriptedInstanceType.TimeSpace,
                Script = $"timespace-{timeSpaceId}",
            });
        }
    }
}
