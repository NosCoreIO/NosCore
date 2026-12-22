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
            var maxGold = worldConfiguration.Value.MaxGoldAmount;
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
            var goldBefore = character.Gold;
            if (character.Gold + amount + bonus <= maxGold)
            {
                if (evt.Packet.PickerType == VisualType.Npc)
                {
                    await session.SendPacketAsync(character.GenerateIcon(1, vnum));
                }

                character = session.Character;
                character.Gold += amount + bonus;

                if (itemCatalog.GetItem(vnum) is { } goldItem)
                {
                    await session.SendPacketAsync(character.GenerateGoldReceived(amount, goldItem.Name[session.Account.Language], bonus));
                }
            }
            else
            {
                character = session.Character;
                character.Gold = maxGold;
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxGoldReached));
            }

            character = session.Character;
            playerActionLog.Record(character, new PlayerAction(PlayerActionType.GoldPickedUp) { Gold = character.Gold - goldBefore });
            await session.SendPacketAsync(character.GenerateGold());
            await mapInstance.SendPacketAsync(evt.GenerateGet());
            await session.SendPacketAsync(new CancelPacket
            {
                Type = CancelPacketType.CancelPicking,
                TargetId = visualId
            });
        }
    }
}
