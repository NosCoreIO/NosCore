//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Algorithm.DignityService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ShopService
{
    public interface IShopOpeningService
    {
        Task OpenAsync(ClientSession session, ShoppingPacket shoppingPacket);
    }

    public class ShopOpeningService(ILogger<ShopOpeningService> logger, IDignityService dignityService,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, ISessionRegistry sessionRegistry,
            INpcDialogService npcDialogService, IFamilyShopService familyShopService,
            INpcServiceCatalog npcServices)
        : IShopOpeningService
    {
        public async Task OpenAsync(ClientSession session, ShoppingPacket shoppingPacket)
        {
            var percent = 0d;
            IAliveEntity? aliveEntity;
            switch (shoppingPacket.VisualType)
            {
                case VisualType.Player:
                    aliveEntity = sessionRegistry.TryGetCharacter(s => s.VisualId == shoppingPacket.VisualId, out var shopper) ? shopper : null;
                    break;
                case VisualType.Npc:

                    percent = dignityService.GetShopPriceMultiplier(
                        dignityService.GetLevelFromDignity(session.Character.Dignity),
                        session.Character.MapInstance.IsAct4);
                    aliveEntity =
                        session.Character.MapInstance.FindNpc(s => s.VisualId == shoppingPacket.VisualId);
                    break;

                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN],
                        shoppingPacket.VisualType);
                    return;
            }

            if (aliveEntity == null)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.VISUALENTITY_DOES_NOT_EXIST], shoppingPacket.VisualId);
                return;
            }

            if (!npcDialogService.IsOpenWith(session.Character, aliveEntity))
            {
                return;
            }

            if (shoppingPacket.VisualType == VisualType.Npc && npcServices.Offers(aliveEntity, NpcService.FamilyManager))
            {
                npcDialogService.Open(session.Character, aliveEntity, NpcDialogWindow.Shop);
                await familyShopService.OpenAsync(session, aliveEntity);
                return;
            }

            if (aliveEntity.Shop is { } skillShop && skillShop.ShopSkills.Any(s => s.Type == shoppingPacket.ShopType))
            {
                npcDialogService.Open(session.Character, aliveEntity, NpcDialogWindow.Shop);
                await session.SendPacketAsync(aliveEntity.GenerateSkillNInv(skillShop, shoppingPacket.ShopType, session.Character.Class));
                return;
            }

            if (aliveEntity.Shop is { ShopItems.IsEmpty: false } shop)
            {
                npcDialogService.Open(session.Character, aliveEntity, NpcDialogWindow.Shop);
                await session.SendPacketAsync(aliveEntity.GenerateNInv(shop, percent, shoppingPacket.ShopType));
            }
        }
    }
}
