//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // Argument 1 accepts the proposal from VisualId, argument 0 declines it.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.Wedding)]
    public sealed class WeddingHandler(IFriendHub friendHub, IFriendListService friendList, ISessionRegistry sessionRegistry)
    {
        private const int Accept = 1;

        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            if (packet.VisualId is not { } proposerId)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var accepted = packet.Argument == Accept;
            if (!sessionRegistry.TryGetCharacter(proposerId, out var proposer)
                || !proposer.MarriageProposalCharacterIds.TryRemove(character.CharacterId, out _))
            {
                if (accepted)
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotAcceptProposal));
                }

                return;
            }

            if (!accepted)
            {
                await BroadcastAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.ProposalDeclined, 2, character.Name, proposer.Name));
                return;
            }

            if (!await friendHub.MarryAsync(proposer.CharacterId, character.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotAcceptProposal));
                return;
            }

            await BroadcastAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.PlayersMarried, 2, proposer.Name, character.Name));
            await friendList.RefreshAsync(character);
            await friendList.RefreshAsync(proposer);
        }

        private Task BroadcastAsync(Msgi2Packet packet) =>
            Task.WhenAll(sessionRegistry.GetSessions(s => s.HasSelectedCharacter).Select(s => s.SendPacketAsync(packet)));
    }
}
