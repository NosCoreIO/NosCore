//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MallService
{
    public class MallDeliveryService(IDao<MallDeliveryDto, Guid> mallDeliveryDao, IParcelPostService parcelPost,
        IItemCatalog itemCatalog, IItemGenerationService itemGenerationService, IClock clock)
        : IMallDeliveryService
    {
        public async Task DeliverPendingAsync(PlayerComponentBundle player)
        {
            var characterId = player.CharacterId;
            var pending = (await MapExecutor.StepAwayAsync(() =>
                    mallDeliveryDao.Where(d => d.CharacterId == characterId && d.DeliveredAt == null).ToListAsync()))
                .OrderBy(d => d.CreatedAt).ToList();
            foreach (var delivery in pending)
            {
                if (itemCatalog.GetItem(delivery.VNum) is not { } bought)
                {
                    continue;
                }

                var stacks = bought.Type is NoscorePocketType.Etc or NoscorePocketType.Main;
                var item = itemGenerationService.Create(delivery.VNum, stacks ? Math.Max(delivery.Amount, (short)1) : (short)1);
                delivery.DeliveredAt = clock.GetCurrentInstant();
                if (!await parcelPost.TrySendAsync(player, item, MailSenders.NosMall,
                        async () => await mallDeliveryDao.TryInsertOrUpdateAsync(delivery) != null))
                {
                    continue;
                }

                await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.ThanksPurchaseInNosmall, 1, delivery.VNum));
            }
        }
    }
}
