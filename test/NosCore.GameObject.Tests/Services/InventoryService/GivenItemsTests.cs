//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGrantService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.NpcExchangeService;
using NosCore.PacketHandlers.Shops;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.InventoryService
{
    // AddItemToPocket puts an item that does not fit nowhere, and a caller that overlooks its answer has lost it.
    [TestClass]
    public class GivenItemsTests
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly Dictionary<string, string> AddDirectly = new()
        {
            [nameof(ItemDeliveryService)] = "is the shared way",
            [nameof(GameObject.Services.InventoryService.InventoryService)] = "moves what the bag already holds",
            [nameof(InventoryServiceExtensions)] = "answers what is left over",
            [nameof(InventoryMoveService)] = "moves what the bag already holds",
            [nameof(CharacterCreationService)] = "fills an empty bag",
            [nameof(ClassChangeService)] = "puts on gear, where nothing is worn",
            [nameof(PartnerStarterGearService)] = "puts on a new partner's gear",
            [nameof(ItemGrantService)] = "a game master's command, which says when there is no room",
            [nameof(NpcExchangeService)] = "asks for room before it takes the price",
        };

        [TestMethod]
        public void AnItemIsGivenThroughTheDeliveryService()
        {
            var callers = new[] { typeof(ItemDeliveryService).Assembly, typeof(NrunPacketHandler).Assembly }
                .SelectMany(assembly => assembly.GetTypes())
                .Where(type => type.GetMethods(Declared).SelectMany(MethodCalls.In).Any(call => call.Name == nameof(IInventoryService.AddItemToPocket)))
                .Select(type => Outermost(type).Name).Distinct().ToList();

            CollectionAssert.AreEquivalent(AddDirectly.Keys, callers,
                $"{nameof(IInventoryService.AddItemToPocket)} is called by {string.Join(", ", callers)}. Use IItemDeliveryService: GiveAsync for what "
                + "was won or paid for, OfferAsync for what the player can come back for.");
        }

        private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;
    }
}
