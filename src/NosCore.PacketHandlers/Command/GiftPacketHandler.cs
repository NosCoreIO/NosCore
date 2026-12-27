//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RemoteCharacterService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class GiftPacketHandler(IRemoteCharacterService remoteCharacterService, IItemCatalog itemCatalog)
        : PacketHandler<GiftPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(GiftPacket giftPacket, ClientSession session)
        {
            if (itemCatalog.GetItem(giftPacket.VNum) == null)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ItemDoesNotExist));
                return;
            }

            if (!await remoteCharacterService.SendGiftAsync(session.Character, giftPacket.CharacterName ?? session.Character.Name, giftPacket.VNum,
                    giftPacket.Amount, giftPacket.Rare, giftPacket.Upgrade))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.UnknownCharacter));
                return;
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.GiftDelivered));
        }
    }
}
