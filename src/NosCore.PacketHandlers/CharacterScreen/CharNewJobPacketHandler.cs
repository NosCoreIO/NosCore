//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class CharNewJobPacketHandler(ICharacterCreationService characterCreation)
        : PacketHandler<CharNewJobPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(CharNewJobPacket packet, ClientSession clientSession) =>
            MapJobClass(packet.JobClass) is { } targetClass
                ? characterCreation.CreateFromJobAsync(clientSession, new CharacterCreationRequest(packet.Name, packet.Slot,
                    targetClass, packet.Gender, packet.HairStyle, packet.HairColor))
                : Task.CompletedTask;

        private static CharacterClassType? MapJobClass(byte? jobClass) => jobClass switch
        {
            1 => CharacterClassType.MartialArtist,
            2 => CharacterClassType.Swordsman,
            3 => CharacterClassType.Archer,
            4 => CharacterClassType.Mage,
            _ => null
        };
    }
}
