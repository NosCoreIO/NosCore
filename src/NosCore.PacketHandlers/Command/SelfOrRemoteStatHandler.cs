//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RemoteCharacterService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public abstract class SelfOrRemoteStatHandler<TPacket>(IRemoteCharacterService remoteCharacterService, IGameLanguageLocalizer gameLanguageLocalizer,
            UpdateStatActionType action)
        : PacketHandler<TPacket>, IWorldPacketHandler where TPacket : CommandPacket, ICharacterCommandPacket
    {
        public sealed override async Task ExecuteAsync(TPacket packet, ClientSession session)
        {
            if (string.IsNullOrEmpty(packet.Name) || packet.Name == session.Character.Name)
            {
                await ApplyToSelfAsync(packet, session);
                return;
            }

            if (!await remoteCharacterService.UpdateStatAsync(packet.Name, action, Value(packet)))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerIsNotLoggedIn));
                return;
            }

            await session.ConfirmAsync(gameLanguageLocalizer, packet, packet.Name);
        }

        protected abstract long Value(TPacket packet);

        protected abstract Task ApplyToSelfAsync(TPacket packet, ClientSession session);
    }
}
