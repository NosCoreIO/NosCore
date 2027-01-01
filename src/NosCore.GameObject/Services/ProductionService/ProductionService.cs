//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Algorithm.DropRarityService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.HiddenTimeSpaceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.Production;
using NosCore.Packets.ServerPackets.UI;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ProductionService
{
    public class ProductionService(IInventoryService inventoryService, IItemGenerationService itemProvider, IHeuristic distanceCalculator,
            List<RecipeDto> recipes, List<RecipeItemDto> recipeItems, IGameEventDispatcher gameEvents, IQuestService questService,
            IItemCatalog itemCatalog, IHiddenTimeSpaceService hiddenTimeSpaceService, IChampionProductionService championProduction,
            IRandomProvider random, IDropRarityService dropRarity, INpcDialogService npcDialogService, IClock clock)
        : IProductionService, ISingletonService
    {
        private const int MaxDistance = 5;
        private const uint ProducedEffect = 1324;

        private readonly Dictionary<short, List<Recipe>> _scrollRecipes = LoadScrollRecipes(recipes, recipeItems);
        private readonly ILookup<short, Recipe> _dishes = LoadDishes(recipes, recipeItems, itemCatalog);

        public Task OpenAsync(ClientSession session, NpcComponentBundle npc)
        {
            CloseCooking(session);
            var recipes = npc.Recipes ?? new List<Recipe>();
            if (recipes.Count == 0 || !recipes.All(s => s.IsExchange))
            {
                var made = recipes.Where(s => !s.IsExchange).ToList();
                return OpenAsync(session, made, made.Any(TakesAnyShell) ? WindowType.ProduceShellPowder : WindowType.Production);
            }

            return session.SendPacketsAsync(new IPacket[]
            {
                new MlistExchangePacket { ItemVNums = Listed(recipes) },
                new WopenPacket { Type = WindowType.Exchange }
            });
        }

        public Task OpenScrollAsync(ClientSession session, short scrollSlot, short scrollVNum)
        {
            var scrollRecipes = _scrollRecipes.GetValueOrDefault(scrollVNum) ?? new List<Recipe>();
            // A time-space piece only opens on the energy field of the stone it makes.
            var stones = scrollRecipes.Select(s => itemCatalog.GetItem(s.ItemVNum))
                .OfType<ItemDto>().Where(s => s.Effect == ItemEffectType.HiddenTimeSpaceStone).ToList();
            if (stones.Count > 0 && !stones.Any(s => hiddenTimeSpaceService.CanRaise(session.Character, s)))
            {
                return session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseIt));
            }

            CloseCooking(session);
            npcDialogService.OpenRemotely(session.Character, NpcDialogWindow.ProductionScroll, item: itemCatalog.GetItem(scrollVNum));
            return OpenAsync(session, scrollRecipes,
                new WopenPacket { Type = WindowType.Production2, Argument = (byte)scrollSlot, Argument2 = scrollVNum });
        }

        private Task OpenAsync(ClientSession session, List<Recipe> recipes, WindowType window) =>
            OpenAsync(session, recipes, new WopenPacket { Type = window });

        private Task OpenAsync(ClientSession session, List<Recipe> recipes, WopenPacket window)
        {
            return session.SendPacketsAsync(new IPacket[]
            {
                new MlistPacket
                {
                    ItemVNums = Listed(recipes),
                    Buttons = recipes.Any(RemakesChampionGear) ? MlistButtons.KeepOrRandomOptions : null
                },
                window
            });
        }

        private static List<short> Listed(IEnumerable<Recipe> recipes) =>
            recipes.Where(s => s.Amount > 0).Select(s => s.ItemVNum).ToList();

        public Task ShowRecipeAsync(ClientSession session, short itemVNum)
        {
            if (session.Character.NpcDialog is { Window: NpcDialogWindow.Cooking } dialog)
            {
                return Dish(dialog, itemVNum) is { } dish
                    ? session.SendPacketAsync(new MlistMaterialsPacket { Amount = dish.Amount, Materials = Materials(dish), EndOfList = 0 })
                    : Task.CompletedTask;
            }

            var recipe = FindRecipe(session, itemVNum);
            if (recipe == null || recipe.IsExchange)
            {
                return Task.CompletedTask;
            }

            return session.SendPacketAsync(new MlistMaterialsPacket { Amount = recipe.Amount, Materials = Materials(recipe) });
        }

        public Task ShowExchangeAsync(ClientSession session, short itemVNum)
        {
            var recipe = FindRecipe(session, itemVNum);
            if (recipe is not { IsExchange: true })
            {
                return Task.CompletedTask;
            }

            return session.SendPacketAsync(new MlistExchangeCostPacket { Amount = recipe.Amount, Materials = Materials(recipe) });
        }

        private static List<MlistMaterialSubPacket> Materials(Recipe recipe) =>
            recipe.Items.Where(s => s.Amount > 0)
                .Select(s => new MlistMaterialSubPacket { VNum = s.ItemVNum, Amount = s.Amount })
                .ToList();

        public bool HasDishes(short stationVNum) => _dishes.Contains(stationVNum);

        public Task OpenCookingAsync(ClientSession session, NpcComponentBundle station)
        {
            CloseCooking(session);
            npcDialogService.Open(session.Character, station, NpcDialogWindow.Cooking);
            return session.SendPacketsAsync(new IPacket[]
            {
                new MlistPacket { ItemVNums = Listed(_dishes[station.VNum]), EndOfList = PdtsePacket.CookingMarker },
                new WopenPacket { Type = WindowType.Production2 }
            });
        }

        private Recipe? Dish(NpcDialog dialog, short itemVNum) =>
            dialog.OwnerVNum is { } vnum
                ? _dishes[vnum].FirstOrDefault(r => r.ItemVNum == itemVNum)
                : null;

        public void CloseCooking(ClientSession session)
        {
            var character = session.Character;
            if (character.NpcDialog?.Window == NpcDialogWindow.Cooking)
            {
                character.NpcDialog = null;
            }

            if (character.PendingDelayType == DelayPacketType.Cooking)
            {
                character.CancelDelay();
            }
        }

        public async Task CookAsync(ClientSession session, short itemVNum, long? stationId)
        {
            var character = session.Character;
            if (character.NpcDialog is not { Window: NpcDialogWindow.Cooking } dialog
                || dialog.MapInstanceId != character.MapInstanceId || Dish(dialog, itemVNum) is not { } recipe)
            {
                return;
            }

            // The window can still preview dishes and start a bar after its station has gone.
            var now = clock.GetCurrentInstant();
            var target = (dialog, itemVNum);
            if (stationId == null)
            {
                await character.StartDelayAsync(new DelayPacket
                {
                    Type = DelayPacketType.Cooking, Delay = 3000, Packet = PdtsePacket.FinishCooking(itemVNum, dialog.OwnerId)
                }, target, now);
                return;
            }

            if (stationId != dialog.OwnerId || !character.TryCompleteDelay(DelayPacketType.Cooking, target, now))
            {
                return;
            }

            var station = npcDialogService.FindOpenNpc(character, NpcDialogWindow.Cooking);
            character.NpcDialog = null;
            if (station is not { IsAlive: true } npc || npc.VNum != dialog.OwnerVNum
                || npc.World.TryGetComponent<ExpiryComponent>(npc.Entity) is not { } expiry || expiry.ExpiresAt <= now)
            {
                await session.SendPacketAsync(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
                return;
            }

            await ProduceAsync(session, recipe, null, false, PdtseOption.None);
        }

        public Task ProduceAsync(ClientSession session, short itemVNum, short? equipmentSlot = null,
            bool? useLimitedMaterials = null, PdtseOption option = PdtseOption.None) =>
            FindRecipe(session, itemVNum) is { } recipe
                ? ProduceAsync(session, recipe, equipmentSlot, useLimitedMaterials, option)
                : Task.CompletedTask;

        private async Task ProduceAsync(ClientSession session, Recipe recipe, short? equipmentSlot,
            bool? useLimitedMaterials, PdtseOption option)
        {
            var character = session.Character;
            var inventory = character.Inventory;
            var consumed = Consumption(inventory, recipe, equipmentSlot, useLimitedMaterials);
            if (consumed == null)
            {
                await RefuseAsync(session, Game18NConstString.NotEnoughIngredients);
                return;
            }

            var sacrificed = RemakesChampionGear(recipe)
                ? consumed.Select(c => c.Source.ItemInstance).First(s => championProduction.IsChampionGear(s.Item))
                : null;
            if (sacrificed != null && !championProduction.HasOptions(sacrificed))
            {
                await RefuseAsync(session, Game18NConstString.EquipmentMustHaveOptionsForProduction);
                return;
            }

            var result = itemCatalog.GetItem(recipe.ItemVNum);
            if (result is { Effect: ItemEffectType.HiddenTimeSpaceStone })
            {
                await hiddenTimeSpaceService.RaiseAsync(session, result, recipe.Items);
                return;
            }

            if (questService.TakesQuestItem(character, recipe.ItemVNum, QuestItemSource.Production))
            {
                // The produced item goes to the quest instead of the bag, so no pdti follows.
                await questService.CountQuestItemAsync(character, recipe.ItemVNum, recipe.Amount, QuestItemSource.Production);
                await session.SendPacketsAsync(consumed.Select(c =>
                    inventoryService.RemoveItemAmountFromInventory(character, c.Amount, c.Source.ItemInstanceId)
                        .GeneratePocketChange(c.Source.Type.ToPocketType(), c.Source.Slot)).ToList());
                return;
            }

            // Use the reputation shop's weights until the odds for NPC production are known.
            var rollsRarity = recipe is { MapNpcId: not null, IsExchange: false }
                && result is { Type: NoscorePocketType.Equipment, ItemType: ItemType.Weapon or ItemType.Armor }
                && !consumed.Any(c => c.Source.Type == NoscorePocketType.Equipment);
            var rarity = rollsRarity
                ? dropRarity.GetReputationShopRarity(random.Next(0, dropRarity.ReputationShopRollRange))
                : (sbyte)0;
            var product = sacrificed == null
                ? itemProvider.Create(recipe.ItemVNum, recipe.Amount, rarity)
                : championProduction.Create(recipe.ItemVNum, recipe.Amount, sacrificed, option == PdtseOption.KeepOptions);
            product.IsLimited = consumed.Any(c => c.Source.ItemInstance.IsLimited);
            var produced = inventoryService.ConsumeAndAdd(character, consumed,
                [InventoryItemInstance.Create(product, character.CharacterId)]);
            if (produced == null || produced.Count == 0)
            {
                await RefuseAsync(session, Game18NConstString.FullInventory);
                return;
            }

            var packets = new List<IPacket>();
            foreach (var stack in consumed.Select(c => c.Source).DistinctBy(c => c.ItemInstanceId))
            {
                var left = inventory.LoadBySlotAndType(stack.Slot, stack.Type);
                packets.Add((left?.ItemInstanceId == stack.ItemInstanceId ? left : null)
                    .GeneratePocketChange(stack.Type.ToPocketType(), stack.Slot));
            }

            packets.AddRange(produced.Select(s => s.GeneratePocketChange(s.Type.ToPocketType(), s.Slot)));
            var item = produced[0].ItemInstance;
            packets.Add(new PdtiPacket
            {
                Type = PdtiPacketType.Produced,
                Vnum = item.ItemVNum,
                RecipeAmount = recipe.Amount,
                Slot = produced[0].Slot,
                ItemUpgrade = item.Upgrade,
                Rare = item.Rare
            });
            packets.Add(new GuriPacket
            {
                Type = GuriPacketType.AfterSumming,
                Argument = 1,
                EntityId = character.CharacterId,
                Value = ProducedEffect,
                SecondValue = 0
            });
            packets.Add(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ItemProduced, 1, (int)item.ItemVNum));
            await session.SendPacketsAsync(packets);
            await gameEvents.RaiseAsync(new ItemProducedEvent(character, item.ItemVNum, recipe.Amount));
        }

        // A refusal closes the production window.
        private static async Task RefuseAsync(ClientSession session, Game18NConstString reason)
        {
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, reason));
            await session.SendPacketAsync(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
        }

        // The materials are taken before the product is placed, so a slot they empty can hold it. The piece of equipment
        // the player put in the window goes first. Null when a material, or that piece, is missing.
        private List<(InventoryItemInstance Source, short Amount)>? Consumption(Inventory inventory, Recipe recipe,
            short? equipmentSlot, bool? useLimitedMaterials)
        {
            var stacks = inventory.Values.Where(s => !s.Type.IsWorn() && s.ItemInstance != null
                    && (useLimitedMaterials != false || !s.ItemInstance.IsLimited))
                .OrderByDescending(s => IsChosen(s, equipmentSlot))
                .ThenBy(s => s.ItemInstance.IsLimited != (useLimitedMaterials == true))
                .ThenBy(s => s.Type).ThenBy(s => s.Slot).ToList();
            var consumed = new List<(InventoryItemInstance Source, short Amount)>();
            foreach (var material in recipe.Items)
            {
                int amount = material.Amount;
                foreach (var stack in stacks.Where(s => IsMaterial(s.ItemInstance, material.ItemVNum)))
                {
                    if (amount <= 0)
                    {
                        break;
                    }

                    var taken = (short)Math.Min(amount, stack.ItemInstance.Amount);
                    consumed.Add((stack, taken));
                    amount -= taken;
                }

                if (amount > 0)
                {
                    return null;
                }
            }

            return equipmentSlot == null || consumed.Any(c => IsChosen(c.Source, equipmentSlot)) ? consumed : null;
        }

        private static bool IsChosen(InventoryItemInstance stack, short? equipmentSlot) =>
            stack.Type == NoscorePocketType.Equipment && stack.Slot == equipmentSlot;

        // Some recipes ask for any shell of a rarity, through an item that stands for them all.
        private bool IsMaterial(IItemInstance item, short materialVNum) =>
            item.ItemVNum == materialVNum
            || (itemCatalog.GetItem(materialVNum) is { AnyShellMaximumRarity: > 0 } anyShell
                && item.Item.ItemType == ItemType.Shell
                && item.Rare >= anyShell.AnyShellMinimumRarity && item.Rare <= anyShell.AnyShellMaximumRarity);

        private bool RemakesChampionGear(Recipe recipe) =>
            championProduction.IsChampionGear(itemCatalog.GetItem(recipe.ItemVNum))
            && recipe.Items.Any(s => championProduction.IsChampionGear(itemCatalog.GetItem(s.ItemVNum)));

        private bool TakesAnyShell(Recipe recipe) =>
            recipe.Items.Any(s => itemCatalog.GetItem(s.ItemVNum) is { AnyShellMaximumRarity: > 0 });

        private Recipe? FindRecipe(ClientSession session, short itemVNum)
        {
            var character = session.Character;
            if (npcDialogService.IsOpen(character, NpcDialogWindow.ProductionScroll)
                && character.NpcDialog?.OpenedBy?.VNum is { } openScroll
                && FindScrollRecipe(character, itemVNum, s => s == openScroll) is { } opened)
            {
                return opened;
            }

            Recipe? recipe = null;
            character.MapInstance.FindNpc(npc =>
            {
                if (distanceCalculator.GetDistance((character.PositionX, character.PositionY), (npc.PositionX, npc.PositionY)) > MaxDistance)
                {
                    return false;
                }

                recipe = npc.Recipes?.FirstOrDefault(s => s.ItemVNum == itemVNum && s.Amount > 0);
                return recipe != null;
            });

            return recipe ?? FindScrollRecipe(character, itemVNum, _ => true);
        }

        private Recipe? FindScrollRecipe(PlayerComponentBundle character, short itemVNum, Func<short, bool> isScroll) =>
            _scrollRecipes.Where(s => isScroll(s.Key) && character.Inventory.CountItem(s.Key) > 0)
                .SelectMany(s => s.Value)
                .FirstOrDefault(s => s.ItemVNum == itemVNum && s.Amount > 0);

        private static ILookup<short, Recipe> LoadDishes(List<RecipeDto> recipes, List<RecipeItemDto> recipeItems, IItemCatalog items)
        {
            var dishes = recipes.Where(s => s.StationVNum != null && s.StationSlot != null && s.Amount > 0 && items.GetItem(s.ItemVNum) != null)
                .ToDictionary(s => s.RecipeId, GameObjectMapper.ToRecipe);
            foreach (var material in recipeItems.Where(m => dishes.ContainsKey(m.RecipeId)).OrderBy(m => m.RecipeItemId))
            {
                dishes[material.RecipeId].Items.Add(material);
            }

            return dishes.Values.Where(s => s.Items.Count > 0 && s.Items.All(m => m.Amount > 0 && items.GetItem(m.ItemVNum) != null))
                .OrderBy(s => s.StationSlot).ToLookup(s => s.StationVNum.GetValueOrDefault());
        }

        private static Dictionary<short, List<Recipe>> LoadScrollRecipes(List<RecipeDto> recipes, List<RecipeItemDto> recipeItems)
        {
            var items = recipeItems.GroupBy(s => s.RecipeId).ToDictionary(s => s.Key, s => s.ToList());
            return recipes.Where(s => s.ScrollVNum != null)
                .GroupBy(s => s.ScrollVNum.GetValueOrDefault())
                .ToDictionary(s => s.Key, s => s.Select(r => new Recipe
                {
                    RecipeId = r.RecipeId,
                    ScrollVNum = r.ScrollVNum,
                    ItemVNum = r.ItemVNum,
                    Amount = r.Amount,
                    Items = items.GetValueOrDefault(r.RecipeId) ?? new List<RecipeItemDto>()
                }).ToList());
        }
    }
}
