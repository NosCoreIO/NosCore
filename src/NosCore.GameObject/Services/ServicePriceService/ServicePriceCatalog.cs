//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.ServicePriceService
{
    public interface IServicePriceCatalog
    {
        ServicePriceDto? Find(ServicePriceType type);
    }

    public class ServicePriceCatalog(List<ServicePriceDto> servicePrices) : IServicePriceCatalog, ISingletonService
    {
        private readonly Dictionary<ServicePriceType, ServicePriceDto> _prices = servicePrices.ToDictionary(s => s.ServicePriceType);

        public ServicePriceDto? Find(ServicePriceType type) => _prices.GetValueOrDefault(type);
    }
}
