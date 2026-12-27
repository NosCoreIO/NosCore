//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.EngagementService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.ShopService
{
    public class PersonalShopService(IHeuristic distanceCalculator, IMinilandService minilandService, IEngagementService engagements) : IPersonalShopService
    {
        private const int PortalClearance = 6;

        public async Task<bool> CheckPlaceAsync(ClientSession session)
        {
            var character = session.Character;
            var nearPortal = character.MapInstance.Portals.Exists(portal =>
                distanceCalculator.GetDistance((character.PositionX, character.PositionY), (portal.SourceX, portal.SourceY)) <= PortalClearance);
            if (nearPortal)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.OpenShopAwayPortal));
                return false;
            }

            if (engagements.RefusalFor(character, Undertaking.OpenShop) is { } refusal)
            {
                if (refusal.Line is { } line)
                {
                    await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, line));
                }

                return false;
            }

            if (!character.MapInstance.ShopAllowed)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.UseCommercialMapToShop));
                await session.SendPacketAsync(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
                return false;
            }

            return true;
        }

        public async Task OpenAsync(ClientSession session, string? name, IEnumerable<MShopItemSubPacket?> items)
        {
            var character = session.Character;
            if (!engagements.Allows(character, Undertaking.OpenShop))
            {
                return;
            }

            // Built aside and published only once complete, so a buyer never sees a half-filled shop.
            var shop = new Shop();
            var usedSlots = new HashSet<(NoscorePocketType, short)>();
            sbyte shopSlot = -1;
            foreach (var item in items.OfType<MShopItemSubPacket>())
            {
                shopSlot++;
                if (item.Amount == 0)
                {
                    continue;
                }

                var pocket = item.Type.ToNoscorePocketType();
                var inv = character.Inventory.LoadBySlotAndType(item.Slot, pocket);
                if (inv == null)
                {
                    continue;
                }

                if (pocket.IsWorn() || inv.ItemInstance.Amount < item.Amount || item.Amount <= 0 || item.Price < 0
                    || !usedSlots.Add((pocket, item.Slot))
                    || minilandService.IsInstalled(character.CharacterId, inv))
                {
                    await session.SendPacketAsync(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
                    return;
                }

                if (!inv.ItemInstance.CanChangeHands())
                {
                    await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.SomeItemsCannotBeTraded));
                    await session.SendPacketAsync(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
                    return;
                }

                if (!inv.ItemInstance.IsSoldable())
                {
                    await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.ContainsItemsNotForSell));
                    await session.SendPacketAsync(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
                    return;
                }

                shop.ShopItems.TryAdd(shopSlot, new ShopItem
                {
                    Amount = item.Amount,
                    Price = item.Price,
                    Slot = (byte)shopSlot,
                    Type = 0,
                    ItemInstance = inv.ItemInstance
                });
            }

            if (shop.ShopItems.IsEmpty)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NoItemToSell));
                await session.SendPacketAsync(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
                return;
            }

            shop.OwnerCharacter = character;
            shop.MenuType = 3;
            shop.Size = 60;

            var shopName = string.IsNullOrWhiteSpace(name)
                ? ((byte)Game18NConstString.PrivateShop).ToString()
                : name[..Math.Min(name.Length, 20)];
            foreach (var key in shop.Name.Keys.ToList())
            {
                shop.Name[key] = shopName;
            }

            if (!character.TryOpenShop(shop))
            {
                return;
            }

            await character.MapInstance.SendPacketAsync(character.GenerateShop(character.AccountLanguage));
            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.ShopOpened));
            await character.MapInstance.SendPacketAsync(character.GeneratePFlag(), new EveryoneBut(session.ConnectedChannel.Id));
            character.IsSitting = true;
            await session.SendPacketAsync(character.GenerateCond());
            await character.MapInstance.SendPacketAsync(character.GenerateRest());
        }
    }
}
