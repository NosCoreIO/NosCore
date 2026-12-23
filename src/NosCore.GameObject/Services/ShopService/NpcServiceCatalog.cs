//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.ShopService
{
    public interface INpcServiceCatalog
    {
        bool Offers(IAliveEntity entity, NpcService service);

        bool Offers(byte shopType, NpcService service);

        bool OffersAny(byte shopType);
    }

    public class NpcServiceCatalog(List<ShopTypeServiceDto> shopTypeServices) : INpcServiceCatalog, ISingletonService
    {
        public bool Offers(IAliveEntity entity, NpcService service) =>
            entity.Shop is { } shop && Offers(shop.ShopType, service);

        public bool Offers(byte shopType, NpcService service) =>
            shopTypeServices.Exists(s => s.ShopType == shopType && s.Service == service);

        public bool OffersAny(byte shopType) => shopTypeServices.Exists(s => s.ShopType == shopType);
    }
}
