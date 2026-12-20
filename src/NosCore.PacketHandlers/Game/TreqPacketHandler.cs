//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.HiddenTimeSpaceService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Event;
using System;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Game
{
    public class TreqPacketHandler(IScriptedInstanceService scriptedInstanceService,
            ITimeSpaceEntryService timeSpaceEntryService, IHiddenTimeSpaceService hiddenTimeSpaceService)
        : PacketHandler<TreqPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(TreqPacket packet, ClientSession session)
        {
            if (!await hiddenTimeSpaceService.TryRequestAsync(session, packet))
            {
                await RequestEntranceAsync(packet, session);
            }
        }

        private Task RequestEntranceAsync(TreqPacket packet, ClientSession session)
        {
            var character = session.Character;

            if (Math.Abs((long)character.PositionX - packet.X) > 1 || Math.Abs((long)character.PositionY - packet.Y) > 1)
            {
                return Task.CompletedTask;
            }

            var entrance = scriptedInstanceService.GetAt(character.MapId, (short)packet.X, (short)packet.Y);

            if (entrance == null || entrance.Type != ScriptedInstanceType.TimeSpace)
            {
                return Task.CompletedTask;
            }

            return packet switch
            {
                { RecordPress: true, GoldAccepted: true } => timeSpaceEntryService.EnterAsync(session, entrance, recordChallenge: true),
                { RecordPress: true } => timeSpaceEntryService.AskRecordChallengeAsync(session, entrance),
                { StartPress: true } => timeSpaceEntryService.EnterAsync(session, entrance),
                _ => timeSpaceEntryService.ShowAsync(session, entrance)
            };
        }
    }
}
