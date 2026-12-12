//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using AutoFixture.Kernel;
using NosCore.Dao.Interfaces;
using NosCore.Database.Mapping;

namespace NosCore.Tests.Shared.AutoFixture
{
    // A DAO the fixture builds maps with the real entity mapper, not a mock.
    public class DaoMapperRelay : ISpecimenBuilder
    {
        public object Create(object request, ISpecimenContext context) =>
            request is Type { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(IDaoMapper<,>)
                && type.IsInstanceOfType(EntityMapper.Instance)
                ? EntityMapper.Instance
                : new NoSpecimen();
    }
}
