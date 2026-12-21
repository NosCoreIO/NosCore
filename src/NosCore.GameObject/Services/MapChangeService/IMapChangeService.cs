using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService
{
    public interface IMapChangeService
    {
        Task ChangeMapInstanceAsync(ClientSession session, Guid mapInstanceId, int? mapX = null, int? mapY = null);
        Task ChangeMapAsync(ClientSession session, short? mapId = null, short? mapX = null, short? mapY = null);
        // The client closes an open message box while it loads a map, so the notice follows the arrival.
        Task ChangeMapAsync(ClientSession session, short mapId, short mapX, short mapY, IPacket arrivalNotice);
        Task ChangeMapByCharacterIdAsync(long characterId, short mapId, short mapX, short mapY);
    }
}