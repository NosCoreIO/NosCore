//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.NpcExchangeService
{
    public class NpcExchangeService(IInventoryService inventoryService, List<NpcExchangeDto> exchanges, List<NpcExchangeMaterialDto> materials,
            IItemCatalog itemCatalog, IItemGenerationService itemProvider,
            ICardCatalog cardCatalog, IBuffService buffService)
        : INpcExchangeService, ISingletonService
    {
        private readonly ILookup<short, NpcExchangeMaterialDto> _materials = materials.ToLookup(s => s.NpcExchangeId);

        public async Task ExchangeAsync(ClientSession session, NpcComponentBundle npc, NrunRunnerType runner)
        {
            var character = session.Character;
            bool Holds(NpcExchangeMaterialDto material) => character.Inventory.CountItem(material.ItemVNum) >= material.Amount;

            var offered = exchanges.Where(s => s.Runner == runner
                && (s.Dialog == null || s.Dialog == npc.Dialog)
                && itemCatalog.GetItem(s.ItemVNum) is { } item && item.FitsClass(character.Class)).ToList();
            var exchange = offered.FirstOrDefault(s => _materials[s.NpcExchangeId].All(m => Holds(m)))
                ?? offered.FirstOrDefault();
            var cost = exchange == null ? new List<NpcExchangeMaterialDto>() : _materials[exchange.NpcExchangeId].ToList();
            if (exchange == null && character.Class == CharacterClassType.Adventurer
                && exchanges.Any(s => s.Runner == runner && itemCatalog.GetItem(s.ItemVNum)?.ItemType == ItemType.Specialist))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AdventurerCannotReceiveSpecialist));
                return;
            }

            if (exchange == null || cost.Count == 0)
            {
                return;
            }

            if (!cost.All(Holds))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughIngredients));
                return;
            }

            if (!await character.CanPayAsync(exchange.Gold))
            {
                return;
            }

            var given = new List<(short VNum, short Amount)> { (exchange.ItemVNum, exchange.Amount) };
            if (exchange.BonusItemVNum is { } bonus)
            {
                given.Add((bonus, exchange.BonusAmount));
            }

            var instances = given.Select(g => InventoryItemInstance.Create(itemProvider.Create(g.VNum, g.Amount), character.CharacterId))
                .ToList();
            if (!inventoryService.HasRoomFor(character, instances.Select(i => i.ItemInstance).ToList()))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpace));
                return;
            }

            var packets = new List<IPacket>();
            foreach (var material in cost)
            {
                packets.AddRange(inventoryService.RemoveItemAmountByVNum(character, material.ItemVNum, material.Amount));
            }

            if (exchange.Gold > 0)
            {
                packets.Add(character.TakeGold(exchange.Gold));
            }

            foreach (var (instance, (vNum, amount)) in instances.Zip(given))
            {
                if (inventoryService.AddItemToPocket(character, instance) is not { Count: > 0 } received)
                {
                    continue;
                }

                packets.AddRange(received.Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
                packets.Add(character.GenerateSayi(SayColorType.Green, Game18NConstString.ReceivedThisItem,
                    2, vNum.ToString(), amount));
            }

            await session.SendPacketsAsync(packets);
            if (exchange.CardId is { } cardId && cardCatalog.GetCard(cardId) is { } card)
            {
                await buffService.ApplyAsync(character, card, cardCatalog.GetCardBCards(cardId), character);
            }
        }
    }
}
