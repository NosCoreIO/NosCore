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
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Data.StaticEntities;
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

                var skill = buyPacket.VisualType == VisualType.Npc
                    && (buyPacket.Amount == null
                        || (buyPacket.Amount == ReplaceConfirmed && shop.ShopItems.Values.All(i => i.Slot != buyPacket.Slot)))
                        ? shop.ShopSkills.FirstOrDefault(s => s.SkillVNum == buyPacket.Slot)?.Skill
                        : null;
                if (skill != null)
                {
                    return BuySkillAsync(clientSession, buyPacket, skill);
                }

                if (buyPacket.Amount is not { } amount)
                {
                    return Task.CompletedTask;
                }

                return buyPacket.VisualType == VisualType.Npc && npcServices.Offers(aliveEntity, NpcService.FamilyManager)
                    ? familyShopService.BuyAsync(clientSession, aliveEntity, buyPacket.Slot)
                    : shopPurchaseService.BuyAsync(clientSession.Character, shop, buyPacket.Slot, amount);
            }

            logger.LogError(logLanguage[LogLanguageKey.VISUALENTITY_DOES_NOT_EXIST], buyPacket.VisualId);
            return Task.CompletedTask;

        }

        // The client buys a skill with no amount; the replace question answers with the same purchase
        // carrying an amount of one.
        private const short ReplaceConfirmed = 1;

        private async Task BuySkillAsync(ClientSession clientSession, BuyPacket buyPacket, SkillDto skill)
        {
            var purchase = await skillService.BuyAsync(clientSession.Character, skill, buyPacket.Amount == ReplaceConfirmed);
            if (purchase != SkillPurchase.AsksToReplace)
            {
                return;
            }

            await clientSession.SendPacketAsync(new QnaiPacket
            {
                YesPacket = new BuyPacket
                {
                    VisualType = buyPacket.VisualType,
                    VisualId = buyPacket.VisualId,
                    Slot = buyPacket.Slot,
                    Amount = ReplaceConfirmed
                },
                Question = Game18NConstString.AlreadyHavePlusSkill
            });
        }
    }
}
