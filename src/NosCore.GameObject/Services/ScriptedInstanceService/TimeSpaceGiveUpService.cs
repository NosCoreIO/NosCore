//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Algorithm.DignityService;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ServicePriceService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public sealed class TimeSpaceGiveUpService(ILevelRequirementService levelRequirementService, IServicePriceCatalog prices,
            IItemCatalog itemCatalog, IInventoryService inventoryService, ICardCatalog cardCatalog, IBuffService buffService,
            IDignityService dignityService, IEquipmentStatsService equipmentStatsService, IGameEventDispatcher gameEvents)
        : ITimeSpaceGiveUpService, ISingletonService
    {
        public async Task<bool> TakeSeedsAsync(ClientSession session)
        {
            var character = session.Character;
            if (levelRequirementService.GivesUpForFree(character.Level)
                || prices.Find(ServicePriceType.TimeSpaceGiveUp) is not { } price)
            {
                return true;
            }

            var seedOfPower = itemCatalog.GetMaterialVNum(MaterialType.SeedOfPower);
            if (character.Inventory.CountItem(seedOfPower) < price.SeedsOfPower)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSeedOfPower));
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NeedFivePowerSeed));
                return false;
            }

            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouHaveUsed, 2,
                seedOfPower, price.SeedsOfPower));
            await session.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(character, seedOfPower, price.SeedsOfPower));
            return true;
        }

        public async Task PenalizeAsync(ClientSession session)
        {
            var character = session.Character;
            await character.WaitForNextMissionAsync(cardCatalog, buffService);
            await character.LoseDignityAsync(dignityService, gameEvents,
                character.GiveUpDignityPenalty(dignityService, equipmentStatsService));
        }
    }
}
