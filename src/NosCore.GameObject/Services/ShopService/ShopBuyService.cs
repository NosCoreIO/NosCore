//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Core.I18N;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Data.StaticEntities;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ShopService
{
    public class ShopBuyService(ILogger<ShopBuyService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, INpcDialogService npcDialogService, IShopPurchaseService shopPurchaseService,
            IFamilyShopService familyShopService, ISkillService skillService, INpcServiceCatalog npcServices)
        : IShopBuyService
    {
        public Task BuyAsync(ClientSession clientSession, VisualType visualType, long visualId, short slot, short? amount)
        {
            IAliveEntity? aliveEntity;
            switch (visualType)
            {
                case VisualType.Player:
                    if (!sessionRegistry.TryGetCharacter(s => s.VisualId == visualId, out var seller))
                    {
                        aliveEntity = null;
                        break;
                    }

                    // A seller on the way out has already left the map; what is still on the shelf goes home with them.
                    if (seller.IsDisconnecting)
                    {
                        return TellGoneAsync(clientSession);
                    }

                    aliveEntity = seller;
                    break;
                case VisualType.Npc:
                    aliveEntity = clientSession.Character.MapInstance.FindNpc(s => s.VisualId == visualId);
                    break;

                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN],
                        visualType);
                    return Task.CompletedTask;
            }

            if (aliveEntity != null)
            {
                if (aliveEntity.Shop is not { } shop)
                {
                    return visualType == VisualType.Player ? TellGoneAsync(clientSession) : Task.CompletedTask;
                }

                if (!npcDialogService.IsOpenWith(clientSession.Character, aliveEntity, NpcDialogWindow.Shop))
                {
                    return Task.CompletedTask;
                }

                var skill = visualType == VisualType.Npc
                    && (amount == null
                        || (amount == ReplaceConfirmed && shop.ShopItems.Values.All(i => i.Slot != slot)))
                        ? shop.ShopSkills.FirstOrDefault(s => s.SkillVNum == slot)?.Skill
                        : null;
                if (skill != null)
                {
                    return BuySkillAsync(clientSession, visualType, visualId, slot, amount, skill);
                }

                if (amount is not { } quantity)
                {
                    return Task.CompletedTask;
                }

                return visualType == VisualType.Npc && npcServices.Offers(aliveEntity, NpcService.FamilyManager)
                    ? familyShopService.BuyAsync(clientSession, aliveEntity, slot)
                    : shopPurchaseService.BuyAsync(clientSession.Character, shop, slot, quantity);
            }

            logger.LogWarning(logLanguage[LogLanguageKey.VISUALENTITY_DOES_NOT_EXIST], visualId);
            return visualType == VisualType.Player ? TellGoneAsync(clientSession) : Task.CompletedTask;
        }

        // The seller closed the shop or left while the buyer was still looking at the shelf.
        private static Task TellGoneAsync(ClientSession buyer) =>
            buyer.SendPacketAsync(new SMemoiPacket { Type = SMemoType.FailPlayer, Message = Game18NConstString.ItemAlreadySold });

        // The client buys a skill with no amount; the replace question answers with the same purchase
        // carrying an amount of one.
        private const short ReplaceConfirmed = 1;

        private async Task BuySkillAsync(ClientSession clientSession, VisualType visualType, long visualId, short slot, short? amount, SkillDto skill)
        {
            var purchase = await skillService.BuyAsync(clientSession.Character, skill, amount == ReplaceConfirmed);
            if (purchase != SkillPurchase.AsksToReplace)
            {
                return;
            }

            await clientSession.SendPacketAsync(new QnaiPacket
            {
                YesPacket = new BuyPacket
                {
                    VisualType = visualType,
                    VisualId = visualId,
                    Slot = slot,
                    Amount = ReplaceConfirmed
                },
                Question = Game18NConstString.AlreadyHavePlusSkill
            });
        }
    }
}
