//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.MapItem
{
    // A map item such as the potion a Mimic drops: its cards land on the player who picks it up.
    [UsedImplicitly]
    public sealed class PickUpBCardsHandler(IBuffService buffService, ICardCatalog cardCatalog)
    {
        [UsedImplicitly]
        public async Task Handle(MapItemPickedUpEvent evt)
        {
            var item = evt.ItemInstance;
            if (item?.Item.ItemType != ItemType.Map
                || item.Item.Effect != ItemEffectType.PickUpBCards
                || evt.Packet.PickerType != VisualType.Player)
            {
                return;
            }

            var character = evt.ClientSession.Character;
            var mapInstance = character.MapInstance;
            if (!character.IsAlive || !mapInstance.TryRemoveMapItem(evt.VisualId))
            {
                return;
            }

            await mapInstance.SendPacketAsync(evt.GenerateGet());
            var bCards = cardCatalog.GetItemBCards(evt.VNum);
            if (bCards.Any(IsHarmful))
            {
                await evt.ClientSession.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.FakePotionUsed
                });
            }

            await buffService.ApplyOnceAsync(character, bCards);
        }

        private static bool IsHarmful(BCardDto bCard) => bCard.Effect() is BCardEffect.HealingBurningAndCastingDecreaseHp
            or BCardEffect.HealingBurningAndCastingDecreaseMp
            or BCardEffect.RecoveryAndDamagePercentHpReduced
            or BCardEffect.RecoveryAndDamagePercentMpReduced;
    }
}
