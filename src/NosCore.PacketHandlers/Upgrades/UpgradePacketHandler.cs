//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;

namespace NosCore.PacketHandlers.Upgrades
{
    // Dispatches up_gr to whichever IUpgradeOperation declares a matching Kind. Unhandled
    // upgrade types log a warning and no-op — adding a new variant is just registering
    // another IUpgradeOperation with DI.
    public sealed class UpgradePacketHandler(
        IEnumerable<IUpgradeOperation> operations,
        ILogger<UpgradePacketHandler> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        INpcDialogService npcDialogService,
        INpcServiceCatalog npcServices)
        : PacketHandler<UpgradePacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(UpgradePacket packet, ClientSession session)
        {
            var operation = operations.Where(o => o.Kind == packet.UpgradeType
                    && (o is not IItemOpenedUpgradeOperation scroll || npcDialogService.IsOpenedBy(session.Character, scroll)))
                .OrderByDescending(o => npcDialogService.IsOpen(session.Character, o.Window))
                .FirstOrDefault();
            if (operation == null)
            {
                if (npcDialogService.IsOpen(session.Character, NpcDialogWindow.Upgrade))
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.UNHANDLED_UPGRADE_TYPE], packet.UpgradeType);
                }

                return;
            }

            if (!npcDialogService.IsOpen(session.Character, operation.Window))
            {
                return;
            }

            if (operation.Service is { } service && !IsOfferedByOpenWindow(session, operation.Window, service))
            {
                return;
            }

            var packets = await operation.ExecuteAsync(session, packet);
            if (packets.Count > 0)
            {
                await session.SendPacketsAsync(packets);
            }
        }

        private bool IsOfferedByOpenWindow(ClientSession session, NpcDialogWindow window, NpcService service) =>
            npcDialogService.FindOpenShopType(session.Character, window) is { } shopType && npcServices.Offers(shopType, service);
    }
}
