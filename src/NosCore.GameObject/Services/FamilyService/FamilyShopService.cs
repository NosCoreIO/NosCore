//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyShopService(List<FamilyUpgradeDto> familyUpgrades, IItemCatalog itemCatalog,
        IFamilyUpgradeService capacities, IFamilyHub familyHub, IPubSubHub pubSubHub, IFamilyService familyService,
        IBattleStatsProvider battleStatsProvider)
        : IFamilyShopService
    {
        private List<FamilyUpgradeDto> Offered => familyUpgrades
            .Where(s => Enum.IsDefined(s.UpgradeType))
            .OrderBy(s => s.ItemVNum)
            .ToList();

        public Task OpenAsync(ClientSession session, IAliveEntity manager)
        {
            var family = session.Character.Family;
            return family == null ? Task.CompletedTask : session.SendPacketAsync(GenerateList(manager));
        }

        public async Task BuyAsync(ClientSession session, IAliveEntity manager, short slot)
        {
            var family = session.Character.Family;
            var offered = Offered;
            if (family == null || slot < 0 || slot >= offered.Count)
            {
                return;
            }

            var upgrade = offered[slot];
            FamilyExtensionPurchase? refusal = family.AuthorityOf(session.Character.CharacterId) != FamilyAuthority.Head
                ? FamilyExtensionPurchase.NotHead
                : family.IsOwned(upgrade, capacities)
                    ? FamilyExtensionPurchase.AlreadyPurchased
                    : family.FamilyLevel < upgrade.FamilyLevelMinimum
                        ? FamilyExtensionPurchase.FamilyLevelInsufficient
                        : !family.HasPrevious(upgrade, capacities)
                            ? FamilyExtensionPurchase.PreviousNotPurchased
                            : null;
            if (refusal != null)
            {
                await SendRefusalAsync(session, refusal.Value);
                return;
            }

            if (itemCatalog.GetItem(upgrade.ItemVNum) is not { } upgradeItem)
            {
                return;
            }

            var price = upgradeItem.Price;
            if (session.Character.Gold < price)
            {
                await session.SendPacketAsync(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.InsufficientGoldAvailable });
                return;
            }

            var result = await familyHub.PurchaseExtensionAsync(family.FamilyId, session.Character.CharacterId, upgrade.ItemVNum);
            if (result != FamilyExtensionPurchase.Purchased)
            {
                await SendRefusalAsync(session, result);
                return;
            }

            session.Character.Gold -= price;
            await session.Character.AddGoldAsync();
            await session.SendPacketAsync(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = Game18NConstString.PurchasedItemX,
                ArgumentType = 2,
                Game18NArguments = { upgrade.ItemVNum.ToString() }
            });
            await pubSubHub.SendMessageAsync(new FamilyChangedData { FamilyId = family.FamilyId });

            session.Character.Family = await familyService.GetFamilyAsync(session.Character.CharacterId);
            if (upgrade.UpgradeType == FamilyUpgradeType.AttackAndDefence)
            {
                await session.SendPacketAsync(session.Character.GenerateSc(battleStatsProvider));
            }
        }

        private NInvPacket GenerateList(IAliveEntity manager) => new()
        {
            VisualType = manager.VisualType,
            VisualId = manager.VisualId,
            ShopKind = 100,
            Unknown = 0,
            Items = Offered.Select((upgrade, slot) =>
            {
                if (itemCatalog.GetItem(upgrade.ItemVNum) is not { } item)
                {
                    return null;
                }

                return (NInvItemSubPacket?)new NInvItemSubPacket
                {
                    Type = item.Type.ToPocketType(),
                    Slot = (short)slot,
                    Price = (int)item.Price,
                    RareAmount = 1,
                    VNum = item.VNum
                };
            }).ToList()
        };

        private static Task SendRefusalAsync(ClientSession session, FamilyExtensionPurchase refusal)
        {
            Game18NConstString? message = refusal switch
            {
                FamilyExtensionPurchase.NotHead => Game18NConstString.HeadCanPurchaseOnly,
                FamilyExtensionPurchase.AlreadyPurchased => Game18NConstString.AlreadyPurchased,
                FamilyExtensionPurchase.FamilyLevelInsufficient => Game18NConstString.FamilyLevelInsufficient,
                FamilyExtensionPurchase.PreviousNotPurchased => Game18NConstString.RequestToPurchaseStandardVersionFirst,
                _ => null
            };
            return message == null
                ? Task.CompletedTask
                : session.SendPacketAsync(new MsgiPacket { Type = MessageType.Default, Message = message.Value });
        }
    }
}
