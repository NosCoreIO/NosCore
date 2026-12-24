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
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapItemGenerationService;
using System;
using System.Linq;

namespace NosCore.GameObject.Services.InventoryService
{
    public class ItemDropService(IOptions<WorldConfiguration> worldConfiguration,
            IGameLanguageLocalizer gameLanguageLocalizer, IMinilandService minilandService,
            IPlayerActionLogService playerActionLog, IMapItemGenerationService mapItemGeneration, IRandomProvider random,
            IBagTransferService bag)
        : IItemDropService
    {
        public async Task PutAsync(ClientSession clientSession, PocketType pocketType, byte slot, short amount)
        {
            var invitem =
                clientSession.Character.Inventory.LoadBySlotAndType(slot,
                    (NoscorePocketType)pocketType);
            if ((invitem?.ItemInstance?.Item?.IsDroppable ?? false)
                && !minilandService.IsInstalled(clientSession.Character.CharacterId, invitem))
            {
                if ((amount > 0) && (amount <= worldConfiguration.Value.MaxItemAmount))
                {
                    if (clientSession.Character.MapInstance.MapItemCount < 200)
                    {
                        var droppedItem =
                            await PutItemAsync(clientSession, invitem, amount);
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

        // The bag is stored without the item before anyone can pick it up, so a crash cannot leave it in two bags.
        public async Task<MapItemComponentBundle?> PutItemAsync(ClientSession session, InventoryItemInstance source, short amount)
        {
            var map = session.Character.MapInstance;
            if (FindSpot(session.Character) is not var (mapX, mapY))
            {
                return null;
            }

            var dropped = (IItemInstance)source.ItemInstance.Clone();
            dropped.Id = Guid.NewGuid();
            dropped.Amount = amount;
            return await bag.TakeOutAsync(session, source, amount, () => Task.FromResult(true))
                ? mapItemGeneration.Create(map, dropped, mapX, mapY)
                : null;
        }

        // Somewhere free next to the character, or nowhere when every cell around is blocked.
        private (short X, short Y)? FindSpot(PlayerComponentBundle character)
        {
            var around = Enumerable.Range(-1, 3)
                .SelectMany(x => Enumerable.Range(-1, 3).Select(y => (X: (short)(character.PositionX + x), Y: (short)(character.PositionY + y))))
                .OrderBy(_ => random.Next(0, 100));
            foreach (var spot in around)
            {
                if (!character.MapInstance.Map.IsBlockedZone(character.PositionX, character.PositionY, spot.X, spot.Y))
                {
                    return spot;
                }
            }

            return null;
        }
    }
}
