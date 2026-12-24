//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.FamilyExperience)]
    public sealed class FamilyExperienceItemHandler(IBagTransferService bag, IFamilyContributionService familyContribution)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            if (character.Family is not { } family
                || !await bag.PayThenAsync(session, new Payment(Item: evt.InventoryItem), () => familyContribution.ExperienceEarnedAsync(
                    family.FamilyId, character.CharacterId, character.Name, item.EffectValue, boosted: false)))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantUseItem));
                return;
            }

            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.EffectActivated, 2, item.VNum.ToString()));
        }
    }
}
