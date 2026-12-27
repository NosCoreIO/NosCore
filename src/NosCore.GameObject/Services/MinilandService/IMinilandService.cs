//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MinilandService
{
    public interface IMinilandService
    {
        // Changes the welcome text or the open, private or locked state.
        Task EditAsync(ClientSession session, MLEditPacket packet);

        Miniland GetMiniland(long character);
        Task<Guid?> DeleteMinilandAsync(long characterId);

        // Writes the miniland and every object standing in it.
        Task SaveAsync(long characterId);
        Task<Miniland> InitializeAsync(PlayerComponentBundle player, IMapInstanceGeneratorService generatorService);
        List<Portal> GetMinilandPortals(long characterId);
        Miniland? GetMinilandFromMapInstanceId(Guid mapInstanceId);
        void AddMinilandObject(MapDesignObject mapObject, long characterId, InventoryItemInstance minilandobject);
        Task<MapDesignObject?> RemoveMinilandObjectAsync(long characterId, InventoryItemInstance minilandobject);

        IReadOnlyDictionary<Guid, MapDesignObject> GetInstalledObjects(long characterId);

        // An installed object stays in the bag but cannot leave it until it is taken down.
        bool IsInstalled(long characterId, InventoryItemInstance item);
        Task SetStateAsync(long characterId, MinilandState state);
    }
}
