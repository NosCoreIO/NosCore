//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.SpecialistExperienceFill)]
    public sealed class SpecialistExperienceFillHandler(IInventoryService inventoryService,
        ISpExperienceService spExperienceService, IPlayerRefreshService playerRefresh)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var character = evt.ClientSession.Character;
            if (character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance is not SpecialistInstance card)
            {
                await SendAsync(evt, Game18NConstString.NoSpecialistCardEquipped);
                return;
            }

            var full = spExperienceService.GetSpExperience(card.SpLevel, isSecondarySp: false);
            if (card.SpLevel >= spExperienceService.MaxLevel || (card.Xp ?? 0) >= full)
            {
                await SendAsync(evt, Game18NConstString.MaxSpecialistCardExperienceReached);
                return;
            }

            // The next experience it earns takes the card to its next level.
            card.Xp = full;
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await playerRefresh.ShowAsync(character, PlayerChange.Experience);
            await SendAsync(evt, Game18NConstString.SetExperienceValueToMax);
        }

        private static Task SendAsync(ItemUsedEvent evt, Game18NConstString message) =>
            evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
    }
}
