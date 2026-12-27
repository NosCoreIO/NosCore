//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NosCore.Data.Enumerations.Items;
using NosCore.Core.Configuration;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.Networking;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Messaging.Handlers.MapItem
{
    [UsedImplicitly]
    public sealed class GoldDropHandler(IOptions<WorldConfiguration> worldConfiguration, IItemCatalog itemCatalog,
        ILootBonusService lootBonus, IPlayerActionLogService playerActionLog)
    {
        [UsedImplicitly]
        public async Task Handle(MapItemPickedUpEvent evt)
        {
            if (evt.ItemInstance?.Item.Effect != ItemEffectType.Gold)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var visualId = evt.VisualId;
            var amount = evt.Amount;
            var vnum = evt.VNum;
            var mapInstance = character.MapInstance;
            if (!mapInstance.TryRemoveMapItem(visualId))
            {
                return;
            }

            var bonus = lootBonus.GoldBonus(character, amount);
            var earned = character.EarnGold(amount + bonus, worldConfiguration.Value.MaxGoldAmount);
            if (earned < amount + bonus)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxGoldReached));
            }
            else
            {
                if (evt.Packet.PickerType == VisualType.Npc)
                {
                    await session.SendPacketAsync(character.GenerateIcon(1, vnum));
                }

                if (itemCatalog.GetItem(vnum) is { } goldItem)
                {
                    await session.SendPacketAsync(character.GenerateGoldReceived(amount, goldItem.Name[session.Account.Language], bonus));
                }
            }

            playerActionLog.Record(character, new PlayerAction(PlayerActionType.GoldPickedUp) { Gold = earned });
            await session.SendPacketAsync(character.GenerateGold());
            await mapInstance.SendPacketAsync(evt.GenerateGet());
        }
    }
}
