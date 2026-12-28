//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.LoyaltyService;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public sealed class FullLoyaltyFood(ILoyaltyService loyaltyService, IPartnerSkillCatalog partnerSkillCatalog)
    : TeacherItem(TeacherItemEffectType.PetLevelUp, MateType.Pet)
{
    // The effect value that turns pet food of the level-up kind into food that fills loyalty instead.
    public const int Value = 1;

    public override bool Is(Item item) => base.Is(item) && item.EffectValue == Value;

    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (mate.Loyalty >= loyaltyService.MaxLoyalty)
        {
            return false;
        }

        mate.SetLoyalty(loyaltyService.MaxLoyalty);
        await mate.ShowEatingAsync(owner);
        await mate.RefreshSheetAsync(owner, partnerSkillCatalog);
        await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.PetEatenEverything));
        return true;
    }
}
