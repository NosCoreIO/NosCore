using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService
{
    public interface IMapChangeService
    {
        Task ChangeMapInstanceAsync(ClientSession session, Guid mapInstanceId, int? mapX = null, int? mapY = null);
        // For moving somebody else: whoever has left the map by their turn stays where they are.
        Task ChangeMapInstanceFromAsync(ClientSession session, Guid from, Guid to, int mapX, int mapY);
        // For an instance that sends the player back somewhere other than where they stood on entering.
        Task EnterInstanceAsync(ClientSession session, Guid mapInstanceId, int mapX, int mapY, HomeCell comesBackTo);
        // For staff who come to look: in a raid, time-space or event they are not one of its players.
        Task VisitAsync(ClientSession session, Guid mapInstanceId, int mapX, int mapY);
        Task ChangeMapAsync(ClientSession session, short? mapId = null, short? mapX = null, short? mapY = null);
        // For a packet handler that needs the outcome before it can settle the cost of the trip.
        Task<bool> TryChangeMapAsync(ClientSession session, short mapId, short mapX, short mapY);
        // The client closes an open message box while it loads a map, so the notice follows the arrival.
        Task ChangeMapAsync(ClientSession session, short mapId, short mapX, short mapY, IPacket arrivalNotice);
    }
}
