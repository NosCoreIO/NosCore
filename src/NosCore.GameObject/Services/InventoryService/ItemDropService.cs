//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ItemDropService(IOptions<WorldConfiguration> worldConfiguration,
            IGameLanguageLocalizer gameLanguageLocalizer, IMinilandService minilandService,
            IPlayerActionLogService playerActionLog)
        : IItemDropService
    {
        public async Task PutAsync(ClientSession clientSession, PocketType pocketType, byte slot, short amount)
        {
            var invitem =
                clientSession.Character.Inventory.LoadBySlotAndType(slot,
                    (NoscorePocketType)pocketType);
            if ((invitem?.ItemInstance?.Item?.IsDroppable ?? false) && clientSession.Character.Shop == null
                && !clientSession.Character.InExchangeOrShop
                && !minilandService.IsInstalled(clientSession.Character.CharacterId, invitem))
            {
                if ((amount > 0) && (amount <= worldConfiguration.Value.MaxItemAmount))
                {
                    if (clientSession.Character.MapInstance.MapItemCount < 200)
                    {
                        var droppedItem =
                            clientSession.Character.MapInstance.PutItem(amount, invitem.ItemInstance,
                                clientSession);
                        if (droppedItem == null)
                        {
                            await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantDropItem));
                            return;
                        }

                        playerActionLog.Record(clientSession.Character,
                            PlayerAction.OfItem(PlayerActionType.ItemDropped, invitem.ItemInstance, amount));

                        invitem = clientSession.Character.Inventory.LoadBySlotAndType(slot,
                            (NoscorePocketType)pocketType);
                        await clientSession.SendPacketAsync(invitem.GeneratePocketChange(pocketType, slot));
                        // Anyone may take it, but the client is told 0 for a put-down item where a drop anyone may take gets -1.
                        var drop = droppedItem.Value.GenerateDrop();
                        drop.OwnerId = 0;
                        await clientSession.Character.MapInstance.SendPacketAsync(drop);
                    }
                    else
                    {
#pragma warning disable CS0618
                        await clientSession.SendPacketAsync(new MsgPacket
                        {
                            Type = MessageType.Default,
                            Message = gameLanguageLocalizer[LanguageKey.DROP_MAP_FULL, clientSession.Account.Language],
                        });
#pragma warning restore CS0618
                    }
                }
                else
                {
#pragma warning disable CS0618
                    await clientSession.SendPacketAsync(new MsgPacket
                    {
                        Type = MessageType.Default,
                        Message = gameLanguageLocalizer[LanguageKey.BAD_DROP_AMOUNT, clientSession.Account.Language],
                    });
#pragma warning restore CS0618
                }
            }
            else
            {
                await clientSession.SendPacketAsync(clientSession.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantDropItem));
            }
        }
    }
}
