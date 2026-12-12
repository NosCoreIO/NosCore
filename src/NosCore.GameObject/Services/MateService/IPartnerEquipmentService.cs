//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public interface IPartnerEquipmentService
    {
        /// <param name="from">The bag pocket the item is worn from: the equipment bag, or the card inventory for a
        /// partner specialist card.</param>
        /// <param name="partnerSlot">The partner's slot plus one, as the client sends it.</param>
        Task WearAsync(PlayerComponentBundle character, NoscorePocketType from, short slot, byte partnerSlot);

        /// <inheritdoc cref="WearAsync" />
        Task RemoveAsync(PlayerComponentBundle character, EquipmentType slot, byte partnerSlot);
    }
}
