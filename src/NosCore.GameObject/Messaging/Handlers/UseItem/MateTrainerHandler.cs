//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // A NosMate Trainer item calls up the trainer its card names.
    [UsedImplicitly]
    public sealed class MateTrainerHandler(ICardCatalog cardCatalog, INpcMonsterCatalog npcMonsters,
        IMateTrainingService mateTrainingService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            if (cardCatalog.GetItemBCards(item.VNum).FirstOrDefault(card => card.Effect() == BCardEffect.SummonsSummonTrainingDummy)
                    is not { } card
                || npcMonsters.GetNpcMonster(card.SecondData) is not { } trainer)
            {
                return;
            }

            var owner = evt.ClientSession.Character;
            if (!await mateTrainingService.SummonTrainerAsync(owner, trainer))
            {
                await owner.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.TrainingOnlyMiniland
                });
                return;
            }

            await owner.UseUpOneAsync(evt.InventoryItem);
        }
    }
}
