//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public sealed class PetPickUpTraining(IPartnerSkillCatalog partnerSkillCatalog)
    : TeacherItem(TeacherItemEffectType.PetPickUpTraining, MateType.Pet)
{
    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (mate.CanPickUp)
        {
            return false;
        }

        if (!mate.IsTeamMember)
        {
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.UseOnlyIfPetAccompanyingPlayer));
            return false;
        }

        mate.CanPickUp = true;
        mate.Entity?.RefreshAmbientEffect(mate);
        await mate.ShowEatingAsync(owner);
        await mate.RefreshSheetAsync(owner, partnerSkillCatalog);
        await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PetCollectItems));
        return true;
    }
}
