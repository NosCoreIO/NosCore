//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public abstract class MateReleaseItem(TeacherItemEffectType effect, MateType worksOn, Game18NConstString stillInTeam,
    IMateService mateService, IPartnerSkillCatalog partnerSkillCatalog) : TeacherItem(effect, worksOn)
{
    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (mate.IsTeamMember)
        {
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, stillInTeam));
            return false;
        }

        if (mate.EquipmentPocket is { } pocket && owner.Inventory.Values.Any(s => s.Type == pocket))
        {
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReleasePartnerWithoutEquipmentOnly));
            return false;
        }

        if (!await mateService.ReleaseAsync(owner, mate))
        {
            return false;
        }

        await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
        return true;
    }
}

public sealed class PetRelease(IMateService mateService, IPartnerSkillCatalog partnerSkillCatalog)
    : MateReleaseItem(TeacherItemEffectType.ReleasePet, MateType.Pet, Game18NConstString.CanNotReleasePetInYourTeam,
        mateService, partnerSkillCatalog);

public sealed class PartnerRelease(IMateService mateService, IPartnerSkillCatalog partnerSkillCatalog)
    : MateReleaseItem(TeacherItemEffectType.ReleasePartner, MateType.Partner, Game18NConstString.CannotSeparateFromPartnerInTeam,
        mateService, partnerSkillCatalog);
