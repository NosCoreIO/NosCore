//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ShopService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Core.I18N;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class BuyPacketHandler(ILogger<BuyPacketHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, INpcDialogService npcDialogService, IShopPurchaseService shopPurchaseService,
            IFamilyShopService familyShopService, ISkillService skillService, INpcServiceCatalog npcServices)
        : PacketHandler<BuyPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(BuyPacket buyPacket, ClientSession clientSession)
        {
            IAliveEntity? aliveEntity;
            switch (buyPacket.VisualType)
            {
                case VisualType.Player:
                    if (!sessionRegistry.TryGetCharacter(s => s.VisualId == buyPacket.VisualId, out var seller))
                    {
                        aliveEntity = null;
                        break;
                    }

                    // A seller on the way out has already left the map; what is still on the shelf goes home with them.
                    if (seller.IsDisconnecting)
                    {
                        return Task.CompletedTask;
                    }

                    aliveEntity = seller;
                    break;
                case VisualType.Npc:
                    aliveEntity = clientSession.Character.MapInstance.FindNpc(s => s.VisualId == buyPacket.VisualId);
                    break;

                default:
                    logger.LogError(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN],
                        buyPacket.VisualType);
                    return Task.CompletedTask;
            }

            if (aliveEntity != null)
            {
                if (aliveEntity.Shop is not { } shop)
                {
                    return Task.CompletedTask;
                }

                if (!npcDialogService.IsOpenWith(clientSession.Character, aliveEntity, NpcDialogWindow.Shop))
                {
                    return Task.CompletedTask;
                }

                if (buyPacket.Amount is not { } amount)
                {
                    var skill = buyPacket.VisualType == VisualType.Npc
                        ? shop.ShopSkills.FirstOrDefault(s => s.SkillVNum == buyPacket.Slot)?.Skill
                        : null;
                    return skill == null ? Task.CompletedTask : skillService.BuyAsync(clientSession.Character, skill);
                }

                return buyPacket.VisualType == VisualType.Npc && npcServices.Offers(aliveEntity, NpcService.FamilyManager)
                    ? familyShopService.BuyAsync(clientSession, aliveEntity, buyPacket.Slot)
                    : shopPurchaseService.BuyAsync(clientSession.Character, shop, buyPacket.Slot, amount);
            }

            logger.LogError(logLanguage[LogLanguageKey.VISUALENTITY_DOES_NOT_EXIST], buyPacket.VisualId);
            return Task.CompletedTask;

        }
    }
}
