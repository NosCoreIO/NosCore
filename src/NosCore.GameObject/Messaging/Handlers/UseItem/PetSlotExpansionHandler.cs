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
    public sealed class PetSlotExpansionHandler
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            if (item.Effect != ItemEffectType.PetSpaceUpgrade)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (character.PetSlots() + item.EffectValue > MateSlotExtensions.MaxPetSlots)
            {
                await session.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.MaxPetSlots
                });
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = character.GenerateUseItem(evt.InventoryItem.Type.ToPocketType(), evt.InventoryItem.Slot, 1, 0),
                    Question = Game18NConstString.AskIncreasePetSlots,
                    ArgumentType = 4,
                    Game18NArguments = { item.EffectValue }
                });
                return;
            }

            character.CharacterDto.MaxMateCount = (byte)(character.PetSlots() + item.EffectValue);
            await character.UseUpOneAsync(evt.InventoryItem);
            await session.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.PetSlotsIncreased,
                ArgumentType = 4,
                Game18NArguments = { item.EffectValue }
            });
            await session.SendPacketAsync(character.GenerateScPStc());
        }
    }
}
