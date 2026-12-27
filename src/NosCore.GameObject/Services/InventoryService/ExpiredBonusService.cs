//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Mates;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ExpiredBonusService(IClock clock, IInventoryService inventoryService) : IExpiredBonusService
    {
        public async Task RemoveExpiredAsync(PlayerComponentBundle player)
        {
            var now = clock.GetCurrentInstant();
            var expired = player.StaticBonusList.Where(s => s.DateEnd != null && s.DateEnd < now).ToList();
            if (expired.Count == 0)
            {
                return;
            }

            player.StaticBonusList.RemoveAll(expired.Contains);
            foreach (var bonus in expired)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, bonus.StaticBonusType switch
                {
                    StaticBonusType.MedalOfErenia => Game18NConstString.MedalEreniaExpired,
                    StaticBonusType.AdventurersMedal => Game18NConstString.AdventurerMedalExpired,
                    _ => Game18NConstString.MagicItemExpired,
                }));

                if (bonus.StaticBonusType == StaticBonusType.PetBasket)
                {
                    await player.SendPacketAsync(new IbPacket { Storage = CarriedStorageType.PetBasket, IsAvailable = false });
                }
            }

            await player.SendPacketAsync(player.GenerateExts(inventoryService));
        }
    }
}
