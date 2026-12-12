//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MinilandService
{
    public interface IMinilandObjectService
    {
        Task RemoveAsync(ClientSession session, short slot);
    }

    public class MinilandObjectService(IMinilandService minilandProvider) : IMinilandObjectService
    {
        public async Task RemoveAsync(ClientSession session, short slot)
        {
            var minilandobject =
                session.Character.InventoryService.LoadBySlotAndType(slot, NoscorePocketType.Miniland);
            if (minilandobject == null)
            {
                return;
            }

            if (minilandProvider.GetMiniland(session.Character.CharacterId).State != MinilandState.Lock)
            {
                await session.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.RemoveOnlyLockMode
                });
                return;
            }

            if (!session.Character.MapInstance.MapDesignObjects.ContainsKey(minilandobject.Id)
                || await minilandProvider.RemoveMinilandObjectAsync(session.Character.CharacterId, minilandobject) is not { } minilandObject)
            {
                return;
            }

            await session.SendPacketAsync(minilandObject.GenerateEffect(true));
            await session.SendPacketAsync(new MinilandPointPacket
            { MinilandPoint = minilandProvider.GetMiniland(session.Character.CharacterId).MinilandPoint, Unknown = 100 });
            await session.SendPacketAsync(minilandObject.GenerateMapDesignObject(true));
        }
    }
}
