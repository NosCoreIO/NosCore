//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapChangeService.Arrival;

public sealed class CharacterSheetArrivalStep(ILevelService levelService, IBattleStatsProvider battleStatsProvider) : IMapArrivalStep
{
    public int Order => -400;

    public async Task SendAsync(MapArrival arrival)
    {
        var (session, character, newMapInstance) = (arrival.Session, arrival.Character, arrival.To);
        var fairy = character.Inventory.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance as WearableInstance;
        await session.SendPacketAsync(character.GenerateCInfo());
        if (!arrival.WasOnMap)
        {
            await session.SendPacketAsync(new CInfoResetPacket());
        }

        await session.SendPacketAsync(character.GenerateCMode());
        character.RefreshWornEffect();
        await session.SendPacketAsync(character.GenerateEq());
        await session.SendPacketAsync(character.GenerateEquipment());
        await session.SendPacketAsync(levelService.GenerateLev(character));
        await session.SendPacketAsync(character.GenerateStat());
        // A map shown on another map's grid (a soulstone room) has the client load that grid, and the
        // c_map below names the map itself.
        await session.SendPacketAsync(character.GenerateAt(newMapInstance.Map.GridMapId ?? newMapInstance.Map.MapId, newMapInstance.Map.Music, newMapInstance.MapType));
        await session.SendPacketAsync(character.GenerateCond());
        // The map's broadcast on registration reaches only those already on it, so the arriving player gets their own.
        await session.SendPacketAsync(arrival.TitInfo);
        await session.SendPacketAsync(newMapInstance.GenerateCMap(true));
        await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
        await session.SendPacketAsync(character.GenerateCharSc());
        await session.SendPacketAsync(character.GenerateGidx());
        await session.SendPacketAsync(character.GeneratePairy(fairy));
        await session.SendPacketAsync(character.GenerateMinipet());
        await session.SendPacketsAsync(newMapInstance.MapDesignObjects.Values.Select(mp => mp.GenerateEffect()));
    }
}
