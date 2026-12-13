//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Miniland;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Miniland
{
    public class MlEditPacketHandler(IMinilandService minilandProvider) : PacketHandler<MLEditPacket>,
        IWorldPacketHandler
    {
        public override async Task ExecuteAsync(MLEditPacket mlEditPacket, ClientSession clientSession)
        {
            var miniland = minilandProvider.GetMiniland(clientSession.Character.CharacterId);
            switch (mlEditPacket.Type)
            {
                case MinilandEditType.Intro:
                    await clientSession.SendPacketAsync(new MlintroPacket { Intro = mlEditPacket.Introduction });
                    miniland.MinilandMessage = mlEditPacket.Introduction;
                    await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MinilandChanged));
                    break;

                case MinilandEditType.State:
                    switch (mlEditPacket.State)
                    {
                        case MinilandState.Private:
                            await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MinilandPrivate));
                            await minilandProvider.SetStateAsync(clientSession.Character.CharacterId, MinilandState.Private);
                            break;

                        case MinilandState.Lock:
                            await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MinilandLocked));
                            await minilandProvider.SetStateAsync(clientSession.Character.CharacterId, MinilandState.Lock);
                            break;

                        case MinilandState.Open:
                            await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MinilandPublic));
                            await minilandProvider.SetStateAsync(clientSession.Character.CharacterId, MinilandState.Open);
                            break;

                        default:
                            return;
                    }

                    break;
            }
        }
    }
}
