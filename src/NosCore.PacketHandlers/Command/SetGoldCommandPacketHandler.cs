//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.RemoteCharacterService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class SetGoldCommandPacketHandler(IRemoteCharacterService remoteCharacterService, IGameLanguageLocalizer gameLanguageLocalizer, IItemCatalog itemCatalog)
        : SelfOrRemoteStatHandler<SetGoldCommandPacket>(remoteCharacterService, gameLanguageLocalizer, UpdateStatActionType.UpdateGold)
    {
        protected override long Value(SetGoldCommandPacket packet) => packet.Gold;

        protected override Task ApplyToSelfAsync(SetGoldCommandPacket packet, ClientSession session) =>
            session.Character.SetGoldAsync(packet.Gold, itemCatalog);
    }
}
