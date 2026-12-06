//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    public sealed class MateSlotExpansionHandler
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var isPet = item.Effect == ItemEffectType.PetSpaceUpgrade;
            if (!isPet && item.Effect != ItemEffectType.PartnerSlotExpansion)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var slots = isPet ? character.PetSlots() : character.PartnerSlots();
            if (slots + item.EffectValue > (isPet ? MateSlotExtensions.MaxPetSlots : MateSlotExtensions.MaxPartnerSlots))
            {
                await session.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = isPet ? Game18NConstString.MaxPetSlots : Game18NConstString.MaximumPartnerSlots
                });
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = character.GenerateUseItem(evt.InventoryItem.Type.ToPocketType(), evt.InventoryItem.Slot, 1, 0),
                    Question = isPet ? Game18NConstString.AskIncreasePetSlots : Game18NConstString.AskMorePartnerSlots,
                    ArgumentType = 4,
                    Game18NArguments = { item.EffectValue }
                });
                return;
            }

            if (isPet)
            {
                character.CharacterDto.MaxMateCount = (byte)(slots + item.EffectValue);
            }
            else
            {
                character.CharacterDto.MaxPartnerCount = (byte)(slots + item.EffectValue);
            }

            await character.UseUpOneAsync(evt.InventoryItem);
            await session.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = isPet ? Game18NConstString.PetSlotsIncreased : Game18NConstString.PartnerSlotsIncreased,
                ArgumentType = 4,
                Game18NArguments = { item.EffectValue }
            });
            await session.SendPacketAsync(character.GenerateScPStc());
        }
    }
}
