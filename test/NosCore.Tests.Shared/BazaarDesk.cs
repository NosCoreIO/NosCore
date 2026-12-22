//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.BazaarFeeService;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.BazaarHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Interfaces;
using NosCore.Shared.I18N;
using System;
using System.Threading.Tasks;

namespace NosCore.Tests.Shared
{
    // The four bazaar trades a player makes from one place, so a test can list, buy, claim and reprice.
    public sealed class BazaarDesk(IBazaarRegisterService register, IBazaarPurchaseService purchase, IBazaarClaimService claim)
    {
        public Task ListAsync(ClientSession session, CRegPacket listing) => register.ListAsync(session, listing);

        public Task ChangePriceAsync(ClientSession session, CModPacket change) => register.ChangePriceAsync(session, change);

        public Task BuyAsync(ClientSession session, CBuyPacket purchasePacket) => purchase.BuyAsync(session, purchasePacket);

        public Task ClaimAsync(ClientSession session, CScalcPacket claimPacket) => claim.ClaimAsync(session, claimPacket);

        public static BazaarDesk Of(IInventoryService inventoryService, IOptions<WorldConfiguration> configuration, IBazaarHub bazaarHub,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, ISaveService saveService, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IShellOptionService shellOptionService, IBazaarFeeService bazaarFeeService, IItemGenerationService itemProvider,
            IPubSubHub pubSubHub, ISerializer packetSerializer, IBazaarListService bazaarList, IMinilandService minilandService,
            IPlayerActionLogService playerActionLog, IItemDeliveryService itemDelivery)
        {
            var trade = new BazaarTradeService(bazaarHub, itemInstanceDao, saveService, NullLogger<BazaarTradeService>.Instance, logLanguage);
            return new BazaarDesk(
                new BazaarRegisterService(trade, bazaarHub, configuration, itemInstanceDao, NullLogger<BazaarRegisterService>.Instance,
                    logLanguage, shellOptionService, bazaarFeeService, bazaarList, minilandService, playerActionLog, itemDelivery),
                new BazaarPurchaseService(trade, inventoryService, bazaarHub, itemInstanceDao, NullLogger<BazaarPurchaseService>.Instance,
                    logLanguage, shellOptionService, itemProvider, pubSubHub, packetSerializer, bazaarList, playerActionLog),
                new BazaarClaimService(trade, inventoryService, configuration, bazaarHub, itemInstanceDao, shellOptionService,
                    bazaarFeeService, itemProvider, bazaarList, playerActionLog));
        }
    }
}
