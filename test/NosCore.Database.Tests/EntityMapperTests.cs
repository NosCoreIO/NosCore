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
using NosCore.Database.Hosting;
using NosCore.Database.Mapping;

namespace NosCore.Database.Tests
{
    [TestClass]
    public class EntityMapperTests
    {
        [TestMethod]
        public void EveryDaoHasAMapper()
        {
            var missing = PersistenceModule.DiscoverDaoMappings()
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
