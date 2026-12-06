//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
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
        private sealed record Expansion(
            Game18NConstString Full, Game18NConstString Question, Game18NConstString Done, int Max,
            System.Func<PlayerComponentBundle, int> Slots, System.Action<PlayerComponentBundle, int> Set);

        private static readonly Expansion Pets = new(Game18NConstString.MaxPetSlots, Game18NConstString.AskIncreasePetSlots,
            Game18NConstString.PetSlotsIncreased, MateSlotExtensions.MaxPetSlots,
            c => c.PetSlots(), (c, slots) => c.CharacterDto.MaxMateCount = (byte)slots);

        private static readonly Expansion Partners = new(Game18NConstString.MaximumPartnerSlots, Game18NConstString.AskMorePartnerSlots,
            Game18NConstString.PartnerSlotsIncreased, MateSlotExtensions.MaxPartnerSlots,
            c => c.PartnerSlots(), (c, slots) => c.CharacterDto.MaxPartnerCount = (byte)slots);

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var expansion = item.Effect switch
            {
                ItemEffectType.PetSpaceUpgrade => Pets,
                ItemEffectType.PartnerSlotExpansion => Partners,
                _ => null
            };
            if (expansion == null)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (expansion.Slots(character) + item.EffectValue > expansion.Max)
            {
                await session.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = expansion.Full
                });
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = character.GenerateUseItem(evt.InventoryItem.Type.ToPocketType(), evt.InventoryItem.Slot, 1, 0),
                    Question = expansion.Question,
                    ArgumentType = 4,
                    Game18NArguments = { item.EffectValue }
                });
                return;
            }

            expansion.Set(character, expansion.Slots(character) + item.EffectValue);
            await character.UseUpOneAsync(evt.InventoryItem);
            await session.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = expansion.Done,
                ArgumentType = 4,
                Game18NArguments = { item.EffectValue }
            });
            await session.SendPacketAsync(character.GenerateScPStc());
        }
    }
}
