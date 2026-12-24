//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.PartnerSkillTicket)]
    [OnItemEffect(ItemEffectType.PartnerSkillTicketAll)]
    [OnItemEffect(ItemEffectType.PartnerSkillUpgradeTicket)]
    public sealed class PartnerSkillTicketHandler(IPartnerSpecialistService partnerSpecialistService)
    {
        [UsedImplicitly]
        public Task Handle(ItemUsedEvent evt) =>
            partnerSpecialistService.UseSkillTicketAsync(evt.ClientSession.Character, evt.InventoryItem, evt.Packet);
    }
}
