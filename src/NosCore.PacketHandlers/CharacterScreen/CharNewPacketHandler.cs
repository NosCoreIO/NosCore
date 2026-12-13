//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class CharNewPacketHandler(ICharacterCreationService characterCreationService)
        : PacketHandler<CharNewPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(CharNewPacket packet, ClientSession clientSession) =>
            characterCreationService.CreateAsync(clientSession, new CharacterCreationRequest(packet.Name, packet.Slot,
                packet.TargetClass ?? CharacterClassType.Adventurer, packet.Gender, packet.HairStyle, packet.HairColor));
    }
}
