//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.CellonService;
using NosCore.Packets.Enumerations;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class CellonOptionNumbersTests
    {
        private const short Ring = 254;
        private const short Fairy = 274;
        private const byte StoredHpRecovery = (byte)CellonType.Mp;
        private const byte StoredMaximumMp = (byte)CellonType.HpRecovery;

        private PostgresDatabase _database;
        private NosCoreContext _context;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateEmptyAsync();
            _context = _database.CreateContext();
            await _context.MigrateToBeforeAsync(CellonOptionNumbers.RenumberingMigration);
            await _context.InsertExistingColumnsAsync(new Item { VNum = Ring, Name = "ring", EquipmentSlot = EquipmentType.Ring });
            await _context.InsertExistingColumnsAsync(new Item { VNum = Fairy, Name = "fairy", EquipmentSlot = EquipmentType.Fairy });
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await _context.DisposeAsync();
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task AJewelKeepsTheBonusesItWasGiven()
        {
            await new Spec("Maximum MP and HP recovery stored under each other's number are each put under their own")
                .GivenAsync(The_HasAnOption_OfLevel_Worth_, Ring, StoredMaximumMp, (byte)10, 1200)
                .AndAsync(The_HasAnOption_OfLevel_Worth_, Ring, StoredHpRecovery, (byte)10, 150)
                .AndAsync(The_HasAnOption_OfLevel_Worth_, Ring, (byte)CellonType.Hp, (byte)10, 1300)
                .WhenAsync(Migrating)
                .ThenAsync(TheOptionWorth_Is_, 1200, (byte)CellonType.Mp)
                .AndAsync(TheOptionWorth_Is_, 150, (byte)CellonType.HpRecovery)
                .AndAsync(TheOptionWorth_Is_, 1300, (byte)CellonType.Hp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOptionUnderItsOwnNumberIsNotRenumberedAgain()
        {
            await new Spec("Renumbering twice, or renumbering a jewel made with the right numbers, changes nothing more")
                .GivenAsync(The_HasAnOption_OfLevel_Worth_, Ring, StoredMaximumMp, (byte)10, 1200)
                .AndAsync(The_HasAnOption_OfLevel_Worth_, Ring, (byte)CellonType.Mp, (byte)1, 60)
                .AndAsync(The_HasAnOption_OfLevel_Worth_, Ring, (byte)CellonType.HpRecovery, (byte)1, 7)
                .WhenAsync(RenumberingTwice)
                .ThenAsync(TheOptionWorth_Is_, 1200, (byte)CellonType.Mp)
                .AndAsync(TheOptionWorth_Is_, 60, (byte)CellonType.Mp)
                .AndAsync(TheOptionWorth_Is_, 7, (byte)CellonType.HpRecovery)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFairyIsLeftAlone()
        {
            await new Spec("The effects of a fairy share the table and keep their numbers")
                .GivenAsync(The_HasAnOption_OfLevel_Worth_, Fairy, (byte)1, (byte)1, 5)
                .WhenAsync(Migrating)
                .ThenAsync(TheOptionWorth_Is_, 5, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryValueACellonCanGiveIsToldApart()
        {
            var service = new CellonService();
            var rolls = Enumerable.Range(1, 10).SelectMany(level => service.GetOptions((byte)level)
                .Where(o => o.Type is CellonType.Mp or CellonType.HpRecovery)
                .SelectMany(o => new[] { (level, o.Type, o.Minimum), (level, o.Type, o.Maximum) })).ToList();
            foreach (var (level, type, value) in rolls)
            {
                await The_HasAnOption_OfLevel_Worth_(Ring, type == CellonType.Mp ? StoredMaximumMp : StoredHpRecovery, (byte)level, value);
            }

            await Migrating();

            var stored = await _context.Set<EquipmentOption>().Select(o => new { o.Level, o.Type, o.Value }).ToListAsync();
            CollectionAssert.AreEquivalent(rolls, stored.Select(o => ((int)o.Level, (CellonType)o.Type, o.Value)).ToList());
        }

        private async Task The_HasAnOption_OfLevel_Worth_(short vnum, byte type, byte level, int value)
        {
            var piece = new WearableInstance { Id = Guid.NewGuid(), ItemVNum = vnum, Amount = 1 };
            await _context.InsertExistingColumnsAsync(piece);
            await _context.InsertExistingColumnsAsync(new EquipmentOption
            {
                Id = Guid.NewGuid(), WearableInstanceId = piece.Id, Type = type, Level = level, Value = value
            });
        }

        private async Task RenumberingTwice()
        {
            await _context.RenumberCellonOptionsAsync();
            await _context.RenumberCellonOptionsAsync();
        }

        private async Task Migrating()
        {
            await _context.RenumberCellonOptionsAsync();
            await _context.Database.MigrateAsync();
        }

        private async Task TheOptionWorth_Is_(int value, byte type) =>
            Assert.AreEqual(type, (await _context.Set<EquipmentOption>().SingleAsync(o => o.Value == value)).Type);
    }
}
