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
    public class CharRenPacketHandler(ICharacterRenameService characterRenameService)
        : PacketHandler<CharRenamePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(CharRenamePacket packet, ClientSession clientSession) =>
            characterRenameService.RenameAsync(clientSession, packet.Slot, packet.Name);
    }
}
