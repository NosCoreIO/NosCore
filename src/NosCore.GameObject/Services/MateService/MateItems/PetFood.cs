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
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public sealed class PetFood(ILoyaltyService loyaltyService, IMateProgressionService mateProgressionService)
    : TeacherItem(TeacherItemEffectType.PetFood, MateType.Pet)
{
    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (mate.Loyalty >= loyaltyService.MaxLoyalty)
        {
            return false;
        }

        mate.SetLoyalty(Math.Min(mate.Loyalty + loyaltyService.FoodGain, loyaltyService.MaxLoyalty));
        // The food's value is taken as the experience it gives; the description only says "to the appropriate level".
        await mateProgressionService.AddExperienceAsync(owner, mate, item.EffectValue);
        await mate.ShowEatingAsync(owner);
        await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.PetEatenEverything));
        return true;
    }

    public override Task RefuseTargetAsync(PlayerComponentBundle owner) =>
        owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.FeedPetIncreaseLoyaltyAndExperience));
}
