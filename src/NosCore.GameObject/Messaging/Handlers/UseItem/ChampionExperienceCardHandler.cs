//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.ChampionExperienceCard)]
    public sealed class ChampionExperienceCardHandler(IInventoryService inventoryService, IExperienceProgressionService experienceProgression,
        IHeroExperienceService heroExperienceService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var character = evt.ClientSession.Character;
            var item = evt.InventoryItem.ItemInstance.Item;
            if (character.HeroLevel < item.LevelMinimum)
            {
                await evt.SendMessageAsync(Game18NConstString.ChampionLevelTooLowForItem);
                return;
            }

            if (character.HeroLevel >= heroExperienceService.MaxLevel)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantUseItem));
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReceivedChampionXpFromItem, 4, item.EffectValue));
            await experienceProgression.AddExperienceAsync(character, 0, 0, item.EffectValue, 0, 0);
        }
    }
}
