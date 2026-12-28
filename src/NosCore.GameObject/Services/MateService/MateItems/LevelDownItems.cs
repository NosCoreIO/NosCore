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

public abstract class LevelDownItem(TeacherItemEffectType effect, MateType worksOn, Game18NConstString eaten,
    IMateStatsService mateStatsService, IPartnerSkillCatalog partnerSkillCatalog) : TeacherItem(effect, worksOn)
{
    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (mate.Level <= 1)
        {
            return false;
        }

        mate.Level--;
        mateStatsService.ApplyLevel(mate);
        mate.FitToLevel();
        await mate.RefreshSheetAsync(owner, partnerSkillCatalog);
        await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, eaten));
        return true;
    }
}

public sealed class PetLevelDownFood(IMateStatsService mateStatsService, IPartnerSkillCatalog partnerSkillCatalog)
    : LevelDownItem(TeacherItemEffectType.PetLevelDown, MateType.Pet, Game18NConstString.MateEatTentatively,
        mateStatsService, partnerSkillCatalog);

public sealed class PartnerLevelDownFood(IMateStatsService mateStatsService, IPartnerSkillCatalog partnerSkillCatalog)
    : LevelDownItem(TeacherItemEffectType.PartnerLevelDown, MateType.Partner, Game18NConstString.PartnerEatHesitantly,
        mateStatsService, partnerSkillCatalog);
