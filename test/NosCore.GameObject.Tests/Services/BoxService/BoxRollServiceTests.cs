//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BoxService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BoxService
{
    [TestClass]
    public class BoxRollServiceTests
    {
        private const short BoxVNum = 1013;
        private const short ClassBoxVNum = 1014;
        private const short PlainReward = 1012;
        private const short OtherReward = 1015;
        private const short MaleReward = 1016;
        private const short FemaleReward = 1017;

        private readonly List<RollGeneratedItemDto> _rows = new();
        private TestWorld World;
        private ClientSession Session;
        private IItemInstance _box;
        private BoxRoll? _result;
        private int _rolledMaximum;

        private readonly List<ItemDto> _items = new()
        {
            new Item { Type = NoscorePocketType.Main, VNum = BoxVNum, Effect = ItemEffectType.BoxEffect },
            new Item { Type = NoscorePocketType.Main, VNum = ClassBoxVNum, Effect = ItemEffectType.ClassBox },
            new Item { Type = NoscorePocketType.Main, VNum = PlainReward },
            new Item { Type = NoscorePocketType.Main, VNum = OtherReward },
            new Item { Type = NoscorePocketType.Equipment, VNum = MaleReward, Sex = 1 << (byte)GenderType.Male },
            new Item { Type = NoscorePocketType.Equipment, VNum = FemaleReward, Sex = 1 << (byte)GenderType.Female },
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject<IItemCatalog>(new ItemCatalog(_items));
            World.Freeze<Mock<IDao<RollGeneratedItemDto, short>>>()
                .Setup(d => d.Where(It.IsAny<Expression<Func<RollGeneratedItemDto, bool>>>()))
                .Returns((Expression<Func<RollGeneratedItemDto, bool>> predicate) => (_rows.Where(predicate.Compile()).ToList()).AsAsyncQueryable());
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>()))
                .Returns((int min, int max) =>
                {
                    _rolledMaximum = max;
                    return min;
                });
        }

        [TestMethod]
        public async Task ABoxWithNoRowsRollsNothing()
        {
            await new Spec("A box the roll table does not list rolls nothing")
                .Given(TheBoxIs_, BoxVNum)
                .WhenAsync(RollingTheBoxAsync)
                .Then(NothingIsRolled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RowsOfAnotherRareAreIgnored()
        {
            await new Spec("Only the rows whose rare range holds the box's rare can come out")
                .Given(TheBoxIs_, BoxVNum)
                .And(TheBoxHasRare_, (sbyte)5)
                .And(ARowGiving_ForRares_To_, PlainReward, (byte)0, (byte)3)
                .And(ARowGiving_ForRares_To_, OtherReward, (byte)4, (byte)7)
                .WhenAsync(RollingTheBoxAsync)
                .Then(TheRolledSetIs_, new[] { OtherReward })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RowsOfAnotherDesignAreIgnored()
        {
            await new Spec("A row written for another design of the box never comes out")
                .Given(TheBoxIs_, BoxVNum)
                .And(ARowGiving_ForDesign_, PlainReward, (short)1)
                .WhenAsync(RollingTheBoxAsync)
                .Then(NothingIsRolled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RowsWithoutChanceAreIgnored()
        {
            await new Spec("A row with no chance is left out of the roll")
                .Given(TheBoxIs_, BoxVNum)
                .And(ARowGiving_InGroup_WithChance_, PlainReward, (byte)0, (short)0)
                .And(ARowGiving_InGroup_WithChance_, OtherReward, (byte)1, (short)4)
                .WhenAsync(RollingTheBoxAsync)
                .Then(TheRolledSetIs_, new[] { OtherReward })
                .And(TheRollRanUpTo_, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRollPicksTheSetItLandsIn()
        {
            await new Spec("A roll past the first set's weight lands in the next set")
                .Given(TheBoxIs_, BoxVNum)
                .And(ARowGiving_InGroup_WithChance_, PlainReward, (byte)0, (short)3)
                .And(ARowGiving_InGroup_WithChance_, OtherReward, (byte)1, (short)5)
                .And(TheRollLandsOn_, 3)
                .WhenAsync(RollingTheBoxAsync)
                .Then(TheRolledSetIs_, new[] { OtherReward })
                .And(TheRollRanUpTo_, 8)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASetGivesAllItsLinesOrderedByItem()
        {
            await new Spec("Every line of a set comes out together, ordered by item")
                .Given(TheBoxIs_, BoxVNum)
                .And(ARowGiving_InGroup_WithChance_, OtherReward, (byte)2, (short)1)
                .And(ARowGiving_InGroup_WithChance_, PlainReward, (byte)2, (short)1)
                .WhenAsync(RollingTheBoxAsync)
                .Then(TheRolledSetIs_, new[] { PlainReward, OtherReward })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClassBoxPrefersTheOpenersGender()
        {
            await new Spec("A class box only rolls among the sets fitting the opener's gender")
                .Given(TheBoxIs_, ClassBoxVNum)
                .And(TheOpenerIs_, GenderType.Female)
                .And(ARowGiving_InGroup_WithChance_, MaleReward, (byte)0, (short)1)
                .And(ARowGiving_InGroup_WithChance_, FemaleReward, (byte)1, (short)1)
                .WhenAsync(RollingTheBoxAsync)
                .Then(TheRolledSetIs_, new[] { FemaleReward })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryBoxIgnoresTheOpenersGender()
        {
            await new Spec("A box that is not a class box rolls among every set")
                .Given(TheBoxIs_, BoxVNum)
                .And(TheOpenerIs_, GenderType.Female)
                .And(ARowGiving_InGroup_WithChance_, MaleReward, (byte)0, (short)1)
                .And(ARowGiving_InGroup_WithChance_, FemaleReward, (byte)1, (short)1)
                .WhenAsync(RollingTheBoxAsync)
                .Then(TheRolledSetIs_, new[] { MaleReward })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingIsDrawnWhileOneOfTheSetsDoesNotFit()
        {
            await new Spec("A box whose drawn set would fit is still refused, before drawing, while another of its sets would not")
                .Given(TheBoxIs_, BoxVNum)
                .And(ARowGiving_InGroup_WithChance_, MaleReward, (byte)0, (short)1)
                .And(ARowGiving_InGroup_WithChance_, PlainReward, (byte)1, (short)1)
                .And(TheMainPocketIsFull)
                .WhenAsync(RollingTheBoxAsync)
                .Then(TheBoxIsRefusedForWantOfRoom)
                .And(TheRollRanUpTo_, 0)
                .ExecuteAsync();
        }

        private void TheMainPocketIsFull()
        {
            while (World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(
                World.Create<ItemGenerationService>().Create(OtherReward, 999), Session.Character.CharacterId)) is { Count: > 0 })
            {
            }
        }

        private void TheBoxIsRefusedForWantOfRoom() => Assert.AreEqual(BoxRoll.NoRoom, _result);

        private void TheBoxIs_(short vnum)
        {
            _box = World.Create<ItemGenerationService>().Create(vnum, 1);
        }

        private void TheBoxHasRare_(sbyte rare) => _box.Rare = rare;

        private void TheOpenerIs_(GenderType gender) => Session.Character.Gender = gender;

        private void TheRollLandsOn_(int value) =>
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>()))
                .Returns((int _, int max) =>
                {
                    _rolledMaximum = max;
                    return value;
                });

        private void ARowGiving_ForRares_To_(short vnum, byte minimum, byte maximum) =>
            _rows.Add(Row(vnum, 0, 1, minimum, maximum, 0));

        private void ARowGiving_ForDesign_(short vnum, short design) =>
            _rows.Add(Row(vnum, 0, 1, 0, 0, design));

        private void ARowGiving_InGroup_WithChance_(short vnum, byte group, short probability) =>
            _rows.Add(Row(vnum, group, probability, 0, 0, 0));

        private RollGeneratedItemDto Row(short vnum, byte group, short probability, byte minimumRare, byte maximumRare,
            short design) => new()
        {
            OriginalItemVNum = _box.ItemVNum,
            ItemGeneratedVNum = vnum,
            ItemGeneratedAmount = 1,
            Probability = probability,
            RollGroup = group,
            MinimumOriginalItemRare = minimumRare,
            MaximumOriginalItemRare = maximumRare,
            OriginalItemDesign = design,
        };

        private async Task RollingTheBoxAsync() =>
            _result = await World.Create<BoxRollService>().RollAsync(_box, Session.Character);

        private void NothingIsRolled() => Assert.IsNull(_result);

        private void TheRolledSetIs_(short[] vnums) =>
            CollectionAssert.AreEqual(vnums, _result.NotNull().Rows.Select(r => r.ItemGeneratedVNum).ToArray());

        private void TheRollRanUpTo_(int maximum) => Assert.AreEqual(maximum, _rolledMaximum);
    }
}
