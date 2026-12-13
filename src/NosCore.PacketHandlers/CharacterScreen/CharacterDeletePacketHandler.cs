//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class CharacterDeletePacketHandler(ICharacterDeletionService characterDeletion)
        : PacketHandler<CharacterDeletePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(CharacterDeletePacket packet, ClientSession clientSession) =>
            characterDeletion.DeleteAsync(clientSession, packet.Slot, packet.Password);
    }
}
