//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class ServicePriceParserTests
    {
        [TestMethod]
        public async Task EveryServiceIsGivenItsPrice()
        {
            List<ServicePriceDto> saved = [];
            var rows = DaoMock.Create<ServicePriceDto, ServicePriceType>();
            rows.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ServicePriceDto>>()))
                .Callback<IEnumerable<ServicePriceDto>>(r => saved.AddRange(r))
                .ReturnsAsync(true);

            await new ServicePriceParser(rows.Object, NullLogger<ServicePriceParser>.Instance, TestLocalizers.Log)
                .InsertServicePricesAsync();

            CollectionAssert.AreEquivalent(Enum.GetValues<ServicePriceType>(), saved.Select(s => s.ServicePriceType).ToArray());
            Assert.AreEqual(200000, saved.Single(s => s.ServicePriceType == ServicePriceType.FamilyCreation).Gold);
            Assert.AreEqual(1000, saved.Single(s => s.ServicePriceType == ServicePriceType.FamilyArenaEntry).Gold);
            Assert.AreEqual((short)10, saved.Single(s => s.ServicePriceType == ServicePriceType.Revival).SeedsOfPower);
        }
    }
}
