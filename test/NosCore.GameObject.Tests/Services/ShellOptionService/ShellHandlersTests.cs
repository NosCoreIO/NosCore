//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using ServerGuriPacket = NosCore.Packets.ServerPackets.UI.GuriPacket;

namespace NosCore.GameObject.Tests.Services.ShellOptionService
{
    [TestClass]
    public class ShellHandlersTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ShellTestBench _bench;
        private InventoryItemInstance _shell;
        private InventoryItemInstance _equipment;
        private InventoryItemInstance _consumable;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _bench = new ShellTestBench();
            _bench.Random.Setup(r => r.NextDouble()).Returns(0d);
            World.Inject<IShellOptionService>(_bench.Service);
            World.Inject(_bench.Random.Object);
        }

        [TestMethod]
        public async Task UsingARainbowPearlAsksForAShell()
        {
            await new Spec("Using a Rainbow Pearl puts the client in shell-picking mode")
                .Given(_PearlsInTheInventory, (short)20)
                .WhenAsync(UsingThePearl)
                .Then(TheShellPickerShouldOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task IdentifyingAShellRollsItsOptionsAndSpendsPearls()
        {
            await new Spec("A level 60 rarity 5 shell costs 11 pearls and gets its options")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(_PearlsInTheInventory, (short)20)
                .WhenAsync(PickingTheShellToIdentify)
                .Then(TheShellShouldHave_Options, 3)
                .And(PearlsLeftShouldBe_, 9)
                .And(Message_ShouldBeSent, Game18NConstString.OptionsIdentified)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task IdentifyingNeedsEnoughPearls()
        {
            await new Spec("Without enough pearls the shell stays unidentified")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(_PearlsInTheInventory, (short)10)
                .WhenAsync(PickingTheShellToIdentify)
                .Then(TheShellShouldHave_Options, 0)
                .And(PearlsLeftShouldBe_, 10)
                .And(Message_ShouldBeSent, Game18NConstString.NotEnoughPearls)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShellIsIdentifiedOnlyOnce()
        {
            await new Spec("An identified shell is not rolled again")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(_PearlsInTheInventory, (short)20)
                .WhenAsync(PickingTheShellToIdentify)
                .Then(TheShellShouldHave_Options, 1)
                .And(PearlsLeftShouldBe_, 20)
                .And(Message_ShouldBeSent, Game18NConstString.OptionsAlreadyIdentified)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingAShellAsksFirst()
        {
            await new Spec("Dropping an identified shell on a weapon asks before binding it")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .WhenAsync(DroppingTheShellWithMode_, (short)0)
                .Then(TheQuestion_ShouldBeAsked, Game18NConstString.AskAddOptions)
                .And(TheEquipmentShouldHave_Options, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmedShellMovesItsOptionsOntoTheWeapon()
        {
            await new Spec("Confirming moves the shell's options onto the weapon, binds it and uses the shell up")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(TheEquipmentShouldHave_Options, 1)
                .And(TheNewOptionsAreItsOwnAndWaitForTheNextSave)
                .And(TheEquipmentShouldBeBoundWithShellRarity_, (byte)5)
                .And(TheShellShouldBeGone)
                .And(Message_ShouldBeSent, Game18NConstString.OptionHasBeenAdded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShellCanGoOnTheWornWeapon()
        {
            await new Spec("A shell dropped on the worn weapon moves its options onto it")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentIsWorn)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(TheEquipmentShouldHave_Options, 1)
                .And(Message_ShouldBeSent, Game18NConstString.OptionHasBeenAdded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponShellDoesNotFitArmour()
        {
            await new Spec("A weapon shell is refused by armour")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Armor, (short)5, (byte)70)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(Message_ShouldBeSent, Game18NConstString.IncorrectEquipmentAndOptionType)
                .And(TheEquipmentShouldHave_Options, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnidentifiedShellIsRefused()
        {
            await new Spec("A shell must be identified before it goes on equipment")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(Message_ShouldBeSent, Game18NConstString.CantInsertUnidentifiedShells)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWeaponMustBeAtLeastAsRareAsTheShell()
        {
            await new Spec("A rarity 5 shell is refused by a rarity 4 weapon")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)4, (byte)70)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(Message_ShouldBeSent, Game18NConstString.ItemRarityTooLow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWeaponMustReachTheShellLevel()
        {
            await new Spec("A level 60 shell is refused by a level 50 weapon")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)50)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(Message_ShouldBeSent, Game18NConstString.NoItemInsertionLevelTooLow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReplacingOptionsCanBreakTheShell()
        {
            await new Spec("Over existing options a failed half-chance destroys the shell and keeps the old options")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentHasTwoOptions)
                .And(EveryRollIs_, 0.9d)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(TheEquipmentShouldHave_Options, 2)
                .And(TheShellShouldBeGone)
                .And(Message_ShouldBeSent, Game18NConstString.ShellBroken)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMagicEraserRemovesEveryOption()
        {
            await new Spec("The Magic Eraser clears a weapon's options and is used up")
                .Given(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentHasTwoOptions)
                .And(AMagicEraser)
                .WhenAsync(DroppingTheEraser)
                .Then(TheEquipmentShouldHave_Options, 0)
                .And(ErasersLeftShouldBe_, 0)
                .And(Message_ShouldBeSent, Game18NConstString.AllOptionsRemoved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMagicEraserNeedsOptions()
        {
            await new Spec("The Magic Eraser is kept when the weapon has no option")
                .Given(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(AMagicEraser)
                .WhenAsync(DroppingTheEraser)
                .Then(ErasersLeftShouldBe_, 1)
                .And(Message_ShouldBeSent, Game18NConstString.NoOptionsOnItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherEffectDoesNotOpenTheShellPicker()
        {
            await new Spec("An item that does not identify shells leaves the client as it was")
                .Given(AMagicEraser)
                .WhenAsync(UsingThePearl)
                .Then(NoShellPickerShouldOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DroppingAShellOverOptionsWarnsTheyWillBeReplaced()
        {
            await new Spec("Dropping a shell on a weapon that has options warns that they will be removed")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentHasTwoOptions)
                .WhenAsync(DroppingTheShellWithMode_, (short)0)
                .Then(TheQuestion_ShouldBeAsked, Game18NConstString.ExistingOptionsWillBeRemoved)
                .And(TheEquipmentShouldHave_Options, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASuccessfulReplacementSwapsTheOptions()
        {
            await new Spec("Over existing options a successful half-chance replaces them with the shell's")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentHasTwoOptions)
                .And(EveryRollIs_, 0.4d)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(TheEquipmentShouldHave_Options, 1)
                .And(TheShellShouldBeGone)
                .And(Message_ShouldBeSent, Game18NConstString.OptionChanged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartnersWeaponTakesNoShell()
        {
            await new Spec("A shell cannot go on a partner's weapon, whatever its level")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentIsAPartners)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(Message_ShouldBeSent, Game18NConstString.CantShellPartnerItems)
                .And(TheEquipmentShouldHave_Options, 0)
                .And(TheShellShouldStillBeInTheBag)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EquipmentBoundToAnotherPlayerIsRefused()
        {
            await new Spec("A shell cannot go on equipment bound to someone else")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentIsBoundToCharacter_, 999L)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(Message_ShouldBeSent, Game18NConstString.ItemBoundToAnotherPlayer)
                .And(TheEquipmentShouldHave_Options, 0)
                .And(TheShellShouldStillBeInTheBag)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EquipmentBoundToItsOwnerAcceptsTheShell()
        {
            await new Spec("Equipment already bound to the character takes the shell")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentIsBoundToItsOwner)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(TheEquipmentShouldHave_Options, 1)
                .And(Message_ShouldBeSent, Game18NConstString.OptionHasBeenAdded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShellDroppedOnItselfIsIgnored()
        {
            await new Spec("A shell dropped on its own slot does nothing")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .WhenAsync(DroppingTheShellOnItself)
                .Then(TheShellShouldHave_Options, 1)
                .And(TheShellShouldStillBeInTheBag)
                .And(NoMessageShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShellOnTheWornWeaponRefreshesTheStats()
        {
            await new Spec("Changing the worn weapon's options sends the character's stats again")
                .Given(AWeaponShellOfRarity_, (short)5)
                .And(TheShellIsIdentified)
                .And(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentIsWorn)
                .WhenAsync(DroppingTheShellWithMode_, (short)1)
                .Then(TheStatsShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMagicEraserOnlyWorksOnWeaponsAndArmour()
        {
            await new Spec("The Magic Eraser is refused by jewellery and kept")
                .Given(A_OfRarity_AndLevel_, ItemType.Jewelery, (short)5, (byte)70)
                .And(TheEquipmentHasTwoOptions)
                .And(AMagicEraser)
                .WhenAsync(DroppingTheEraser)
                .Then(TheEquipmentShouldHave_Options, 2)
                .And(ErasersLeftShouldBe_, 1)
                .And(Message_ShouldBeSent, Game18NConstString.YouCanOnlyRemoveArmorAndWeaponOption)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMagicEraserWorksOnArmour()
        {
            await new Spec("The Magic Eraser clears an armour's options and resets its shell rarity")
                .Given(A_OfRarity_AndLevel_, ItemType.Armor, (short)5, (byte)70)
                .And(TheEquipmentHasTwoOptions)
                .And(TheEquipmentHasShellRarity_, (byte)5)
                .And(AMagicEraser)
                .WhenAsync(DroppingTheEraser)
                .Then(TheEquipmentShouldHave_Options, 0)
                .And(TheEquipmentShouldHaveNoShellRarity)
                .And(ErasersLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMagicEraserOnTheWornWeaponRefreshesTheStats()
        {
            await new Spec("Erasing the worn weapon's options sends the character's stats again")
                .Given(A_OfRarity_AndLevel_, ItemType.Weapon, (short)5, (byte)70)
                .And(TheEquipmentHasTwoOptions)
                .And(TheEquipmentIsWorn)
                .And(AMagicEraser)
                .WhenAsync(DroppingTheEraser)
                .Then(TheEquipmentShouldHave_Options, 0)
                .And(TheStatsShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMagicEraserNeedsATarget()
        {
            await new Spec("The Magic Eraser used without a target does nothing")
                .Given(AMagicEraser)
                .WhenAsync(UsingTheEraserWithoutATarget)
                .Then(ErasersLeftShouldBe_, 1)
                .And(NoMessageShouldBeSent)
                .ExecuteAsync();
        }

        private void TheEquipmentIsBoundToCharacter_(long characterId) =>
            ((WearableInstance)_equipment.ItemInstance).BoundCharacterId = characterId;

        private void TheEquipmentIsBoundToItsOwner() => TheEquipmentIsBoundToCharacter_(_session.Character.CharacterId);

        private void TheEquipmentHasShellRarity_(byte rarity) => ((WearableInstance)_equipment.ItemInstance).ShellRarity = rarity;

        private void TheEquipmentShouldHaveNoShellRarity() =>
            Assert.IsNull(((WearableInstance)_equipment.ItemInstance).ShellRarity);

        private Task DroppingTheShellOnItself() =>
            World.Create<ShellHandler>()
                .HandleRoutedAsync(new ItemUsedEvent(_session, _shell, Use(PocketType.Equipment, _shell.Slot, 1, _shell)));

        private Task UsingTheEraserWithoutATarget() =>
            World.Create<MagicEraserHandler>()
                .HandleRoutedAsync(new ItemUsedEvent(_session, _consumable, Use(PocketType.Main, _consumable.Slot, 0)));

        private void NoShellPickerShouldOpen() =>
            Assert.IsFalse(_session.LastPackets.OfType<ServerGuriPacket>().Any());

        private void NoMessageShouldBeSent() => Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());

        private void TheStatsShouldBeSent() => Assert.IsTrue(_session.LastPackets.OfType<ScPacket>().Any());

        private void AWeaponShellOfRarity_(short rare) =>
            _shell = ShellTestBench.Shell(_session, 2, 0, ShellType.Full, rare, 60);

        private void TheShellIsIdentified() => ShellTestBench.GiveOptions(_shell, (1, 1, 50));

        private void A_OfRarity_AndLevel_(ItemType type, short rare, byte level) =>
            _equipment = ShellTestBench.Equipment(_session, 0, type, rare, level);

        private void TheEquipmentIsAPartners()
        {
            _equipment.ItemInstance.Item.EquipmentSlot = EquipmentType.MainWeapon;
            _equipment.ItemInstance.Item.ItemSubType = 12;
        }

        private void TheEquipmentIsWorn() => _equipment.Type = NoscorePocketType.Wear;

        private void TheEquipmentHasTwoOptions() => ShellTestBench.GiveOptions(_equipment, (1, 3, 2), (2, 9, 5));

        private void _PearlsInTheInventory(short amount) =>
            _consumable = ShellTestBench.Consumable(_session, 0, ShellTestBench.PearlVNum, ItemEffectType.ShellIdentification, amount);

        private void AMagicEraser() =>
            _consumable = ShellTestBench.Consumable(_session, 1, ShellTestBench.EraserVNum, ItemEffectType.ShellOptionRemoval, 1);

        private void EveryRollIs_(double roll) => _bench.Random.Setup(r => r.NextDouble()).Returns(roll);

        private Task UsingThePearl() =>
            World.Create<RainbowPearlHandler>().HandleRoutedAsync(new ItemUsedEvent(_session, _consumable, Use(PocketType.Main, _consumable.Slot, 0)));

        private Task PickingTheShellToIdentify() =>
            World.Create<ShellIdentificationHandler>()
                .HandleRoutedAsync(new GuriPacketReceivedEvent(_session, new NosCore.Packets.ClientPackets.UI.GuriPacket
                {
                    Type = GuriPacketType.ShellIdentification,
                    Argument = 0,
                    VisualId = _shell.Slot
                }));

        private Task DroppingTheShellWithMode_(short mode) =>
            World.Create<ShellHandler>()
                .HandleRoutedAsync(new ItemUsedEvent(_session, _shell, Use(PocketType.Equipment, _shell.Slot, mode, _equipment)));

        private Task DroppingTheEraser() =>
            World.Create<MagicEraserHandler>()
                .HandleRoutedAsync(new ItemUsedEvent(_session, _consumable, Use(PocketType.Main, _consumable.Slot, 0, _equipment)));

        private UseItemPacket Use(PocketType type, short slot, short mode, InventoryItemInstance? target = null) => new()
        {
            VisualType = VisualType.Player,
            VisualId = _session.Character.CharacterId,
            Type = type,
            Slot = slot,
            Mode = mode,
            Parameter = 0,
            TargetType = target == null ? null : target.Type.ToPocketType(),
            TargetSlot = target?.Slot,
        };

        private void TheShellPickerShouldOpen() =>
            Assert.IsTrue(_session.LastPackets.OfType<ServerGuriPacket>()
                .Any(g => g.Type == GuriPacketType.PerfumAndIdentification && g.Argument == 0));

        private void TheShellShouldHave_Options(int count) => Assert.AreEqual(count, ShellTestBench.OptionsOf(_shell).Count);

        private void TheEquipmentShouldHave_Options(int count) => Assert.AreEqual(count, ShellTestBench.OptionsOf(_equipment).Count);

        private void TheNewOptionsAreItsOwnAndWaitForTheNextSave()
        {
            Assert.IsTrue(((WearableInstance)_equipment.ItemInstance).HasChangedOptions);
            Assert.IsTrue(ShellTestBench.OptionsOf(_equipment).All(o => o.WearableInstanceId == _equipment.ItemInstanceId));
        }

        private void PearlsLeftShouldBe_(int count) =>
            Assert.AreEqual(count, _session.Character.Inventory.CountItem(ShellTestBench.PearlVNum));

        private void ErasersLeftShouldBe_(int count) =>
            Assert.AreEqual(count, _session.Character.Inventory.CountItem(ShellTestBench.EraserVNum));

        private void TheEquipmentShouldBeBoundWithShellRarity_(byte rarity)
        {
            var equipment = (WearableInstance)_equipment.ItemInstance;
            Assert.AreEqual(_session.Character.CharacterId, equipment.BoundCharacterId);
            Assert.AreEqual(rarity, equipment.ShellRarity);
            Assert.AreEqual((byte)60, equipment.AppliedShellLevel);
        }

        private void TheShellShouldStillBeInTheBag() =>
            Assert.IsTrue(_session.Character.Inventory.ContainsKey(_shell.ItemInstanceId));

        private void TheShellShouldBeGone() =>
            Assert.IsFalse(_session.Character.Inventory.ContainsKey(_shell.ItemInstanceId));

        private void TheQuestion_ShouldBeAsked(Game18NConstString question) =>
            Assert.IsTrue(_session.LastPackets.OfType<QnaiPacket>().Any(q => q.Question == question));

        private void Message_ShouldBeSent(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == message));
    }
}
