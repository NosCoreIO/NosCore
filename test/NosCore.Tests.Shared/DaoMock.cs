//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Tests.Shared.AutoFixture;

namespace NosCore.Tests.Shared
{
    public static class DaoMock
    {
        // Moq's own default for a Task<List<T>> query is a null list, which no real DAO returns.
        public static Mock<IDao<TDto, TPk>> Create<TDto, TPk>() => new()
        {
            DefaultValueProvider = EmptyMockDefaultsBehavior.ServiceMockDefaultValueProvider.Instance
        };
    }
}
