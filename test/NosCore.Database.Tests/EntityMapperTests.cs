//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using Microsoft.EntityFrameworkCore;
using NosCore.Database.Mapping;

namespace NosCore.Database.Tests
{
    [TestClass]
    public class EntityMapperTests
    {
        [TestMethod]
        public void EveryTableWithADtoIsADaoPair()
        {
            var options = new DbContextOptionsBuilder<NosCoreContext>().UseNosCoreDatabase("Host=design-time-only").Options;
            using var context = new NosCoreContext(options);
            var dtos = typeof(IDto).Assembly.GetTypes()
                .Where(t => t.IsClass && typeof(IDto).IsAssignableFrom(t) && !typeof(IItemInstanceDto).IsAssignableFrom(t))
                .ToDictionary(t => t.Name.ToLowerInvariant());
            var expected = context.Model.GetEntityTypes()
                .Where(e => e.FindPrimaryKey() != null && dtos.ContainsKey($"{e.ClrType.Name}dto".ToLowerInvariant()))
                .Select(e => $"{e.ClrType.Name}:{e.FindPrimaryKey()?.Properties.Single().ClrType.Name}")
                .Order()
                .ToList();
            var generated = DaoPairs.All.Select(p => $"{p.DbType.Name}:{p.PkType.Name}").Order().ToList();

            CollectionAssert.AreEqual(expected, generated);
        }

        [TestMethod]
        public void EveryDaoPairHasAMapper()
        {
            var missing = DaoPairs.All
                .Where(m => !typeof(IDaoMapper<,>).MakeGenericType(m.DbType, m.DtoType).IsInstanceOfType(EntityMapper.Instance))
                .Select(m => $"{m.DbType.Name} -> {m.DtoType.Name}")
                .ToList();

            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [TestMethod]
        public void ATranslatedColumnKeepsItsKey()
        {
            var dto = EntityMapper.Instance.ToDto(new Item { VNum = 1, Name = "zts1e" });

            Assert.AreEqual("zts1e", dto.NameI18NKey);
            Assert.AreEqual("zts1e", EntityMapper.Instance.ToEntity(dto).Name);
        }

        [TestMethod]
        public void AnItemRowKeepsItsKind()
        {
            var entity = EntityMapper.Instance.ToEntity(new SpecialistInstanceDto { SpLevel = 12, Upgrade = 3 });

            Assert.IsInstanceOfType<SpecialistInstance>(entity);
            var dto = EntityMapper.Instance.ToDto(entity);
            Assert.IsInstanceOfType<SpecialistInstanceDto>(dto);
            Assert.AreEqual((byte)12, (dto as SpecialistInstanceDto)?.SpLevel);
        }
    }
}
