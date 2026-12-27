//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.SoulRevival)]
    public sealed class SoulRevivalHandler(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration,
        IBattleStatsProvider battleStatsProvider)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var stone = evt.InventoryItem;
            if (evt.FindTarget() is not { } card)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (card.ItemInstance is not SpecialistInstance specialist)
            {
                await evt.SendMessageAsync(Game18NConstString.OnlyForSpecialistCard);
                return;
            }

            if (specialist.Rare != SpUpgradeOperationBase.DestroyedSoulRare)
            {
                await evt.SendMessageAsync(Game18NConstString.OnlyUseWithDestroyedSoul);
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = evt.ConfirmedUse(),
                    Question = Game18NConstString.AskWantToUse,
                    ArgumentType = 2,
                    Game18NArguments = { stone.ItemInstance.ItemVNum.ToString() }
                });
                return;
            }

            specialist.Rare = 0;
            await character.UseUpOneAsync(inventoryService, stone);
            await evt.RefreshGearAsync(card, battleStatsProvider);

            character.AddSpPoints(stone.ItemInstance.Item.EffectValue, worldConfiguration);
            await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CardSoulRevived));
        }
    }
}
