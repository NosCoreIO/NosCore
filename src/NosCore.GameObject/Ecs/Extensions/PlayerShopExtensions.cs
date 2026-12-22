//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using System.Threading.Tasks;
using NosCore.GameObject.Services.ShopService;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerShopExtensions
{
    public static async Task CloseShopAsync(this PlayerComponentBundle characterEntity)
    {
        if (characterEntity.Shop is { } shop)
        {
            using (await shop.Lock.AcquireAsync())
            {
                CloseShop(characterEntity, shop);
            }
        }

        await SendShopClosedAsync(characterEntity);
    }

    public static Task AnswerRequestAsync(this PlayerComponentBundle owner, ClientSession requester) =>
        owner.Shop is { IsClosed: false } shop
            ? requester.SendPacketAsync(owner.GenerateNInv(shop, 0, 0))
            : Task.CompletedTask;

    internal static void CloseShop(this PlayerComponentBundle characterEntity, Shop shop)
    {
        shop.IsClosed = true;
        if (ReferenceEquals(characterEntity.Shop, shop))
        {
            characterEntity.Shop = null;
            characterEntity.InShop = false;
        }
    }

    internal static async Task SendShopClosedAsync(this PlayerComponentBundle characterEntity)
    {
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GenerateShop(characterEntity.AccountLanguage));
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GeneratePFlag());

        characterEntity.IsSitting = false;
        await characterEntity.SendPacketAsync(characterEntity.GenerateCond());
        await characterEntity.MapInstance.SendPacketAsync(characterEntity.GenerateRest());
    }
}
