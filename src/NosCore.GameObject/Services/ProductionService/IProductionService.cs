//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ProductionService
{
    public interface IProductionService
    {
        Task OpenAsync(ClientSession session, NpcComponentBundle npc);

        Task OpenScrollAsync(ClientSession session, short scrollSlot, short scrollVNum);

        Task ShowRecipeAsync(ClientSession session, short itemVNum);

        Task ShowExchangeAsync(ClientSession session, short itemVNum);

        bool HasDishes(short stationVNum);

        Task OpenCookingAsync(ClientSession session, NpcComponentBundle station);

        Task CookAsync(ClientSession session, short itemVNum, long? stationId);

        void CloseCooking(ClientSession session);

        // Limited materials make a limited product. A null choice means the player was not asked which ones to use.
        Task ProduceAsync(ClientSession session, short itemVNum, short? equipmentSlot = null, bool? useLimitedMaterials = null,
            PdtseOption option = PdtseOption.None);
    }
}
