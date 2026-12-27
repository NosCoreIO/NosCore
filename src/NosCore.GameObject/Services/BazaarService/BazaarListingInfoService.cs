//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.BazaarService;

public interface IBazaarListingInfoService
{
    Task<IReadOnlyDictionary<Guid, IPacket?>> GenerateInfosAsync(IReadOnlyCollection<BazaarLink> listings);
}

// The bazaar rows carry each item's e_info. The listings cross the bus as the base item type, so the items are read
// back from the database to keep what a bead holds.
public sealed class BazaarListingInfoService(IDao<IItemInstanceDto?, Guid> itemInstanceDao, IItemGenerationService itemProvider,
    IItemInfoService itemInfoService, IShellOptionService shellOptionService) : IBazaarListingInfoService
{
    public async Task<IReadOnlyDictionary<Guid, IPacket?>> GenerateInfosAsync(IReadOnlyCollection<BazaarLink> listings)
    {
        if (listings.Count == 0)
        {
            return new Dictionary<Guid, IPacket?>();
        }

        var ids = listings.Select(s => s.ItemInstance.Id).ToHashSet();
        var items = (await MapExecutor.StepAwayAsync(() => itemInstanceDao.Where(s => ids.Contains(s.Id)).ToListAsync())).OfType<IItemInstanceDto>()
            .Select(itemProvider.Convert).ToList();
        await shellOptionService.AttachAsync(items);
        return items.ToDictionary(s => s.Id, s => itemInfoService.GenerateInfo(s));
    }
}
