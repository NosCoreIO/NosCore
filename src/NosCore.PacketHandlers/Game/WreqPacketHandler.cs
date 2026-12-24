//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NodaTime;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Game
{
    public class WreqPacketHandler(IScriptedInstanceService scriptedInstanceService,
            ITimeSpaceEntryService timeSpaceEntryService, IClock clock)
        : PacketHandler<WreqPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(WreqPacket packet, ClientSession session)
        {
            if (packet is { Value: WreqPacketType.TeamTimeSpaceEntry or WreqPacketType.DailyTeamTimeSpaceEntry, Param: { } inviterId }
                && await timeSpaceEntryService.AnswerInviteAsync(session, inviterId,
                    accepted: packet.Value == WreqPacketType.TeamTimeSpaceEntry))
            {
                return;
            }

            var character = session.Character;
            var entrance = scriptedInstanceService.GetNear(character.MapId, character.PositionX, character.PositionY);
            if (entrance == null || entrance.Type != ScriptedInstanceType.TimeSpace)
            {
                return;
            }

            if (character.IsInCombat(clock.GetCurrentInstant()))
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantEnterInCombat));
                return;
            }

            await (packet.Value switch
            {
                null or WreqPacketType.DailyTeamTimeSpaceEntry => timeSpaceEntryService.ShowAsync(session, entrance, offerToJoin: packet.Param == null),
                WreqPacketType.TeamTimeSpaceEntry when packet.Param is { } memberId => timeSpaceEntryService.JoinAsync(session, entrance, memberId),
                WreqPacketType.InstanceEntry when packet.Param == 1 => timeSpaceEntryService.AskRecordChallengeAsync(session, entrance),
                WreqPacketType.InstanceEntry => timeSpaceEntryService.EnterAsync(session, entrance),
                WreqPacketType.InstanceEntryLoserMode => timeSpaceEntryService.EnterAsync(session, entrance, loserMode: true),
                _ => Task.CompletedTask
            });
        }
    }
}
