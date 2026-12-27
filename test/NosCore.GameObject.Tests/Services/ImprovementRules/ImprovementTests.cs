//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.ImprovementRules;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.PacketHandlers.Upgrades;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Data.Enumerations.I18N;
using NosCore.Tests.Shared;
using VerifyMSTest;

namespace NosCore.GameObject.Tests.Services.ImprovementRules
{
    [TestClass]
    public class ImprovementTests : VerifyBase
    {
        private const long Owner = 1;
        private const long SomeoneElse = 2;

        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private const string Introduction = """
            # What can be done to a piece of gear

            Generated from the code by `ImprovementTests`. Each column is something done to a piece, each row what can be
            true of that piece. A dash is no obstacle, `no` a refusal without a word, a name the client's own line that
            says why not, and `depends` an answer that takes more than this one thing, given where the piece is changed.
            The first row that refuses is the one the player hears about.


            """;

        // Whoever changes a piece without asking, and why that is right.
        private static readonly Dictionary<Type, string> DoNotAsk = new()
        {
            [typeof(ShellExtensions)] = "is what the shell improvements call",
            [typeof(GameObject.Services.ShellOptionService.ChampionOptionService)] = "draws the options of a piece that is being made",
            [typeof(GameObject.Services.ItemGenerationService.ItemGenerationService)] = "makes a new piece",
            [typeof(GameObject.Services.ItemGrantService.ItemGrantService)] = "makes a new piece",
            [typeof(GameObject.Services.ProductionService.ChampionProductionService)] = "makes a new piece",
            [typeof(GameObject.Services.CharacterService.CharacterCreationService)] = "makes the pieces a character starts with",
            [typeof(GameObjectMapper)] = "loads a stored piece",
            [typeof(GameObject.Services.FairyBeadService.FairyBeadService)] = "puts a fairy in its bead and takes it out as it was",
            [typeof(GameObject.Services.SpecialistHolderService.SpecialistHolderService)] = "puts a card in its holder and takes it out as it was",
            [typeof(ShellIdentificationHandler)] = "reads a shell that has no options yet",
            [typeof(PrgbPacketHandler)] = "ends an enchantment that has asked",
            [typeof(WearHandler)] = "binds a piece to whoever puts it on",
            [typeof(PerfumeHandler)] = "is for pieces bound to someone else, and changes nothing but the owner",
            [typeof(ReleaseScrollHandler)] = "is for a fixed level, and frees it",
            [typeof(RuneRepairHandler)] = "is for damaged runes, and repairs them",
            [typeof(SoulRevivalHandler)] = "is for a destroyed soul, and brings it back",
            [typeof(FairyOverchargeRemovalHandler)] = "is for an overcharged fairy, and ends that",
            [typeof(CellonEraserHandler)] = "takes every option off a jewel, whatever is true of it",
            [typeof(MagicEraserHandler)] = "takes every option off a weapon or an armour, whatever is true of it",
        };

        // Each yes or no a piece has that is not a condition, and what it is instead.
        private static readonly Dictionary<string, string> NotConditions = new()
        {
            [nameof(ItemDto.Flag1)] = "is on one box only",
            [nameof(ItemDto.Flag2)] = "is on mounts, raid items and partner gear; what it means is not known",
            [nameof(ItemDto.Flag3)] = "changes a Miniland object's tooltip",
            [nameof(ItemDto.Flag4)] = "is on items used on another item",
            [nameof(ItemDto.Flag6)] = "is on materials, and the client never reads it",
            [nameof(ItemDto.Flag7)] = "changes how headgear is drawn",
            [nameof(ItemDto.Flag8)] = "adds a word to the item's name",
            [nameof(ItemDto.Flag9)] = "is on beads, medals and raid seals",
            [nameof(ItemDto.RequireBinding)] = "binds the piece once worn; the binding is the condition",
            [nameof(ItemDto.IsDroppable)] = "only matters for dropping it",
            [nameof(ItemDto.IsSoldable)] = "only matters for selling it",
            [nameof(ItemDto.IsColored)] = "says the piece can be dyed",
            [nameof(ItemDto.RestoresAllHp)] = "is a potion's",
            [nameof(ItemDto.RestoresAllMp)] = "is a potion's",
            [nameof(ItemDto.IsMinilandActionable)] = "is a Miniland object's",
            [nameof(ItemDto.IsConsumable)] = "is not on gear",
            [nameof(ItemDto.OnlyForBoundItems)] = "is a scroll's or an amulet's; the condition it asks about is Unbound",
            [nameof(ItemDto.RollsShellOptions)] = "is an amulet's",
            [nameof(ItemDto.OnlyInTalentArena)] = "is a potion's",
            [nameof(ItemDto.IsWarehouse)] = "is a Miniland object's",
            [nameof(ItemDto.IsRaidItem)] = "is a raid seal's",
            [nameof(ItemDto.IsHardcoreRaidSeal)] = "is a raid seal's",
            [nameof(ItemDto.WornEffectFollowsClass)] = "changes how the piece is drawn",
            [nameof(ItemDto.ConsumedOnMount)] = "is a mount's",
            [nameof(ItemDto.NoPartyExperienceWhileRidden)] = "is a mount's",
            [nameof(ItemDto.SpeedBoostTeleportsRandomly)] = "is a mount's",
            [nameof(ItemDto.HoldsOnlyTopStarPets)] = "is a bead's",
            [nameof(WearableInstanceDto.IsEmpty)] = "is nothing the server reads",
        };

        private static IEnumerable<(string Name, Improvement Improvement)> Improvements =>
            typeof(Improvement).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(Improvement))
                .Select(f => (f.Name, f.GetValue(null) as Improvement ?? throw new InvalidOperationException(f.Name)));

        [TestMethod]
        public async Task TheDocumentationShowsWhatEachPieceAllows()
        {
            var improvements = Improvements.ToList();
            var page = new StringBuilder(Introduction);
            page.Append($"| | {string.Join(" | ", improvements.Select(i => i.Name))} |\n|---|{string.Concat(improvements.Select(_ => "---|"))}\n");
            foreach (var condition in GearConditions.All)
            {
                page.Append($"| {condition} | {string.Join(" | ", improvements.Select(i => Answer(i.Improvement.For(condition))))} |\n");
            }

            await Verify(page.ToString(), "md").UseDirectory("../../../../documentation").UseFileName("improvements");
        }

        private static string Answer(Ruling ruling) =>
            ruling.IsWeighed ? "depends" : !ruling.IsRefused ? "-" : ruling.Line?.ToString() ?? "no";

        [TestMethod]
        public void AnOrdinaryPieceOfOnesOwnIsInNoOtherCondition() =>
            CollectionAssert.AreEqual(new[] { GearCondition.Ordinary }, Conditions(Weapon()));

        [TestMethod]
        [DataRow(GearCondition.LookChanged)]
        [DataRow(GearCondition.Timed)]
        [DataRow(GearCondition.Limited)]
        [DataRow(GearCondition.Untradable)]
        [DataRow(GearCondition.Unbound)]
        [DataRow(GearCondition.BoundToAnother)]
        [DataRow(GearCondition.PartnerGear)]
        [DataRow(GearCondition.Champion)]
        [DataRow(GearCondition.FixedLevel)]
        [DataRow(GearCondition.SoulDestroyed)]
        [DataRow(GearCondition.RuneDamaged)]
        [DataRow(GearCondition.RuneDissolved)]
        [DataRow(GearCondition.ShellDissolved)]
        [DataRow(GearCondition.Overcharged)]
        [DataRow(GearCondition.Restored)]
        [DataRow(GearCondition.EffectLocked)]
        [DataRow(GearCondition.HasOptions)]
        [DataRow(GearCondition.HasRunes)]
        [DataRow(GearCondition.CombinesOnlyWithItself)]
        public void WhatIsTrueOfAPieceIsSeen(GearCondition condition) => Assert.Contains(condition, Conditions(In(condition)));

        [TestMethod]
        public void EveryConditionIsTried() =>
            CollectionAssert.AreEquivalent(GearConditions.All.Except([GearCondition.Ordinary]).ToArray(), typeof(ImprovementTests)
                .GetMethod(nameof(WhatIsTrueOfAPieceIsSeen))?.GetCustomAttributes<DataRowAttribute>()
                .Select(row => row.Data[0]).ToArray());

        [TestMethod]
        public void TheFirstConditionThatRefusesGivesTheAnswer()
        {
            var weapon = Weapon();
            weapon.BoundCharacterId = SomeoneElse;
            weapon.IsRuneDamaged = true;

            Assert.AreEqual(Ruling.RefusedWith(Game18NConstString.CannotCarveNotYourWeapon), Improvement.CarveRune.RefusalFor(weapon, Owner));
        }

        [TestMethod]
        public void AConditionThatIsWeighedElsewhereDoesNotRefuse() =>
            Assert.IsNull(Improvement.UpgradeEquipment.RefusalFor(In(GearCondition.FixedLevel), Owner));

        // Without this, a new column that limits what may be done to a piece is read by nobody.
        [TestMethod]
        public void EveryYesOrNoOfAPieceIsAConditionOrSaysWhyNot()
        {
            var unread = YesOrNo(typeof(ItemDto)).Where(flag => !ChangesConditions(flag, piece => piece.Item))
                .Concat(YesOrNo(typeof(WearableInstanceDto)).Where(flag => !ChangesConditions(flag, piece => piece)))
                .Select(flag => flag.Name).ToList();

            CollectionAssert.AreEquivalent(NotConditions.Keys, unread,
                $"{string.Join(", ", unread.Except(NotConditions.Keys))} of a piece is neither a {nameof(GearCondition)} nor explained here.");
        }

        // Without this, a new way to change a piece ignores what is true of it.
        [TestMethod]
        public void WhoeverChangesAPieceAsksWhetherItMayBeChanged()
        {
            string[] changes = [nameof(WearableInstanceDto.Upgrade), nameof(WearableInstanceDto.Rare), nameof(WearableInstanceDto.Runes),
                nameof(WearableInstanceDto.AppearanceVNum), nameof(WearableInstanceDto.IsFixed), nameof(WearableInstanceDto.IsRuneDamaged),
                nameof(WearableInstanceDto.IsRuneDissolved), nameof(WearableInstanceDto.IsShellDissolved),
                nameof(WearableInstanceDto.IsOvercharged), nameof(WearableInstanceDto.IsRestored), nameof(WearableInstanceDto.ShellUpgrades),
                nameof(WearableInstanceDto.BoundCharacterId), nameof(SpecialistInstanceDto.SpStoneUpgrade)];
            string[] helpers = [nameof(EquipmentOptionExtensions.ChangeOptions), nameof(ShellExtensions.LowerShell),
                nameof(ShellExtensions.ResetShellUpgrades), nameof(WearableInstance.SetRarityPoint)];
            string[] asks = [nameof(Improvement.RefusalFor), nameof(TargetedItemExtensions.RefusesAsync)];
            var setters = changes.Select(change => $"set_{change}").ToList();

            var forgetful = new[] { typeof(Improvement).Assembly, typeof(PrfixPacketHandler).Assembly }
                .SelectMany(assembly => assembly.GetTypes())
                .Where(type => !Outermost(type).IsAssignableTo(typeof(UpgradeOperation)))
                .SelectMany(type => type.GetMethods(Declared).SelectMany(MethodCalls.In).Select(call => (Caller: Outermost(type), Call: call)))
                .ToLookup(call => call.Caller, call => call.Call)
                .Where(caller => caller.Any(call => helpers.Contains(call.Name)
                        || (setters.Contains(call.Name) && typeof(IItemInstanceDto).IsAssignableFrom(call.DeclaringType)))
                    && !caller.Any(call => asks.Contains(call.Name)))
                .Select(caller => caller.Key).ToList();

            CollectionAssert.AreEquivalent(DoNotAsk.Keys, forgetful,
                $"{string.Join(", ", forgetful.Except(DoNotAsk.Keys).Select(type => type.Name))} changed a piece without asking its {nameof(Improvement)}.");
        }

        private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;

        private static IEnumerable<PropertyInfo> YesOrNo(Type type) => type.GetProperties()
            .Where(p => p.CanWrite && (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) == typeof(bool));

        private static bool ChangesConditions(PropertyInfo flag, Func<WearableInstance, object> of)
        {
            var (yes, no) = (Weapon(), Weapon());
            flag.SetValue(of(yes), true);
            flag.SetValue(of(no), false);
            return !Conditions(yes).SequenceEqual(Conditions(no));
        }

        private static GearCondition[] Conditions(IItemInstance piece) => piece.ConditionsFor(Owner).ToArray();

        private static WearableInstance Weapon() => new(new Item
        {
            VNum = 1, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, IsTradable = true, IsSoldable = true, IsDroppable = true
        }, NullLogger<WearableInstance>.Instance, Mock.Of<ILogLanguageLocalizer<LogLanguageKey>>())
        {
            BoundCharacterId = Owner
        };

        private static IItemInstance In(GearCondition condition)
        {
            var weapon = Weapon();
            switch (condition)
            {
                case GearCondition.LookChanged:
                    weapon.AppearanceVNum = 2;
                    break;
                case GearCondition.Timed:
                    weapon.Item.ItemValidTime = 3600;
                    break;
                case GearCondition.Limited:
                    weapon.IsLimited = true;
                    break;
                case GearCondition.Untradable:
                    weapon.MadeFrom = new Item { IsTradable = false };
                    break;
                case GearCondition.Unbound:
                    weapon.BoundCharacterId = null;
                    break;
                case GearCondition.BoundToAnother:
                    weapon.BoundCharacterId = SomeoneElse;
                    break;
                case GearCondition.PartnerGear:
                    weapon.Item.ItemSubType = 12;
                    break;
                case GearCondition.Champion:
                    weapon.Item.IsHeroic = true;
                    break;
                case GearCondition.FixedLevel:
                    weapon.IsFixed = true;
                    break;
                case GearCondition.SoulDestroyed:
                    return new SpecialistInstance(weapon.Item) { Rare = SpecialistCardOperation.DestroyedSoulRare };
                case GearCondition.RuneDamaged:
                    weapon.IsRuneDamaged = true;
                    break;
                case GearCondition.RuneDissolved:
                    weapon.IsRuneDissolved = true;
                    break;
                case GearCondition.ShellDissolved:
                    weapon.IsShellDissolved = true;
                    break;
                case GearCondition.Overcharged:
                    weapon.IsOvercharged = true;
                    break;
                case GearCondition.Restored:
                    weapon.IsRestored = true;
                    break;
                case GearCondition.EffectLocked:
                    weapon.EquipmentOptions = [new EquipmentOptionDto { IsLocked = true }];
                    break;
                case GearCondition.HasOptions:
                    weapon.EquipmentOptions = [new EquipmentOptionDto()];
                    break;
                case GearCondition.HasRunes:
                    weapon.Runes = [new CarvedRune(default, 1, false)];
                    break;
                case GearCondition.CombinesOnlyWithItself:
                    weapon.Item.CombinesOnlyWithItself = true;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(condition), condition, null);
            }

            return weapon;
        }
    }
}
