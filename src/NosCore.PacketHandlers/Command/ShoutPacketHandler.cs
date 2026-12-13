//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Threading.Tasks;
using Character = NosCore.Data.WebApi.Character;

namespace NosCore.PacketHandlers.Command
{
    public class ShoutPacketHandler(ISerializer packetSerializer, IPubSubHub packetHttpClient,
            IGameLanguageLocalizer gameLanguageLocalizer)
        : PacketHandler<ShoutPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(ShoutPacket shoutPacket, ClientSession session)
        {
            var notice = $"({gameLanguageLocalizer[LanguageKey.ADMINISTRATOR, session.Account.Language]}) {shoutPacket.Message}";

            var sayPacket = new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = null,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.Administrator,
                ArgumentType = 999,
                // The client puts its own "(Administrator)" in front of the line.
                Game18NArguments = { shoutPacket.Message ?? string.Empty }
            };

#pragma warning disable CS0618
            var msgiPacket = new MsgPacket
            {
                Type = MessageType.Shout,
                Message = notice
            };
#pragma warning restore CS0618

            var sayPostedPacket = new PostedPacket
            {
                Packet = packetSerializer.Serialize(new[] { sayPacket }),
                SenderCharacter = new Character
                {
                    Name = session.Character.Name,
                    Id = session.Character.CharacterId
                },
                ReceiverType = ReceiverType.All
            };

            var msgPostedPacket = new PostedPacket
            {
                Packet = packetSerializer.Serialize(new[] { msgiPacket }),
                ReceiverType = ReceiverType.All
            };

            await packetHttpClient.SendMessagesAsync(new List<IMessage>(new[] { sayPostedPacket, msgPostedPacket }));
        }
    }
}
