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
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.WarehouseHub;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TransferService;
using NosCore.PacketHandlers.Shops;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.SaveService
{
    // A player's bag and gold wait in memory for the next save. Code that changes them and also stores something elsewhere
    // stores one action in two steps, and a channel that stops in between keeps only one of them. Such an action goes
    // through one of the shared ways, which this test follows no further.
    [TestClass]
    public class ActionsSavedInStepsTests
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly Type[] SharedWays =
        [
            typeof(IBagTransferService), typeof(ISaveService), typeof(ITransferService), typeof(IParcelPostService), typeof(ICharacterPart),
        ];

        private static readonly Type[] Hubs =
        [
            typeof(IBazaarHub), typeof(IBlacklistHub), typeof(IFamilyHub), typeof(IFriendHub), typeof(IMailHub), typeof(IWarehouseHub),
        ];

        // Hub calls that store nothing, or only credit a family with what its member did.
        private static readonly string[] HarmlessHubCalls =
        [
            nameof(IFamilyHub.AddExperienceAsync), nameof(IFamilyHub.AdvanceQuestsAsync), nameof(IFamilyHub.AdvanceMembersQuestsAsync),
        ];

        private static readonly string[] ReadingPrefixes = ["Get", "Search", "View", "Refresh"];

        private static readonly Type[] Histories = [typeof(FamilyLogDto), typeof(PlayerActionLogDto)];

        private static readonly string[] BagChanges =
        [
            "TryConsume", nameof(IInventoryService.AddItemToPocket), nameof(IInventoryService.AddItemsToPocket), nameof(IInventoryService.PlaceItem),
            nameof(IInventoryService.PlaceItems), nameof(IInventoryService.ConsumeAndAdd), nameof(IInventoryService.RestoreConsumed),
            "RemoveItemAmountFromInventory", "DeleteFromTypeAndSlot", "DeleteById",
        ];

        private static readonly Dictionary<string, string> SafeInSteps = new()
        {
            [nameof(CharacterCreationService)] = "stores the whole character in one transaction of its own",
            [nameof(CharacterSelectionService)] = "loads the character, and gives a new one its miniland",
            [nameof(ExpiredItemService)] = "the furniture is as expired after a crash as before",
            ["Act4RaidService"] = "a family's win is stored in the save of its first winner's reward",
            [nameof(TimeSpaceRunHost)] = "a record that was beaten stays beaten",
            [nameof(MinilandDisconnectHandler)] = "what visitors earned the owner is stored again once the owner is",
            [nameof(NrunPacketHandler)] = "runs one handler out of many",
            ["GeneratedGameEventRoutes"] = "runs the handlers of one event out of many",
        };

        private readonly Dictionary<MethodBase, HashSet<MethodBase>> _calls = [];
        private readonly HashSet<MethodBase> _storesElsewhere = [];
        private readonly HashSet<MethodBase> _changesTheBag = [];

        [TestMethod]
        public void WhatChangesTheBagAndStoresSomethingElsewhereGoesThroughASharedWay()
        {
            ReadTheCode();

            var storing = CallersOf(_storesElsewhere);
            var changing = CallersOf(_changesTheBag);
            var both = _calls.Keys.Where(m => storing.Contains(m) && changing.Contains(m)).ToHashSet();
            var steps = both.Where(m => !_calls[m].Any(both.Contains)).Select(m => Outermost(m).FullName).Distinct().Order().ToList();

            Assert.AreEqual(string.Empty, string.Join(", ", steps),
                "These change a player's bag or gold and store something elsewhere. Use IBagTransferService: TakeOutAsync or PutInAsync when "
                + "this server stores the other side, PayThenAsync when another does.");
        }

        [TestMethod]
        public void TheScanSeesWhatTheSafeOnesDo()
        {
            ReadTheCode(everything: true);

            var both = CallersOf(_storesElsewhere).Intersect(CallersOf(_changesTheBag)).Select(m => Outermost(m).Name).ToHashSet();

            foreach (var (name, reason) in SafeInSteps)
            {
                Assert.IsTrue(both.Contains(name), $"{name} no longer needs its place in {nameof(SafeInSteps)}: {reason}.");
            }
        }

        private void ReadTheCode(bool everything = false)
        {
            var types = new[] { typeof(PlayerComponentBundle).Assembly, typeof(NrunPacketHandler).Assembly }.SelectMany(a => a.GetTypes()).ToList();
            var implementations = types.Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false })
                .SelectMany(t => t.GetInterfaces().Where(i => types.Contains(i)).Select(t.GetInterfaceMap))
                .SelectMany(map => map.InterfaceMethods.Zip(map.TargetMethods))
                .ToLookup(pair => (MethodBase)pair.First, pair => (MethodBase)pair.Second);

            foreach (var method in types.SelectMany(t => t.GetMethods(Declared)))
            {
                var type = Outermost(method);
                if (!IsSharedWay(type) && !Hubs.Any(h => h.IsAssignableFrom(type)) && (everything || !SafeInSteps.ContainsKey(type.Name)))
                {
                    Read(method, implementations);
                }
            }
        }

        private void Read(MethodBase method, ILookup<MethodBase, MethodBase> implementations)
        {
            var calls = _calls[method] = [];
            var called = MethodCalls.In(method).ToList();
            var handsOver = called.Any(c => c.DeclaringType is { } type && IsSharedWay(type));
            foreach (var call in called.Where(c => c.DeclaringType != null && !IsSharedWay(c.DeclaringType)))
            {
                if (StoresElsewhere(call))
                {
                    _storesElsewhere.Add(method);
                }
                else if (ChangesTheBag(call))
                {
                    _changesTheBag.Add(method);
                }
                else if (!(handsOver && call.Name.StartsWith('<')))
                {
                    // A lambda next to a shared way is what it was handed.
                    calls.UnionWith(implementations[call].Append(call).Concat(StateMachinesOf(call)));
                }
            }
        }

        private static bool StoresElsewhere(MethodBase call) =>
            call.DeclaringType is { IsGenericType: true } dao && dao.GetGenericTypeDefinition() == typeof(IDao<,>)
                ? call.Name.StartsWith("Try", StringComparison.Ordinal) && !Histories.Contains(dao.GetGenericArguments()[0])
                : Hubs.Contains(call.DeclaringType) && !HarmlessHubCalls.Contains(call.Name)
                    && !ReadingPrefixes.Any(p => call.Name.StartsWith(p, StringComparison.Ordinal));

        private static bool ChangesTheBag(MethodBase call) => BagChanges.Contains(call.Name)
            || call.DeclaringType == typeof(PlayerComponentBundle) && call.Name is "set_Gold" or "set_BankGold";

        // An async method starts a state machine, which holds its body.
        private static IEnumerable<MethodBase> StateMachinesOf(MethodBase call) => call is { IsGenericMethod: true, Name: "Start" }
            ? call.GetGenericArguments().Select(t => t.IsGenericType ? t.GetGenericTypeDefinition() : t)
                .Select(t => t.GetMethod("MoveNext", Declared)).OfType<MethodBase>()
            : [];

        private HashSet<MethodBase> CallersOf(HashSet<MethodBase> called)
        {
            var callers = _calls.SelectMany(c => c.Value.Select(to => (From: c.Key, To: to))).ToLookup(c => c.To, c => c.From);
            var reached = called.ToHashSet();
            var next = new Queue<MethodBase>(reached);
            while (next.TryDequeue(out var method))
            {
                foreach (var caller in callers[method].Where(reached.Add))
                {
                    next.Enqueue(caller);
                }
            }

            return reached;
        }

        private static bool IsSharedWay(Type type) => SharedWays.Any(way => way.IsAssignableFrom(type));

        private static Type Outermost(MethodBase method) => Outermost(method.DeclaringType.NotNull());

        private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;
    }
}
